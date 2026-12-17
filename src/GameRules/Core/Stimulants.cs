using System.Collections.Generic;
using System.Linq;

namespace GameRules.Core;

/// <summary>The buffs a drink gives when it is used: ItemEndBuff01 and ItemEndBuff02 of its use's row in Config_Effect.</summary>
public readonly record struct ItemUse(int Item, int EndBuff1, int EndBuff2);

/// <summary>One mixed drink recipe from Config_BartendRecipe: the drinks it makes and every item that can go in it.</summary>
public sealed record MixRecipe(IReadOnlyCollection<int> Products, IReadOnlyCollection<int> IngredientItems);

/// <summary>
/// The items and buffs that give stamina. Most stimulants are found in the game's tables, so drinks a game update adds
/// are covered too: a brewed coffee gives the Caffeine buff when you drink it, Sports Drink and Stimulants give the buff
/// that keeps adding stamina, and a mixed drink counts when its recipe takes one of those.
/// </summary>
public static class Stimulants
{
    /// <summary>The Caffeine buff (faster walking for 8 hours) that every brewed coffee, latte and cappuccino gives.</summary>
    public const int CaffeineBuff = 11007;

    /// <summary>
    /// The stimulants no table field marks, from the game's item and effect tables (game 1.2.24330): Coffee (7 and 2526),
    /// Instant Coffee, Adrenaline and Civet Coffee Beans. They give stamina and no buff that says so.
    /// </summary>
    public static IReadOnlySet<int> Listed { get; } = new HashSet<int> { 7, 2136, 2526, 2403, 2921 };

    /// <summary>The Sports Drink buff (5 stamina an hour for 12 hours) and the Stimulants buff (5 an hour for 24 hours).</summary>
    public static IReadOnlySet<int> Buffs { get; } = new HashSet<int> { 20020, 24040 };

    /// <summary>
    /// Every stimulant item: the listed ones, every drink whose use gives the Caffeine buff or a stimulant buff, and every
    /// drink a mixed drink recipe makes when one of its ingredients is one of those. A coffee that went wrong gives no
    /// buff and no stamina, so it is left out, and so is a mixed drink with no coffee in it.
    /// </summary>
    public static IReadOnlySet<int> Find(IEnumerable<ItemUse> uses, IEnumerable<MixRecipe> recipes)
    {
        var drinks = new HashSet<int>(Listed);

        foreach (var use in uses)
        {
            if (IsMarker(use.EndBuff1) || IsMarker(use.EndBuff2)) drinks.Add(use.Item);
        }

        var found = new HashSet<int>(drinks);

        foreach (var recipe in recipes)
        {
            if (recipe.IngredientItems.Any(drinks.Contains)) found.UnionWith(recipe.Products);
        }

        return found;
    }

    private static bool IsMarker(int buff) => buff == CaffeineBuff || Buffs.Contains(buff);
}
