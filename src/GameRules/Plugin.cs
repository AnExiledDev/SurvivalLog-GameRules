using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using ExiledToolkit;
using ExiledToolkit.Game;
using ExiledToolkit.Kit;
using GameRules.Adapters;
using GameRules.Core;
using GameRules.Settings;
using HarmonyLib;

namespace GameRules;

[BepInPlugin(Guid, "Game Rules", Version)]
[BepInDependency(ExiledToolkit.Plugin.Guid, ">=0.25.0")]
public sealed class Plugin : BasePlugin
{
    internal const string Guid = "com.dev.survivallog.gamerules";
    private const string Version = "0.10.1";

    /// <summary>Lines add up over many sessions, so past 1 MB the file is moved to game-rules.log.1 and started again.</summary>
    private const long MaxLogBytes = 1024 * 1024;

    public override void Load()
    {
        var log = new ModLog(Log, "game-rules.log") { MaxFileBytes = MaxLogBytes };
        var rules = BindRules();
        var visitors = BindVisitors();
        var weather = BindWeather();
        var pool = BindPool(log.Write);
        var openAreas = BindAreas();
        var hooks = new PatchKit(new Harmony(Guid), log.Write);
        var startRules = rules.Read();

        log.Write($"===== Game Rules {Version} started");
        StartRestartCap(startRules, log.Write);

        LiveSettings.Watch(() =>
        {
            var settings = rules.Read();

            RulePatches.Use(hooks, settings, log.Write);
        }, rules.StopMoldSpread, rules.SpoilageSpeed);

        LiveSettings.Watch(() => VisitorPatches.Use(hooks, new VisitorBlock(visitors.NoDoorSmasher.Value, visitors.NoDebtCollector.Value), log.Write),
            visitors.NoDoorSmasher, visitors.NoDebtCollector);

        LiveSettings.Watch(() => UsePool(hooks, pool.Read(), log), pool.IndoorAndSunroom, pool.Terrace, pool.Basement);

        StartOpenAreas(hooks, openAreas, log.Write);
        StartWeather(weather, log.Write);
        StartGroups(hooks, log.Write);
        LoadPass.Apply(hooks);
        StartTicker(log.Write);
    }

    /// <summary>Each group binds its own settings; their GlobalSetting changes all go through one table writer.</summary>
    private void StartGroups(PatchKit hooks, System.Action<string> log)
    {
        var table = new TableChanges();

        FoodAndHealthRules.Start(Config, hooks, table, log);
        HouseAndZombieRules.Start(Config, hooks, table, log);
        PeopleAndMoraleRules.Start(Config, hooks, table, log);
        BodyRules.Start(Config, hooks, log);
        var globals = new GlobalTable(table, log);

        RulesTicker.Checks.Add(globals.Tick);
        LoadPass.Redos.Add(globals.Redo);
    }

    private RuleEntries BindRules()
    {
        var game = RuleSettings.Game;

        return new RuleEntries(
            Config.Bind("Restarts", "NoRestartLimit", game.NoRestartLimit,
                new ConfigDescription(
                    "Restarts never run out. However many you use, you always have the full number left. Off keeps the normal limit. Takes effect at the next game start.\n" +
                    "重生次数不会用完：无论用了多少次，始终保留游戏原本的全部次数。关闭后使用游戏原本的次数上限。下次启动游戏时生效。",
                    null, "ModManager.Restart")),
            Config.Bind("Mold", "StopMoldSpread", game.StopMoldSpread,
                new ConfigDescription("Mold no longer spreads to the food next to it. Mold that is already there still clears as usual.\n" +
                "霉菌不再蔓延到旁边的食物。已有的霉菌仍会照常消退。", null, SettingTags.WorldRule)),
            Config.Bind("Spoilage", "SpoilageSpeed", game.SpoilageSpeed,
                new ConfigDescription(
                    "How fast food spoils, times the normal speed: 0.5 is half as fast, 2 is twice as fast. 1 is the default. Fridges that keep food slower than the room keep their own speed. Food already lying somewhere picks up a new speed the next time it is moved or stored.\n" +
                    "食物腐败的速度，为游戏原本速度的倍数：0.5 为一半速度，2 为两倍速度。1 为游戏原本的数值。比房间保鲜更好的冰箱保持自己的速度。已经放好的食物在下次移动或存放时才会换成新的速度。",
                    new AcceptableValueRange<float>(0.1f, 5f), SettingTags.WorldRule)));
    }

