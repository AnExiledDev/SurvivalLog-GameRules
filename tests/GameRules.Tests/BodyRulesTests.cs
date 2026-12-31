using System;
using System.Collections.Generic;
using System.Linq;
using GameRules.Core;
using Xunit;

namespace GameRules.Tests;

public sealed class XpScaleTests
{
    [Fact]
    public void At_the_games_rate_every_gain_is_untouched()
    {
        var xp = new XpScale();

        Assert.Equal(7, xp.Base(skill: 1, exp: 7));
        Assert.Equal(7, xp.Discovery(7));
    }

    [Fact]
    public void A_whole_multiplier_multiplies_each_gain()
    {
        var xp = new XpScale();

        xp.Use(3f);

        Assert.Equal(15, xp.Base(1, 5));
    }

    [Fact]
    public void Small_gains_at_a_fractional_rate_add_up_to_the_right_total()
    {
        var xp = new XpScale();

        xp.Use(1.5f);

        var gains = Enumerable.Range(0, 10).Select(_ => xp.Base(1, 1)).ToList();

        Assert.Equal(new[] { 1, 2, 1, 2, 1, 2, 1, 2, 1, 2 }, gains);
    }

    [Fact]
    public void A_low_rate_still_pays_out_once_the_parts_reach_a_whole_point()
    {
        var xp = new XpScale();

        xp.Use(0.1f);

        var total = Enumerable.Range(0, 30).Sum(_ => xp.Base(1, 1));

        Assert.Equal(3, total);
    }

    [Fact]
    public void Each_skill_keeps_its_own_left_over_part()
    {
        var xp = new XpScale();

        xp.Use(0.5f);
        xp.Base(skill: 1, exp: 1);

        Assert.Equal(0, xp.Base(skill: 2, exp: 1));
        Assert.Equal(1, xp.Base(skill: 1, exp: 1));
    }

    [Fact]
    public void A_new_rate_drops_the_old_rates_left_over_part()
    {
        var xp = new XpScale();

        xp.Use(0.5f);
        xp.Base(1, 1);
        xp.Use(0.6f);

        Assert.Equal(0, xp.Base(1, 1));
    }

    [Fact]
    public void Zero_gives_no_xp_at_all()
    {
        var xp = new XpScale();

        xp.Use(0f);

        Assert.Equal(0, xp.Base(1, 50));
        Assert.Equal(0, xp.Discovery(50));
    }

    [Fact]
    public void A_discovery_is_rounded_but_never_to_nothing()
    {
        var xp = new XpScale();

        xp.Use(0.1f);

        Assert.Equal(1, xp.Discovery(3));
        Assert.Equal(2, xp.Discovery(15));
    }

    [Fact]
    public void Back_at_the_games_rate_nothing_left_over_is_paid()
    {
        var xp = new XpScale();

        xp.Use(0.5f);
        xp.Base(1, 1);
        xp.Use(1f);

        Assert.Equal(1, xp.Base(1, 1));
    }

    [Fact]
    public void Xp_carried_over_from_an_earlier_run_is_not_scaled_again()
    {
        Assert.False(XpScale.Scales(XpScale.InheritSource));
        Assert.True(XpScale.Scales(0));
    }
}

public sealed class StaminaChangeTests
{
    private const float Cost = 0.5f;
    private const float Strength = 2f;
    private const int SportsDrink = 2131;

    /// <summary>What the tables give: Sports Drink by its buff, a latte by its caffeine, and the listed ones.</summary>
    private static readonly IReadOnlySet<int> Found = Stimulants.Find(
        new[] { new ItemUse(SportsDrink, 20020, 0), new ItemUse(12285, Stimulants.CaffeineBuff, 0) },
        Array.Empty<MixRecipe>());

    [Theory]
    [InlineData(StaminaChange.ArgsAction, StaminaChange.SourceAction)]
    [InlineData(StaminaChange.ArgsNone, StaminaChange.SourceFurniture)]
    [InlineData(StaminaChange.ArgsNone, StaminaChange.SourceNone)]
    public void A_cost_from_an_action_is_scaled(int args, int source)
    {
        Assert.Equal(Cost, StaminaChange.Factor(-10f, args, source, 0, Cost, Strength, Found));
    }

    [Fact]
    public void Stamina_lost_over_time_is_not_an_action_cost()
    {
        const int natural = 3;

        Assert.Equal(1f, StaminaChange.Factor(-1f, natural, StaminaChange.SourceNone, 0, Cost, Strength, Found));
    }

