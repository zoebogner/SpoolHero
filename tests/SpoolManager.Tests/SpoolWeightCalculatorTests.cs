using SpoolManager.Shared.DTOs.Spools;
using SpoolManager.Shared.Helpers;

namespace SpoolManager.Tests;

public class SpoolWeightCalculatorTests
{
    [Theory]
    [InlineData(180.0, 250, 180.0)]
    [InlineData(null, 250, 250.0)]
    [InlineData(0.0, 250, 250.0)]
    [InlineData(null, null, null)]
    [InlineData(null, 0, null)]
    public void EffectiveTarePrefersSpoolValue(double? spoolTare, int? materialTare, double? expected)
    {
        Assert.Equal((decimal?)expected, SpoolWeightCalculator.EffectiveTare((decimal?)spoolTare, materialTare));
    }

    [Theory]
    [InlineData(1180, 180, 1000)]
    [InlineData(500.55, 180, 320.6)]
    [InlineData(100, 180, 0)]
    public void RemainingFromGrossSubtractsTare(double gross, double tare, double expected)
    {
        Assert.Equal((decimal)expected, SpoolWeightCalculator.RemainingFromGross((decimal)gross, (decimal)tare));
    }

    [Theory]
    [InlineData(500, 1000, 50)]
    [InlineData(1200, 1000, 100)]
    [InlineData(333, 1000, 33.3)]
    public void PercentIsRelativeToNominalWeight(double remaining, int nominal, double expected)
    {
        Assert.Equal((decimal)expected, SpoolWeightCalculator.Percent((decimal)remaining, nominal));
    }

    [Fact]
    public void PercentIsNullWithoutNominalWeight()
    {
        Assert.Null(SpoolWeightCalculator.Percent(500, null));
    }

    [Theory]
    [InlineData(3000, 1000, 3000)]
    [InlineData(null, 1000, 1000)]
    [InlineData(0, 1000, 1000)]
    [InlineData(null, null, null)]
    public void EffectiveNominal_prefers_the_spool(int? spool, int? material, int? expected) =>
        Assert.Equal(expected, SpoolWeightCalculator.EffectiveNominal(spool, material));

    [Theory]
    [InlineData(250, null, null, 60)]
    [InlineData(1000, null, null, 153)]
    [InlineData(1000, 1000, 170, 170)]
    [InlineData(250, 1000, 170, 60)]
    [InlineData(500, 1000, 170, null)]
    [InlineData(null, null, null, null)]
    [InlineData(null, null, 170, 170)]
    public void Empty_weight_follows_the_spool_size(int? spool, int? material, int? materialTare, int? expected) =>
        Assert.Equal(expected, SpoolWeightCalculator.MaterialTare(spool, material, materialTare,
            [new() { WeightGrams = 250, SpoolWeightGrams = 60 }, new() { WeightGrams = 1000, SpoolWeightGrams = 153 }]));

    [Fact]
    public void Material_without_sizes_uses_its_empty_weight_for_every_spool() =>
        Assert.Equal(170, SpoolWeightCalculator.MaterialTare(750, 1000, 170, []));

    [Theory]
    [InlineData(1010, 1000, false)]
    [InlineData(1150, 1000, false)]
    [InlineData(900, 750, false)]
    [InlineData(1000, 750, true)]
    [InlineData(5000, null, false)]
    public void Impossible_amounts_are_noticed(double grams, int? full, bool expected) =>
        Assert.Equal(expected, SpoolWeightCalculator.IsMoreThanFull((decimal)grams, full));

    [Theory]
    [InlineData(862.5, 750, 112.5)]
    [InlineData(750, 750, 0)]
    [InlineData(200, 750, 0)]
    [InlineData(862.5, null, 0)]
    public void Extra_filament_is_what_exceeds_the_full_weight(double grams, int? full, double expected) =>
        Assert.Equal((decimal)expected, SpoolWeightCalculator.ExtraGrams((decimal)grams, full));

    [Theory]
    // Only the percentage was entered.
    [InlineData(0, 100, 1000, null, 1000, 100)]
    [InlineData(0, 33.3, 750, null, 249.8, 33.3)]
    [InlineData(0, 0, 1000, null, 0, 0)]
    // Another size than the material.
    [InlineData(100, 100, 1000, 100, 100, 100)]
    [InlineData(125, 50, 1000, 250, 125, 50)]
    [InlineData(3000, 100, 1000, 3000, 3000, 100)]
    // Already right.
    [InlineData(1000, 100, 1000, null, 1000, 100)]
    [InlineData(333, 33.3, 1000, null, 333, 33.3)]
    [InlineData(970, 100, 970, null, 970, 100)]
    // The percentage was left at its default, or is outdated.
    [InlineData(640, 100, 1000, null, 640, 64)]
    [InlineData(87.5, 100, 1000, null, 87.5, 8.8)]
    [InlineData(310, 50, 1000, null, 310, 31)]
    [InlineData(500, 0, 1000, null, 500, 50)]
    // Slightly overfilled.
    [InlineData(1020, 100, 1000, null, 1020, 100)]
    public void First_full_weight_keeps_what_was_entered(double grams, double percent, int full,
        int? expectedNominal, double expectedGrams, double expectedPercent) =>
        Assert.Equal((expectedNominal, (decimal)expectedGrams, (decimal)expectedPercent),
            SpoolWeightCalculator.WithFirstFullWeight((decimal)grams, (decimal)percent, full));

    private static SpoolDto Spool(decimal grams, decimal percent, int? full) =>
        new() { RemainingWeightGrams = grams, RemainingPercent = percent, NominalWeightGrams = full };

    [Fact]
    public void Group_percentage_ignores_spools_without_a_full_weight() =>
        Assert.Equal(50, SpoolWeightCalculator.GroupPercent([Spool(900, 100, null), Spool(500, 50, 1000)]));

    [Fact]
    public void Group_percentage_is_weighted_by_size() =>
        Assert.Equal(75, SpoolWeightCalculator.GroupPercent([Spool(3000, 100, 3000), Spool(0, 0, 1000)]));

    [Fact]
    public void Group_percentage_without_any_full_weight_is_the_average() =>
        Assert.Equal(60, SpoolWeightCalculator.GroupPercent([Spool(0, 100, null), Spool(0, 20, null)]));

    [Fact]
    public void Group_percentage_is_never_above_100_and_empty_groups_have_0()
    {
        Assert.Equal(100, SpoolWeightCalculator.GroupPercent([Spool(1050, 100, 1000)]));
        Assert.Equal(0, SpoolWeightCalculator.GroupPercent([]));
    }
}