    private VisitorEntries BindVisitors()
    {
        var game = VisitorBlock.Game;

        return new VisitorEntries(
            Config.Bind("Visitors", "NoDoorSmasher", game.NoDoorSmasher,
                new ConfigDescription("The angry neighbour never comes pounding on your door at night (Midnight Door Pounding).\n" +
                "愤怒的邻居不会在深夜来砸门（「深夜砸门」）。", null, SettingTags.WorldRule)),
            Config.Bind("Visitors", "NoDebtCollector", game.NoDebtCollector,
                new ConfigDescription("The loan shark never comes to collect: no warning text, no Midnight Visitors, no revenge nights, so a loan never has to be paid back. Best turned on before the first visit.\n" +
                "放贷人不会上门催收：没有警告短信，没有「深夜来客」，也没有报复的夜晚。借来的钱不用还。最好在第一次上门前开启。", null, SettingTags.WorldRule)));
    }

    private bool BindAreas() =>
        Config.Bind("Areas", "StartWithAllAreasOpen", false, new ConfigDescription(
            "Every area you would open with a key or a repair is open as soon as the disaster hits: the second floor and basement for the Wage Slave, the Student and the Veteran, and the second floor, cold storage, garage and both side rooms for the Warehouse Manager. You can walk there and build there right away, and the story events that would open them are skipped, along with their rewards. The Veteran's basement door inside the house opens too, so he doesn't need the Basement Key. Before the disaster they stay locked. It also works on a save that is already past the disaster. Takes effect at the next game start.\n" +
            "所有原本需要钥匙或修理才能打开的区域在灾难发生时立即打开：打工仔、大学生和退伍军人的二楼和地下室，以及仓库管理员的二楼、冷库、车库和两侧的小屋。可以直接走过去并在那里建造，原本用来打开这些区域的剧情事件及其奖励会被跳过。退伍军人屋里通往地下室的门也会打开，不需要「地下室钥匙」。灾难前这些区域仍然锁着。对已经过了灾难的存档同样生效。下次启动游戏时生效。",
            null, "ModManager.Restart")).Value;

    private WeatherSettings BindWeather()
    {
        var game = WeatherSettings.Game;
        var randomWeather = Config.Bind("Weather", "RandomWeather", game.RandomWeather, new ConfigDescription(
            "Rolls new weather for the 100-day story from the chances below, instead of the usual fixed weather. Cold waves and story days with set weather don't change, and the difficulty still makes weather milder or harsher. Endless mode is not changed. Takes effect at the next game start, from the first hour you play, and the forecast shows the new weather.\n" +
            "按下方的概率为 100 天剧情重新生成天气，取代游戏固定的天气。寒潮和剧情固定天气的日子与游戏原本相同，难度仍会让天气变好或变差。无尽模式不受影响。下次启动游戏时生效，从进入游戏后的第一个小时起，天气预报也会随之改变。",
            null, "ModManager.Restart")).Value;
        var seed = Config.Bind("Weather", "WeatherSeed", game.Seed, new ConfigDescription(
            "Any whole number. The same number always rolls the same weather, so a reload keeps it. Change it to get different weather. Takes effect at the next game start.\n" +
            "任意整数。相同的数字总是生成相同的天气，所以读档后保持不变。换一个数字即可得到不同的天气。下次启动游戏时生效。",
            null, "ModManager.Restart", "ModManager.ShowWhen=RandomWeather")).Value;

        return new WeatherSettings(randomWeather, seed, new[]
        {
            Chance(WeatherSettings.Clear, "ClearChance", "Clear", "晴天", game),
            Chance(WeatherSettings.Cloudy, "CloudyChance", "Cloudy", "阴天", game),
            Chance(WeatherSettings.Rain, "RainChance", "Rainy", "雨天", game),
            Chance(WeatherSettings.HeavyRain, "HeavyRainChance", "Heavy Rain", "暴雨", game),
            Chance(WeatherSettings.ContinuousRain, "ContinuousRainChance", "Continuous Rain", "持续阴雨", game),
            Chance(WeatherSettings.Smog, "SmogChance", "Heavy Smog", "大雾霾天", game),
        });
    }

    /// <summary>One weather's share. The defaults are the game's mix once cold waves are set aside.</summary>
    private WeatherChance Chance(int weather, string key, string english, string chinese, WeatherSettings game)
    {
        var gameChance = game.Chances.First(chance => chance.Weather == weather).Chance;

        return new WeatherChance(weather, Config.Bind("Weather", key, gameChance,
            new ConfigDescription(
                $"The chance of {english} with RandomWeather on. The chances are shares, so they don't have to add up to 100. 0 means never. Takes effect at the next game start.\n" +
                $"开启 RandomWeather 后「{chinese}」的概率。各项概率按比例分配，加起来不必等于 100。0 表示从不出现。下次启动游戏时生效。",
                new AcceptableValueRange<float>(0f, 100f), "ModManager.Restart", "ModManager.ShowWhen=RandomWeather")).Value);
    }

