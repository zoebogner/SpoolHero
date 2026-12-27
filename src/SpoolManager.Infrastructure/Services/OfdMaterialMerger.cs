using SpoolManager.Shared.Helpers;
using SpoolManager.Shared.Models;

namespace SpoolManager.Infrastructure.Services;

/// <summary>Decides how OFD data ends up in SpoolHero's global materials.</summary>
public static class OfdMaterialMerger
{
    /// <summary>"3 mm" filament is sold as 2.85 mm, so widths this close mean the same filament.</summary>
    private const decimal SameWidthToleranceMm = 0.2m;

    public static FilamentMaterial Create(OfdVariant v)
    {
        var sizes = v.Sizes;
        return new FilamentMaterial
        {
            Id = Guid.NewGuid(),
            ProjectId = null,
            Type = v.Type,
            ProductName = v.ProductName,
            Brand = v.Brand,
            ColorHex = v.ColorHex,
            ColorName = v.ColorName,
            MinTempCelsius = v.MinTemp,
            MaxTempCelsius = v.MaxTemp,
            BedTempCelsius = v.BedTemp,
            DiameterMm = v.DiameterMm,
            // With several sizes the weight belongs to the individual spool, not to the material.
            WeightGrams = sizes.Count == 1 ? sizes[0].WeightGrams : null,
            SpoolWeightGrams = sizes.Count == 1 ? sizes[0].SpoolWeightGrams : null,
            SizeOptions = SpoolSizes.Serialize(sizes),
            DensityGCm3 = v.Density,
            DryTempCelsius = v.DryTemp,
            Traits = MaterialTraits.Serialize(v.Traits),
            IsPublic = true,
            OfdFilamentId = v.FilamentId,
            OfdVariantId = v.Id,
            OfdVariantUuid = v.Uuid,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    /// <summary>
    /// Fills in what an already imported material is missing. Values that are set stay untouched, because an
    /// admin may have corrected them. Returns whether anything changed.
    /// </summary>
    public static bool Fill(FilamentMaterial m, OfdVariant v)
    {
        var before = (m.ProductName, m.Traits, m.WeightGrams, m.SpoolWeightGrams, m.SizeOptions, m.DiameterMm,
            m.OfdFilamentId, m.OfdVariantId, m.OfdVariantUuid);

        // Earlier imports stored 1.75 mm for everything, even for filament that only exists in 2.85 mm.
        // Such rows have no UUID yet, so this correction happens once.
        if (IsLegacy(m) && m.DiameterMm == OfdCatalog.DefaultDiameterMm)
            m.DiameterMm = v.DiameterMm;

        if (string.IsNullOrWhiteSpace(m.ProductName))
            m.ProductName = v.ProductName;
        // Not editable in SpoolHero, so OFD is always right.
        m.Traits = MaterialTraits.Serialize(v.Traits);

        var sizes = v.Sizes;
        // Keep the known sizes if OFD no longer lists this width.
        if (sizes.Count > 0)
            m.SizeOptions = SpoolSizes.Serialize(sizes);
        if (m.WeightGrams is not > 0 && sizes.Count == 1)
            m.WeightGrams = sizes[0].WeightGrams;
        if (m.SpoolWeightGrams is not > 0)
            m.SpoolWeightGrams = sizes.FirstOrDefault(s => s.WeightGrams == m.WeightGrams)?.SpoolWeightGrams ?? m.SpoolWeightGrams;

        m.OfdFilamentId = v.FilamentId;
        m.OfdVariantId = v.Id;
        m.OfdVariantUuid = v.Uuid ?? m.OfdVariantUuid;

        return before != (m.ProductName, m.Traits, m.WeightGrams, m.SpoolWeightGrams, m.SizeOptions, m.DiameterMm,
            m.OfdFilamentId, m.OfdVariantId, m.OfdVariantUuid);
    }

    /// <summary>
    /// Pairs every variant with the material it was imported as, if there is one. A material is used at most once.
    /// The permanent UUID wins, then the derived id, then UUIDs that OFD merged into this variant, always in the
    /// same width. Materials whose width OFD does not list are kept and only paired to fill in missing details.
    /// </summary>
    public static List<(OfdVariant Variant, FilamentMaterial? Existing)> Match(
        IReadOnlyList<OfdVariant> variants, IReadOnlyList<FilamentMaterial> existing)
    {
        var byUuid = existing.Where(m => !string.IsNullOrEmpty(m.OfdVariantUuid)).ToLookup(m => m.OfdVariantUuid!);
        var byId = existing.Where(m => !string.IsNullOrEmpty(m.OfdVariantId)).ToLookup(m => m.OfdVariantId!);
        var used = new HashSet<Guid>();
        var result = new FilamentMaterial?[variants.Count];

        void Pass(Func<OfdVariant, IEnumerable<FilamentMaterial>> candidates)
        {
            for (var i = 0; i < variants.Count; i++)
            {
                result[i] ??= candidates(variants[i]).FirstOrDefault(m => !used.Contains(m.Id));
                if (result[i] is { } match)
                    used.Add(match.Id);
            }
        }

        IEnumerable<FilamentMaterial> Same(OfdVariant v) =>
            (v.Uuid == null ? [] : byUuid[v.Uuid]).Concat(byId[v.Id]);

        Pass(v => Same(v).Where(m => m.DiameterMm == v.DiameterMm));
        Pass(v => v.MovedFrom.SelectMany(id => byUuid[id]).Where(m => m.DiameterMm == v.DiameterMm));
        Pass(v => Same(v).Where(m => Math.Abs(m.DiameterMm - v.DiameterMm) <= SameWidthToleranceMm
            || IsLegacy(m) && m.DiameterMm == OfdCatalog.DefaultDiameterMm));

        var pairs = variants.Select((v, i) => (Variant: v, Existing: result[i])).ToList();
        foreach (var v in variants.DistinctBy(v => v.Id))
        {
            foreach (var m in Same(v).Where(m => used.Add(m.Id)))
                pairs.Add((v with { DiameterMm = m.DiameterMm, Sizes = [] }, m));
        }
        return pairs;
    }

    /// <summary>Imported before SpoolHero stored OFD's permanent id.</summary>
    private static bool IsLegacy(FilamentMaterial m) => string.IsNullOrEmpty(m.OfdVariantUuid);
}