    [Fact]
    public void Stamina_a_buff_takes_is_not_an_action_cost()
    {
        Assert.Equal(1f, StaminaChange.Factor(-5f, StaminaChange.ArgsNone, StaminaChange.SourceBuff, 24030, Cost, Strength, Found));
    }

    [Theory]
    [InlineData(SportsDrink)]
    [InlineData(12285)]
    public void A_stimulant_drink_found_in_the_tables_gives_its_scaled_stamina(int drink)
    {
        Assert.Equal(Strength, StaminaChange.Factor(30f, StaminaChange.ArgsNone, StaminaChange.SourceItem, drink, Cost, Strength, Found));
    }

    [Fact]
    public void A_listed_stimulant_gives_its_scaled_stamina_before_the_tables_are_read()
    {
        const int coffee = 7;

        Assert.Equal(Strength, StaminaChange.Factor(20f, StaminaChange.ArgsNone, StaminaChange.SourceItem, coffee, Cost, Strength, Stimulants.Listed));
    }

    [Fact]
    public void A_stimulant_buff_ticking_gives_its_scaled_stamina()
    {
        const int stimulantsBuff = 24040;

        Assert.Equal(Strength, StaminaChange.Factor(5f, StaminaChange.ArgsNone, StaminaChange.SourceBuff, stimulantsBuff, Cost, Strength, Found));
    }

    [Fact]
    public void Stamina_from_food_or_sleep_is_left_alone()
    {
        const int cannedFood = 2001;

        Assert.Equal(1f, StaminaChange.Factor(10f, StaminaChange.ArgsNone, StaminaChange.SourceItem, cannedFood, Cost, Strength, Found));
        Assert.Equal(1f, StaminaChange.Factor(5f, StaminaChange.ArgsAction, StaminaChange.SourceAction, 5, Cost, Strength, Found));
    }

    [Fact]
    public void A_stimulant_id_only_counts_from_its_own_source()
    {
        Assert.Equal(1f, StaminaChange.Factor(5f, StaminaChange.ArgsNone, StaminaChange.SourceBuff, SportsDrink, Cost, Strength, Found));
    }

    [Fact]
    public void A_cost_is_never_treated_as_a_stimulant_gain()
    {
        const int adrenaline = 2403;

        Assert.Equal(1f, StaminaChange.Factor(-5f, StaminaChange.ArgsNone, StaminaChange.SourceItem, adrenaline, Cost, Strength, Found));
    }
}

/// <summary>Rows copied from the game's tables in 1.2.24330: each drink's buffs when used, and two mixed drink recipes.</summary>
public sealed class StimulantsTests
{
    private const int Drunk = 20021;
    private const int TasteOfHome = 24120;
    private const int AdrenalineBuff = 24030;

    private static readonly ItemUse[] Uses =
    {
        new(12285, Stimulants.CaffeineBuff, 0),         // Latte (Perfect)
        new(12445, Stimulants.CaffeineBuff, 0),         // Cappuccino (Perfect)
        new(12449, Stimulants.CaffeineBuff, 0),         // Honey Coffee (Perfect)
        new(13988, Stimulants.CaffeineBuff, 0),         // Civet Coffee (Perfect)
        new(52445, TasteOfHome, Stimulants.CaffeineBuff), // the cappuccino she makes
        new(52449, TasteOfHome, Stimulants.CaffeineBuff), // the honey coffee she makes
        new(2131, 20020, 0),                            // Sports Drink
        new(2404, 24040, 0),                            // Stimulants
        new(2403, AdrenalineBuff, 0),                   // Adrenaline
        new(12428, 0, 0),                               // a coffee that went wrong
        new(13991, 0, 0),                               // a Civet Coffee that went wrong
        new(2181, Drunk, 0),                            // vodka
        new(15621, Drunk, 0),                           // vodka and coffee, mixed
        new(15600, Drunk, 0),                           // whisky and soda, mixed
    };

    private static readonly int[] Coffee = { 12425, 12426, 12427, 12428, 13988, 13989, 13990, 13991 };

    private static readonly MixRecipe[] Recipes =
    {
        new(new[] { 15621, 15622, 15623 }, new[] { 2181 }.Concat(Coffee).ToArray()),
        new(new[] { 15600, 15601, 15602 }, new[] { 2137, 2142 }),
    };

