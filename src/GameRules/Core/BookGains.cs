using System.Collections.Generic;

namespace GameRules.Core;

/// <summary>The three lists of an effect row that give out buffs. The game walks them side by side.</summary>
public sealed record BuffLists(IReadOnlyList<int> Buffs, IReadOnlyList<int> TargetTypes, IReadOnlyList<int> TargetIds);

/// <summary>
/// Makes a book raise a maximum stat by more. A book raises one by giving a hidden buff when the reading is done, and
/// each time the buff is given the maximum goes up again. So at 3x the book's row lists its buff two more times.
/// </summary>
public static class BookGains
{
    /// <summary>The buffs books give for good: max satiety, morale, stamina, fitness and life, and the bigger morale one.</summary>
    private static readonly HashSet<int> MaximumBuffs = new() { 11, 12, 13, 14, 15, 19 };

    /// <summary>In TargetTypes, the character doing the reading.</summary>
    private const int Reader = 1;

    /// <summary>
    /// The lists the row should hold, or null when it should keep the game's: at 1x, for a book that raises no maximum,
    /// and for a row whose lists have different lengths, where added entries would line up with the wrong targets.
    /// </summary>
    /// <param name="game">The row's lists as the game made them.</param>
    /// <param name="endBuffs">The buffs the row gives outside the lists (ItemEndBuff01 and ItemEndBuff02).</param>
    /// <param name="times">How many times the normal gain a book gives.</param>
    public static BuffLists? Lists(BuffLists game, IReadOnlyList<int> endBuffs, int times)
    {
        if (times <= 1) return null;

        if (game.TargetTypes.Count != game.Buffs.Count || game.TargetIds.Count != game.Buffs.Count) return null;

        var raises = new List<int>();

        foreach (var buff in endBuffs)
        {
            if (MaximumBuffs.Contains(buff)) raises.Add(buff);
        }

        foreach (var buff in game.Buffs)
        {
            if (MaximumBuffs.Contains(buff)) raises.Add(buff);
        }

        if (raises.Count == 0) return null;

        var buffs = new List<int>(game.Buffs);
        var types = new List<int>(game.TargetTypes);
        var ids = new List<int>(game.TargetIds);

        for (var i = 1; i < times; i++)
        {
            foreach (var buff in raises)
            {
                buffs.Add(buff);
                types.Add(Reader);
                ids.Add(0);
            }
        }

        return new BuffLists(buffs, types, ids);
    }
}
