using System;
using BepInEx.Configuration;
using ExiledToolkit;
using ExiledToolkit.Game;
using GameRules.Adapters;
using GameRules.Core;

namespace GameRules.Settings;

internal static class BodyRules
{
    /// <summary>Binds this group's settings and applies them now, and again after each change.</summary>
    public static void Start(ConfigFile config, PatchKit hooks, Action<string> log)
    {
        var entries = new Entries(config);
        var limits = new StimulantLimitTable(log);
        var books = new BookGainsTable(log);

        var finder = new StimulantFinder(found =>
        {
            BodyPatches.UseStimulants(found);
            limits.UseItems(found);
        }, log);

        RulesTicker.Checks.Add(finder.Tick);
        RulesTicker.Checks.Add(limits.Tick);
        LoadPass.Redos.Add(limits.Redo);
        RulesTicker.Checks.Add(StatCaps.Tick);
        LoadPass.Redos.Add(StatCaps.Redo);
        RulesTicker.Checks.Add(books.Tick);
        LoadPass.Redos.Add(books.Redo);

        LiveSettings.Watch(() =>
        {
            var settings = entries.Read();

            finder.Use(settings);
            limits.Use(settings);
            books.Use(settings);
            BodyPatches.Use(hooks, settings);
            StatCaps.Use(hooks, settings);
            Report(settings, log);
        }, entries.All);
    }

    private static void Report(BodySettings settings, Action<string> log)
    {
        log(Times(settings.SkillXp, "skills gain {0}x the game's XP", "skills gain the game's XP"));
        log(Times(settings.ActionStaminaCost, "actions cost {0}x the game's stamina", "actions cost the game's stamina"));
        log(Times(settings.StimulantStrength, "stimulants give {0}x the game's stamina", "stimulants give the game's stamina"));
        log($"maximum satiety {Points(settings.ExtraMaxSatiety)}, maximum morale {Points(settings.ExtraMaxMorale)}, " +
            $"maximum stamina {Points(settings.ExtraMaxStamina)}, maximum fitness {Points(settings.ExtraMaxFitness)}, " +
            $"maximum life {Points(settings.ExtraMaxLife)}");
    }

    private static string Times(float factor, string changed, string game) =>
        factor == 1f ? game : string.Format(changed, factor.ToString("0.##"));

    private static string Points(int extra) => extra == 0 ? "is the game's" : $"{extra:+0;-0} points";

    private sealed class Entries
    {
        private readonly ConfigEntry<float> _skillXp;
        private readonly ConfigEntry<float> _actionStaminaCost;
        private readonly ConfigEntry<float> _stimulantStrength;
        private readonly ConfigEntry<int> _stimulantDailyLimit;
        private readonly ConfigEntry<int> _extraMaxSatiety;
        private readonly ConfigEntry<int> _extraMaxMorale;
        private readonly ConfigEntry<int> _extraMaxStamina;
        private readonly ConfigEntry<int> _extraMaxFitness;
        private readonly ConfigEntry<int> _extraMaxLife;
        private readonly ConfigEntry<int> _bookGains;

