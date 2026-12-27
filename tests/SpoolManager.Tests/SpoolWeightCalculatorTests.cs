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
    [InlineData(1150, 1000, true)]
    [InlineData(5000, null, false)]
    public void Impossible_amounts_are_noticed(double grams, int? full, bool expected) =>
        Assert.Equal(expected, SpoolWeightCalculator.IsMoreThanFull((decimal)grams, full));
}