    private static readonly IReadOnlySet<int> Found = Stimulants.Find(Uses, Recipes);

    [Theory]
    [InlineData(12285)]
    [InlineData(12445)]
    [InlineData(12449)]
    [InlineData(13988)]
    [InlineData(52445)]
    [InlineData(52449)]
    public void A_drink_that_gives_caffeine_is_a_stimulant(int drink)
    {
        Assert.Contains(drink, Found);
    }

    [Theory]
    [InlineData(2131)]
    [InlineData(2404)]
    public void A_drink_that_gives_a_stamina_buff_is_a_stimulant(int drink)
    {
        Assert.Contains(drink, Found);
    }

    [Fact]
    public void The_stimulants_no_table_marks_are_always_there()
    {
        var noTables = Stimulants.Find(Array.Empty<ItemUse>(), Array.Empty<MixRecipe>());

        Assert.Equal(Stimulants.Listed.OrderBy(id => id), noTables.OrderBy(id => id));
        Assert.Contains(2403, noTables);
        Assert.Contains(7, noTables);
    }

    [Theory]
    [InlineData(12428)]
    [InlineData(13991)]
    public void A_coffee_that_went_wrong_gives_no_stamina_so_it_is_no_stimulant(int drink)
    {
        Assert.DoesNotContain(drink, Found);
    }

    [Fact]
    public void A_drink_that_only_gets_you_drunk_is_no_stimulant()
    {
        Assert.DoesNotContain(2181, Found);
    }

    [Theory]
    [InlineData(15621)]
    [InlineData(15622)]
    [InlineData(15623)]
    public void Every_quality_of_a_mixed_drink_made_with_coffee_is_a_stimulant(int drink)
    {
        Assert.Contains(drink, Found);
    }

    [Fact]
    public void A_mixed_drink_with_no_coffee_is_no_stimulant()
    {
        Assert.DoesNotContain(15600, Found);
    }

    [Fact]
    public void A_new_mixed_drink_made_with_sports_drink_is_a_stimulant()
    {
        const int newDrink = 15700;
        var withSportsDrink = new MixRecipe(new[] { newDrink }, new[] { 2181, 2131 });

        Assert.Contains(newDrink, Stimulants.Find(Uses, new[] { withSportsDrink }));
    }
}

public sealed class CapKeeperTests
{
    [Fact]
    public void The_first_check_adds_the_whole_extra()
    {
        var keeper = new CapKeeper();

        Assert.Equal(50, keeper.Next(character: 1, wanted: 50));
    }

    [Fact]
    public void Later_checks_add_nothing_more()
    {
        var keeper = new CapKeeper();

        keeper.Next(1, 50);

        Assert.Equal(0, keeper.Next(1, 50));
    }

    [Fact]
    public void A_changed_setting_adds_or_takes_only_the_difference()
    {
        var keeper = new CapKeeper();

        keeper.Next(1, 50);

        Assert.Equal(30, keeper.Next(1, 80));
        Assert.Equal(-100, keeper.Next(1, -20));
    }

    [Fact]
    public void Back_at_zero_everything_the_mod_added_is_taken_back()
    {
        var keeper = new CapKeeper();

        keeper.Next(1, 50);
        keeper.Next(1, 80);

        Assert.Equal(-80, keeper.Next(1, 0));
        Assert.Equal(0, keeper.Added);
    }

    [Fact]
    public void A_different_character_gets_the_whole_extra()
    {
        var keeper = new CapKeeper();

        keeper.Next(1, 50);

        Assert.Equal(50, keeper.Next(2, 50));
    }

    [Fact]
    public void A_cleared_character_gets_the_whole_extra_again()
    {
        var keeper = new CapKeeper();

        keeper.Next(1, 50);
        keeper.Forget(1);

        Assert.Equal(50, keeper.Next(1, 50));
    }

    [Fact]
    public void Clearing_some_other_character_changes_nothing()
    {
        var keeper = new CapKeeper();

        keeper.Next(1, 50);
        keeper.Forget(2);

        Assert.Equal(0, keeper.Next(1, 50));
    }
}

public sealed class BodySettingsTests
{
    private static readonly IReadOnlySet<int> Found = new HashSet<int>(Stimulants.Listed) { 2131, 12285 };

    [Fact]
    public void The_games_rules_set_no_daily_limit()
    {
        Assert.Empty(BodySettings.Game.DailyLimitChanges(Found));
    }

