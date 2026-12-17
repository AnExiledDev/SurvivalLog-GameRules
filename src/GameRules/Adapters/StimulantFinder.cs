using System;
using System.Collections.Generic;
using ExiledToolkit.Game;
using GameCore.HotUpdate;
using GameRules.Core;
using EffectTable = Il2CppSystem.Collections.Generic.Dictionary<int, GameCore.HotUpdate.Config_Effect>;
using IngredientTable = Il2CppSystem.Collections.Generic.Dictionary<int, GameCore.HotUpdate.Config_BartendIngredient>;
using ItemTable = Il2CppSystem.Collections.Generic.Dictionary<int, GameCore.HotUpdate.Config_Item>;
using RecipeTable = Il2CppSystem.Collections.Generic.Dictionary<int, GameCore.HotUpdate.Config_BartendRecipe>;

namespace GameRules.Adapters;

/// <summary>
/// Finds the stimulant items in the game's tables. A drink's buffs are in the effect row its UseAction names
/// (ConfigManager.Get_Config_Effect(item.UseAction), ItemEndBuff01 and 02, as Furniture.BuildBartendBuffs reads them),
/// and a mixed drink's ingredients are in Config_BartendRecipe.PartIds, each one a Config_BartendIngredient with the items
/// that can stand in for it. The game builds its tables once, so one pass finds them all. It runs only while a stimulant
/// setting is on, and is tried every two seconds until the tables have loaded.
/// </summary>
internal sealed class StimulantFinder
{
    private readonly TablePass _pass = new(retrySeconds: 2f);
    private readonly Action<IReadOnlySet<int>> _found;
    private readonly Action<string> _log;
    private bool _isWanted;
    private bool _isFound;

    public StimulantFinder(Action<IReadOnlySet<int>> found, Action<string> log)
    {
        _found = found;
        _log = log;
    }

    /// <summary>Called on the main thread at start and after each change.</summary>
    public void Use(BodySettings settings) => _isWanted = settings.NeedsStimulants;

    public void Tick(float now)
    {
        if (_isFound || !_isWanted || !_pass.IsDue(now)) return;

        var config = GameSingleton.Existing<ConfigManager>();
        var items = config?._Config_Item_Dict;
        var effects = config?._Config_Effect_Dict;
        var recipes = config?._Config_BartendRecipe_Dict;
        var ingredients = config?._Config_BartendIngredient_Dict;

        if (items == null || effects == null || recipes == null || ingredients == null) return;

        if (items.Count == 0 || effects.Count == 0) return;

        // The tables do not change after this, so a pass that failed would fail the same way again.
        _isFound = true;
        _pass.Done();

        var found = Stimulants.Find(Uses(items, effects), Recipes(recipes, ingredients));

        _found(found);
        _log($"{found.Count} items count as stimulants");
    }

    private static List<ItemUse> Uses(ItemTable items, EffectTable effects)
    {
        var uses = new List<ItemUse>();

        foreach (var item in items.Values)
        {
            if (item == null || item._UseAction_k__BackingField <= 0) continue;

            if (!effects.TryGetValue(item._UseAction_k__BackingField, out var effect) || effect == null) continue;

            uses.Add(new ItemUse(item._ID_k__BackingField, effect._ItemEndBuff01_k__BackingField, effect._ItemEndBuff02_k__BackingField));
        }

        return uses;
    }

    private static List<MixRecipe> Recipes(RecipeTable recipes, IngredientTable ingredients)
    {
        var read = new List<MixRecipe>();

        foreach (var recipe in recipes.Values)
        {
            if (recipe?._PartIds_k__BackingField is not { } parts || recipe._ProductIds_k__BackingField is not { } products) continue;

            var ingredientItems = new List<int>();

            foreach (var part in parts)
            {
                if (ingredients.TryGetValue(part, out var ingredient) && ingredient?._ItemIds_k__BackingField is { } ids)
                {
                    foreach (var id in ids) ingredientItems.Add(id);
                }
            }

            var productIds = new List<int>();

            foreach (var product in products) productIds.Add(product);

            read.Add(new MixRecipe(productIds, ingredientItems));
        }

        return read;
    }
}
