using System;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle.Logic;
using GameRules.Core;

namespace GameRules.Adapters;

/// <summary>
/// Adds the extra points to the player's maximum satiety, morale, stamina, fitness and life. They go on the bonus part of each maximum through
/// AttributeComponent.AddStrengtheningValue, the way buffs add theirs, so bonuses from buffs and furniture still come and
/// go on top. The bonus part is not saved and is cleared when the game reuses the object for a new character (OnCreate,
/// 0x3083c90), so the mod adds it again. A load (LoadGame, 0x3083760) puts back a stat above the game's
/// maximum without checking it, and the next stat change would cut it down to the maximum, so the points go back on
/// right after the load. Both hook targets were checked in GameAssembly.dll: no relative jump or call in their first
/// 14 bytes. Also keeps <see cref="BodyPatches.HeroId"/> current. The player and their id change only at a start of
/// play (a load, a new game, a trip out and the way home, all through AgentManager.StartBattle), at a new character and
/// at a setting change, so the check runs only after one of those and retries each frame until the player exists.
/// Static because Harmony patches are.
/// </summary>
internal static class StatCaps
{
    private static readonly object Gate = new();

    private static readonly Cap[] Caps =
    {
        new(AttrName.MaxSatiety, settings => settings.ExtraMaxSatiety),
        new(AttrName.MaxMorale, settings => settings.ExtraMaxMorale),
        new(AttrName.MaxStamina, settings => settings.ExtraMaxStamina),
        new(AttrName.MaxHealth, settings => settings.ExtraMaxFitness),
        new(AttrName.MaxVitality, settings => settings.ExtraMaxLife),
    };

    private static volatile bool _isChanged = true;
    private static bool _isHooked;
    private static PatchKit? _hooks;

    /// <summary>Called on the main thread at start and after each change; the next check adds or takes away the difference.</summary>
    public static void Use(PatchKit hooks, BodySettings settings)
    {
        _hooks = hooks;

        lock (Gate)
        {
            foreach (var cap in Caps) cap.Extra = cap.Read(settings);
        }

        _isChanged = true;

        if (_isHooked || Array.TrueForAll(Caps, cap => cap.Extra == 0)) return;

        _isHooked = true;

        hooks.Patch(typeof(StatCaps), typeof(AttributeComponent), "OnCreate", postfix: nameof(Created),
            consequence: "a new game started in the same session may lose the extra maximum");
        hooks.Patch(typeof(StatCaps), typeof(AttributeComponent), "LoadGame", postfix: nameof(Loaded),
            consequence: "a stat saved above the game's maximum may drop to it after a load");
    }

    /// <summary>Added to <see cref="LoadPass.Redos"/>: each start of play may bring a new player id.</summary>
    public static void Redo() => _isChanged = true;

    public static void Tick(float now)
    {
        if (!_isChanged) return;

        if (IsAtGameRule() && !BodyPatches.NeedsHero)
        {
            _isChanged = false;
            return;
        }

        var role = GameSingleton.Existing<BattleLogicWorld>()?._AgentManager?.GetLeadingRole();

        BodyPatches.HeroId = role?.InstanceId ?? 0;

        if (role == null) return;

        if (IsAtGameRule())
        {
            _isChanged = false;
            return;
        }

        var attributes = AgentTools.GetAgentComponent<AttributeComponent>(role);

        if (attributes?.AttrDict == null) return;

        Apply(attributes);
        _isChanged = false;
    }

    /// <summary>With no extra wanted and none added, there is nothing to add or take back, so the player is not read.</summary>
    private static bool IsAtGameRule()
    {
        lock (Gate) return Array.TrueForAll(Caps, cap => cap.Extra == 0 && cap.Keeper.Added == 0);
    }

    private static void Apply(AttributeComponent attributes)
    {
        var character = attributes.Pointer.ToInt64();

        lock (Gate)
        {
            foreach (var cap in Caps) Add(attributes, cap.Maximum, cap.Keeper.Next(character, cap.Extra));
        }
    }

    /// <summary>The whole-number overload: the maximums are whole numbers. isClearHistory true shows no floating text.</summary>
    private static void Add(AttributeComponent attributes, AttrName maximum, int points)
    {
        if (points != 0) attributes.AddStrengtheningValue(maximum, points, true);
    }

    /// <summary>Runs inside the game's call for every character made; an escaping exception would reach native code.</summary>
    private static void Created(AttributeComponent __instance)
    {
        try
        {
            var character = __instance.Pointer.ToInt64();

            lock (Gate)
            {
                foreach (var cap in Caps) cap.Keeper.Forget(character);
            }

            _isChanged = true;
        }
        catch (Exception ex)
        {
            _hooks?.Fail("noting a new character, the extra maximum may be lost until the next game start", ex);
        }
    }

    /// <summary>The game's load runs for every character; only the player's gets the points.</summary>
    private static void Loaded(AttributeComponent __instance)
    {
        try
        {
            var agents = GameSingleton.Existing<BattleLogicWorld>()?._AgentManager;

            if (agents == null || __instance.ownerInstanceId != agents.LeadingRoleId || __instance.AttrDict == null) return;

            Apply(__instance);
        }
        catch (Exception ex)
        {
            _hooks?.Fail("adding the extra maximum after a load, the next start of play or setting change adds it", ex);
        }
    }

    /// <summary>One maximum: the points wanted, and the keeper that knows what was already added.</summary>
    private sealed class Cap
    {
        public Cap(AttrName maximum, Func<BodySettings, int> read)
        {
            Maximum = maximum;
            Read = read;
        }

        public AttrName Maximum { get; }

        public Func<BodySettings, int> Read { get; }

        public CapKeeper Keeper { get; } = new();

        public int Extra { get; set; }
    }
}