        public Entries(ConfigFile config)
        {
            var game = BodySettings.Game;

            _skillXp = config.Bind("Skills", "SkillXp", game.SkillXp,
                new ConfigDescription(
                    "How much proficiency every skill gains, times the normal amount. 2 levels your skills twice as fast and 0.5 half as fast. 0 means skills gain nothing. You can use it together with FullCraftingXp. 1 is the default.\n" +
                    "所有技能获得的「熟练度」，为游戏原本的倍数。2 为升级速度翻倍，0.5 为速度减半。0 为技能不再获得熟练度。可以与 FullCraftingXp 一起使用。1 为游戏原本的数值。",
                    new AcceptableValueRange<float>(0f, 10f), SettingTags.WorldRule));
            _actionStaminaCost = config.Bind("Stamina", "ActionStaminaCost", game.ActionStaminaCost,
                new ConfigDescription(
                    "How much stamina your actions cost, such as crafting, building, searching and working at furniture, times the normal cost. 0.5 is half the cost, and 0 means actions cost no stamina. Stamina you lose over time or from a buff doesn't change. 1 is the default.\n" +
                    "制作、建造、搜索、使用家具等行动消耗的「精力」，为游戏原本的倍数。0.5 为消耗一半，0 为行动不消耗精力。随时间流逝或因状态失去的精力不受影响。1 为游戏原本的数值。",
                    new AcceptableValueRange<float>(0f, 3f), SettingTags.WorldRule));
            _stimulantStrength = config.Bind("Stimulants", "StimulantStrength", game.StimulantStrength,
                new ConfigDescription(
                    "How much stamina coffee, Sports Drink, Adrenaline and Stimulants give, times the normal amount. Lattes, cappuccinos and cocktails made with coffee count as coffee. This also covers the stamina Sports Drink and Stimulants keep giving over the next hours. 2 is twice as much, and 0 gives no stamina. 1 is the default.\n" +
                    "「咖啡」、「能量饮料」、「肾上腺激素」和「兴奋剂」恢复的「精力」，为游戏原本的倍数。拿铁、卡布奇诺和用咖啡调的鸡尾酒也算咖啡。能量饮料和兴奋剂在之后几小时内持续恢复的精力也一起调整。2 为两倍，0 为不恢复精力。1 为游戏原本的数值。",
                    new AcceptableValueRange<float>(0f, 5f), SettingTags.WorldRule));
            _stimulantDailyLimit = config.Bind("Stimulants", "StimulantDailyLimit", game.StimulantDailyLimit,
                new ConfigDescription(
                    "How many times a day you can use each kind of coffee, Sports Drink, Adrenaline and Stimulants. Lattes, cappuccinos and cocktails made with coffee count as coffee. Each kind has its own count, so Coffee (Good) and Coffee (Perfect) are counted separately. The count starts over every day. 0 means no limit, which is the default.\n" +
                    "每种「咖啡」、「能量饮料」、「肾上腺激素」和「兴奋剂」每天可以使用的次数。拿铁、卡布奇诺和用咖啡调的鸡尾酒也算咖啡。每种分开计数，比如不同品质的咖啡各算各的。每天重新计数。0 为不限次数，与游戏原本相同。",
                    new AcceptableValueRange<int>(0, 10), SettingTags.WorldRule));
            _extraMaxSatiety = config.Bind("Stats", "ExtraMaxSatiety", game.ExtraMaxSatiety,
                new ConfigDescription(
                    "Points added to your maximum satiety. At 50 you can eat 50 more before you are full. A negative number lowers the maximum. 0 is the default.\n" +
                    "「饱腹（上限）」增加的点数。设为 50 时，吃饱前可以多吃 50 点。负数为降低上限。0 为游戏原本的数值。",
                    new AcceptableValueRange<int>(-50, 400), SettingTags.WorldRule));
            _extraMaxMorale = config.Bind("Stats", "ExtraMaxMorale", game.ExtraMaxMorale,
                new ConfigDescription(
                    "Points added to your maximum morale. A negative number lowers the maximum. 0 is the default.\n" +
                    "「心态（上限）」增加的点数。负数为降低上限。0 为游戏原本的数值。",
                    new AcceptableValueRange<int>(-50, 400), SettingTags.WorldRule));
            _extraMaxStamina = config.Bind("Stats", "ExtraMaxStamina", game.ExtraMaxStamina,
                new ConfigDescription(
                    "Points added to your maximum stamina. A negative number lowers the maximum. 0 is the default.\n" +
                    "「精力（上限）」增加的点数。负数为降低上限。0 为游戏原本的数值。",
                    new AcceptableValueRange<int>(-50, 400), SettingTags.WorldRule));
            _extraMaxFitness = config.Bind("Stats", "ExtraMaxFitness", game.ExtraMaxFitness,
                new ConfigDescription(
                    "Points added to your maximum fitness. A negative number lowers the maximum. 0 is the default.\n" +
                    "「健康（上限）」增加的点数。负数为降低上限。0 为游戏原本的数值。",
                    new AcceptableValueRange<int>(-50, 400), SettingTags.WorldRule));
            _extraMaxLife = config.Bind("Stats", "ExtraMaxLife", game.ExtraMaxLife,
                new ConfigDescription(
                    "Points added to your maximum life. A negative number lowers the maximum. 0 is the default.\n" +
                    "「生命（上限）」增加的点数。负数为降低上限。0 为游戏原本的数值。",
                    new AcceptableValueRange<int>(-50, 400), SettingTags.WorldRule));
            _bookGains = config.Bind("Stats", "BookGains", game.BookGains,
                new ConfigDescription(
                    "How much a book raises a maximum stat, times the normal amount. This is for books that raise one for good, like the Mystery Novel. At 3 you get three times as much from each read. What you gain stays, even if you turn this back down. 1 is the default.\n" +
                    "读书提高属性上限的数值，为游戏原本的倍数。只影响能永久提高上限的书，比如「推理小说」。3 为每次读完提高三倍。已经提高的上限会保留，之后调低也不会减少。1 为游戏原本的数值。",
                    new AcceptableValueRange<int>(1, 10), SettingTags.WorldRule));

            All = new ConfigEntryBase[]
            {
                _skillXp, _actionStaminaCost, _stimulantStrength, _stimulantDailyLimit, _extraMaxSatiety, _extraMaxMorale,
                _extraMaxStamina, _extraMaxFitness, _extraMaxLife, _bookGains,
            };
        }

        public ConfigEntryBase[] All { get; }

        public BodySettings Read() => new(
            _skillXp.Value,
            _actionStaminaCost.Value,
            _stimulantStrength.Value,
            _stimulantDailyLimit.Value,
            _extraMaxSatiety.Value,
            _extraMaxMorale.Value,
            _extraMaxStamina.Value,
            _extraMaxFitness.Value,
            _extraMaxLife.Value,
            _bookGains.Value);
    }
}
