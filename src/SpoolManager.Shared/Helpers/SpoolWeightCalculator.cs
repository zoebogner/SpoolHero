using SpoolManager.Shared.DTOs.Materials;
using SpoolManager.Shared.DTOs.Spools;

namespace SpoolManager.Shared.Helpers;

/// <summary>
/// Converts scale readings (filament + empty spool) into remaining filament.
/// </summary>
public static class SpoolWeightCalculator
{
    /// <summary>The empty spool weight to use: the spool's own value wins over the material default.</summary>
    public static decimal? EffectiveTare(decimal? spoolTare, int? materialTare) =>
        spoolTare is > 0 ? spoolTare : materialTare is > 0 ? materialTare : null;

    /// <summary>Filament on a full spool: the spool's own value wins over the material default.</summary>
    public static int? EffectiveNominal(int? spoolNominal, int? materialNominal) =>
        spoolNominal is > 0 ? spoolNominal : materialNominal is > 0 ? materialNominal : null;

    /// <summary>
    /// Empty weight of a spool of this size according to the material. Big and small spools weigh differently,
    /// so the material's own value only counts for its own size. Null if unknown.
    /// </summary>
    public static int? MaterialTare(int? spoolNominal, int? materialNominal, int? materialTare, IReadOnlyCollection<SpoolSizeOption> sizes)
    {
        var nominal = EffectiveNominal(spoolNominal, materialNominal);
        if (materialTare is > 0 && (sizes.Count == 0 || nominal == null || nominal == materialNominal))
            return materialTare;
        return sizes.FirstOrDefault(s => s.WeightGrams == nominal && s.SpoolWeightGrams is > 0)?.SpoolWeightGrams;
    }

    /// <summary>Filament beyond the full weight, e.g. 80 g if 830 g are on a 750 g spool. Spools are often overfilled a little.</summary>
    public static decimal ExtraGrams(decimal remainingGrams, int? nominalGrams) =>
        nominalGrams is > 0 ? Math.Max(0, remainingGrams - nominalGrams.Value) : 0;

    /// <summary>More filament than usual even on an overfilled spool, so its size or empty weight may be wrong.</summary>
    public static bool IsMoreThanFull(decimal remainingGrams, int? nominalGrams) =>
        nominalGrams is > 0 && remainingGrams > nominalGrams.Value * 1.2m;

    /// <summary>Remaining filament in grams for a gross scale reading.</summary>
    public static decimal RemainingFromGross(decimal grossGrams, decimal? tareGrams) =>
        Math.Round(Math.Max(0, grossGrams - (tareGrams ?? 0)), 1);

    /// <summary>Remaining percentage relative to the nominal filament weight, or null if unknown.</summary>
    public static decimal? Percent(decimal remainingGrams, int? nominalGrams) =>
        nominalGrams is > 0 ? Math.Round(Math.Min(100, remainingGrams / nominalGrams.Value * 100m), 1) : null;

    /// <summary>Amounts that filament is commonly sold in.</summary>
    private static readonly int[] CommonSizes =
    [
        50, 75, 100, 200, 250, 300, 350, 500, 750, 800, 850, 900, 1000, 1100, 1500, 2000, 2300, 2500, 3000, 3500, 4000,
        4500, 5000, 8000, 9000, 10000
    ];

    /// <summary>
    /// What a spool holds once the full weight of its material becomes known. Until then, grams and percentage were
    /// entered independently and the percentage stayed at 100 if only the grams were:
    /// - Without grams, the percentage counts, e.g. 100 % of 1000 g.
    /// - If both fit a common size, the spool has another size than the material and keeps it, e.g. 100 g and 100 %.
    /// - Otherwise the percentage was never right and follows from the grams, e.g. 640 g and 100 %.
    /// </summary>
    public static (int? Nominal, decimal Grams, decimal Percent) WithFirstFullWeight(decimal grams, decimal percent, int fullGrams)
    {
        if (grams <= 0)
            return (null, Math.Round(percent / 100m * fullGrams, 1), percent);

        // Percentages are rounded to one decimal.
        decimal Difference(int size) => Math.Abs(grams / size * 100m - percent);
        var size = CommonSizes.Prepend(fullGrams).MinBy(Difference);
        return percent > 0 && size != fullGrams && Difference(fullGrams) > 0.1m && Difference(size) <= 0.1m
            ? (size, grams, percent)
            : (null, grams, Percent(grams, fullGrams) ?? percent);
    }

    /// <summary>
    /// How full a group of spools is, weighted by their size. Only spools with a known full weight count;
    /// if there are none, it is the average of the percentages.
    /// </summary>
    public static decimal GroupPercent(IReadOnlyCollection<SpoolDto> spools)
    {
        var known = spools.Where(s => s.FullWeightGrams != null).ToList();
        if (known.Count > 0)
            return Math.Min(100, known.Sum(s => s.RemainingWeightGrams) / known.Sum(s => (decimal)s.FullWeightGrams!.Value) * 100m);
        return spools.Count > 0 ? spools.Average(s => s.RemainingPercent) : 0;
    }
}