    [Fact]
    public void A_daily_limit_goes_on_every_stimulant()
    {
        var changes = (BodySettings.Game with { StimulantDailyLimit = 2 }).DailyLimitChanges(Found);

        Assert.Equal(Found.OrderBy(id => id), changes.Keys.OrderBy(id => id));
        Assert.All(changes.Values, change => Assert.Equal(2f, change.Apply(0f)));
    }

    [Fact]
    public void Each_limit_has_its_own_key()
    {
        var changes = (BodySettings.Game with { StimulantDailyLimit = 1 }).DailyLimitChanges(Found);

        Assert.Equal(changes.Count, changes.Values.Select(change => change.Key).Distinct().Count());
        Assert.Equal("DailyMax_2131", changes[2131].Key);
    }

    [Fact]
    public void Turning_the_limit_off_puts_the_games_no_limit_back()
    {
        var keeper = new TableKeeper();
        var key = BodySettings.DailyLimitKey(2131);
        var limited = (BodySettings.Game with { StimulantDailyLimit = 2 }).DailyLimitChanges(Found);

        keeper.Target(key, entryId: 1, entryValue: 0f, limited[2131]);

        BodySettings.Game.DailyLimitChanges(Found).TryGetValue(2131, out var off);

        Assert.Equal(0f, keeper.Target(key, 1, 2f, off));
    }

    [Fact]
    public void The_stimulants_are_looked_up_only_while_a_stimulant_setting_is_on()
    {
        Assert.False(BodySettings.Game.NeedsStimulants);
        Assert.False((BodySettings.Game with { ActionStaminaCost = 0.5f }).NeedsStimulants);
        Assert.True((BodySettings.Game with { StimulantStrength = 2f }).NeedsStimulants);
        Assert.True((BodySettings.Game with { StimulantDailyLimit = 1 }).NeedsStimulants);
    }
}

public sealed class BookGainsTests
{
    private const int MaxStamina = 13;
    private const int MaxSatiety = 11;
    private static readonly BuffLists Empty = new(Array.Empty<int>(), Array.Empty<int>(), Array.Empty<int>());

    [Fact]
    public void At_the_games_gain_the_row_is_left_alone()
    {
        Assert.Null(BookGains.Lists(Empty, new[] { 3005, MaxStamina }, times: 1));
    }

    [Fact]
    public void A_book_at_three_times_gives_its_buff_two_more_times()
    {
        var lists = BookGains.Lists(Empty, new[] { 3005, MaxStamina }, times: 3)!;

        Assert.Equal(new[] { MaxStamina, MaxStamina }, lists.Buffs);
        Assert.Equal(new[] { 1, 1 }, lists.TargetTypes);
        Assert.Equal(new[] { 0, 0 }, lists.TargetIds);
    }

    [Fact]
    public void A_book_that_raises_every_stat_doubles_each_of_them()
    {
        var all = new[] { 11, 12, 13, 14, 15 };
        var game = new BuffLists(all, new[] { 1, 1, 1, 1, 1 }, new[] { 0, 0, 0, 0, 0 });

        var lists = BookGains.Lists(game, new[] { 3010, 0 }, times: 2)!;

        Assert.All(all, buff => Assert.Equal(2, lists.Buffs.Count(given => given == buff)));
        Assert.Equal(lists.Buffs.Count, lists.TargetTypes.Count);
        Assert.Equal(lists.Buffs.Count, lists.TargetIds.Count);
    }

    [Fact]
    public void A_books_other_buffs_are_kept_and_given_once()
    {
        var game = new BuffLists(new[] { 90 }, new[] { 2 }, new[] { 7 });

        var lists = BookGains.Lists(game, new[] { 0, MaxSatiety }, times: 2)!;

        Assert.Equal(new[] { 90, MaxSatiety }, lists.Buffs);
        Assert.Equal(new[] { 2, 1 }, lists.TargetTypes);
        Assert.Equal(new[] { 7, 0 }, lists.TargetIds);
    }

    [Fact]
    public void A_book_that_raises_no_maximum_is_left_alone()
    {
        Assert.Null(BookGains.Lists(Empty, new[] { 3011, 0 }, times: 5));
    }

    [Fact]
    public void Lists_that_do_not_line_up_are_left_alone()
    {
        var game = new BuffLists(new[] { MaxSatiety }, Array.Empty<int>(), Array.Empty<int>());

        Assert.Null(BookGains.Lists(game, new[] { 0, MaxStamina }, times: 2));
    }
}
