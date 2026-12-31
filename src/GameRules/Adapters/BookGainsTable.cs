using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameRules.Core;
using GameInts = Il2CppSystem.Collections.Generic.List<int>;

namespace GameRules.Adapters;

/// <summary>
/// Writes how much books raise the maximum stats. A book's effect row (Config_Effect, from the item's UseAction) lists
/// buffs in EAddBuff that the game gives when the reading is done (BtDefaultTreeSegments.ItemCompletedEffects runs
/// AE_SelectTargetAddOrDelBuff), one AddBuff per entry, so an entry listed again counts again. The game builds the
/// tables once, so one pass is enough; it runs again when the setting changes or a save loads. The lists the
/// game made are kept and put back, so 1x leaves the rows as they were.
/// </summary>
internal sealed class BookGainsTable
{
    private sealed record GameRow(long Pointer, GameInts? Buffs, GameInts? Types, GameInts? Ids);

    private readonly Dictionary<int, GameRow> _changed = new();
    private readonly TablePass _pass = new(retrySeconds: 2f);
    private readonly Action<string> _log;
    private int _times = 1;
    private int _reportedTimes = 1;

    public BookGainsTable(Action<string> log)
    {
        _log = log;
    }

    /// <summary>Called on the main thread at start and after each change; the next check writes the rows.</summary>
    public void Use(BodySettings settings)
    {
        _times = settings.BookGains;
        _pass.Redo();
    }

    /// <summary>A save loaded: one more pass, in case anything put the game's lists back.</summary>
    public void Redo() => _pass.Redo();

    public void Tick(float now)
    {
        if (!_pass.IsDue(now)) return;

        // At the game's gains, with no row changed, there is nothing to write or put back, so the game is not read.
        if (_times <= 1 && _changed.Count == 0)
        {
            _pass.Done();

            return;
        }

        var config = GameSingleton.Existing<ConfigManager>();
        var items = config?._Config_Item_Dict;
        var effects = config?._Config_Effect_Dict;

        if (items == null || effects == null || items.Count == 0 || effects.Count == 0) return;

        var books = 0;

        foreach (var pair in items)
        {
            var item = pair.Value;

            if (item == null || item.Category != (int)ItemCategory.Books) continue;

            if (effects.TryGetValue(item.UseAction, out var row) && row != null && Write(item.UseAction, row)) books++;
        }

        _pass.Done();
        Report(books);
    }

    /// <summary>True when the row now gives more than the game's gain.</summary>
    private bool Write(int effectId, Config_Effect row)
    {
        var pointer = row.Pointer.ToInt64();

        // The row's lists before this mod touched them. A row with a new address was built again, so it is read again.
        if (!_changed.TryGetValue(effectId, out var game) || game.Pointer != pointer)
        {
            game = new GameRow(pointer, row.EAddBuff, row.EBuffTargetType, row.EBuffTargetID);
            _changed.Remove(effectId);
        }

        var wanted = BookGains.Lists(
            new BuffLists(Read(game.Buffs), Read(game.Types), Read(game.Ids)),
            new[] { row.ItemEndBuff01, row.ItemEndBuff02 },
            _times);

        if (wanted == null)
        {
            if (!_changed.Remove(effectId)) return false;

            row.EAddBuff = game.Buffs;
            row.EBuffTargetType = game.Types;
            row.EBuffTargetID = game.Ids;

            return false;
        }

        row.EBuffTargetType = Make(wanted.TargetTypes);
        row.EBuffTargetID = Make(wanted.TargetIds);
        row.EAddBuff = Make(wanted.Buffs);
        _changed[effectId] = game;

        return true;
    }

    private static IReadOnlyList<int> Read(GameInts? list)
    {
        if (list == null) return Array.Empty<int>();

        var values = new int[list.Count];

        for (var i = 0; i < values.Length; i++) values[i] = list[i];

        return values;
    }

    private static GameInts Make(IReadOnlyList<int> values)
    {
        var list = new GameInts();

        foreach (var value in values) list.Add(value);

        return list;
    }

    /// <summary>Logged when the gain changes, not at every pass.</summary>
    private void Report(int books)
    {
        if (_reportedTimes == _times) return;

        _reportedTimes = _times;
        _log(_times <= 1
            ? "books raise your maximum stats by the game's amount"
            : $"{books} books raise your maximum stats {_times}x as much");
    }
}
