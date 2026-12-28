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
}