    private PoolEntries BindPool(System.Action<string> log)
    {
        var hadPoolSection = ClimateMove.HasClimateSection(Config);
        var game = PoolSettings.Default;
        var indoorAndSunroom = Config.Bind("Climate", "IndoorAndSunroom", game.IndoorAndSunroom,
            new ConfigDescription("Running AC units, heaters and stoves in the Indoor zone or the Sunroom warm both. Off leaves each one warming only its own zone.\n" +
            "室内或阳光房中运行的空调、电暖器和暖炉会同时温暖这两处。关闭后各自只温暖所在的区域，与游戏原本相同。", null, SettingTags.WorldRule));
        var terrace = Config.Bind("Climate", "Terrace", game.Terrace,
            new ConfigDescription("The Terrace shares heat with the Indoor zone. Normally the Terrace gets no heat from devices at all. With this on, it gets the device heat of every zone sharing with Indoor, and devices on the Terrace warm those zones too.\n" +
            "露台加入室内的共享范围。游戏本身不给露台任何设备热量。开启后露台获得整个共享范围的设备热量，露台上的设备也会温暖共享范围。", null, SettingTags.WorldRule));
        var basement = Config.Bind("Climate", "Basement", game.Basement,
            new ConfigDescription("The Basement shares heat with the Indoor zone: its devices warm the zones sharing with Indoor, and their devices warm the Basement. Off leaves the Basement with its own heat.\n" +
            "地下室加入室内的共享范围：地下室的设备温暖共享范围，共享范围的设备也温暖地下室。关闭后地下室保持自己的热量，与游戏原本相同。", null, SettingTags.WorldRule));

        ClimateMove.ImportOldPool(Config, hadPoolSection, new[] { indoorAndSunroom, terrace, basement }, log);

        return new PoolEntries(indoorAndSunroom, terrace, basement);
    }

    private void StartRestartCap(RuleSettings settings, System.Action<string> log)
    {
        if (!settings.NoRestartLimit) return;

        RulesTicker.Checks.Add(new RestartCapField(new RestartKeeper(), log).Tick);
        log("restarts never run out");
    }

    private static void StartWeather(WeatherSettings weather, System.Action<string> log)
    {
        if (!weather.IsActive) return;

        var table = new WeatherTable(weather, log);

        RulesTicker.Checks.Add(table.Tick);
        LoadPass.Redos.Add(table.Redo);
    }

    /// <summary>One Unity object runs every check, so it is only added when a setting needs one.</summary>
    private void StartTicker(System.Action<string> log)
    {
        if (RulesTicker.Checks.Count == 0) return;

        RulesTicker.Log = log;
        AddComponent<RulesTicker>();
    }

    private static void StartOpenAreas(PatchKit hooks, bool openAreas, System.Action<string> log)
    {
        if (!openAreas) return;

        AreaPatches.Apply(hooks, log);
        var opener = new AreaOpener(log);

        RulesTicker.Checks.Add(opener.Tick);
        LoadPass.Redos.Add(opener.Redo);
        log("every locked area opens once the disaster has hit");
    }

    private static void UsePool(PatchKit hooks, PoolSettings pool, ModLog log)
    {
        if (pool != PoolSettings.Default && ClimateMove.IsOldModInstalled())
        {
            log.Write("Whole Floor Climate is still installed, so it keeps sharing the heat and this mod's Climate settings wait; remove WholeFloorClimate.dll to use them");
            pool = PoolSettings.Default;
        }

        PoolPatches.Use(hooks, new PooledClimate(new HeatPool(pool), new FrameClimate(new GameClimate(), UnityFrame.Count)), log.Write, log.WriteFileOnly);
    }

    private sealed record RuleEntries(
        ConfigEntry<bool> NoRestartLimit,
        ConfigEntry<bool> StopMoldSpread,
        ConfigEntry<float> SpoilageSpeed)
    {
        public RuleSettings Read() => new(NoRestartLimit.Value, StopMoldSpread.Value, SpoilageSpeed.Value);
    }

    private sealed record VisitorEntries(ConfigEntry<bool> NoDoorSmasher, ConfigEntry<bool> NoDebtCollector);

    private sealed record PoolEntries(ConfigEntry<bool> IndoorAndSunroom, ConfigEntry<bool> Terrace, ConfigEntry<bool> Basement)
    {
        public PoolSettings Read() => new(IndoorAndSunroom.Value, Terrace.Value, Basement.Value);
    }
}
