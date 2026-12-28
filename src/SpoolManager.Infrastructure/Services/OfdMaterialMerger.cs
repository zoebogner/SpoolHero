using SpoolManager.Shared.Helpers;
using SpoolManager.Shared.Models;

namespace SpoolManager.Infrastructure.Services;

/// <summary>Decides how OFD data ends up in SpoolHero's global materials.</summary>
public static class OfdMaterialMerger
{
    public static FilamentMaterial Create(OfdVariant v)
    {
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
            DiameterMm = 1.75m,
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
        var before = (m.ProductName, m.Traits, m.OfdFilamentId, m.OfdVariantId, m.OfdVariantUuid);

        if (string.IsNullOrWhiteSpace(m.ProductName))
            m.ProductName = v.ProductName;
        // Not editable in SpoolHero, so OFD is always right.
        m.Traits = MaterialTraits.Serialize(v.Traits);

        m.OfdFilamentId = v.FilamentId;
        m.OfdVariantId = v.Id;
        m.OfdVariantUuid = v.Uuid ?? m.OfdVariantUuid;

        return before != (m.ProductName, m.Traits, m.OfdFilamentId, m.OfdVariantId, m.OfdVariantUuid);
    }

    /// <summary>
    /// Pairs every variant with the material it was imported as, if there is one. A material is used at most once.
    /// The permanent UUID wins. The derived id is made of names, which OFD can give to another variant after a rename,
    /// so it only counts for materials without a UUID or with one that OFD no longer lists. UUIDs that OFD merged into
    /// a variant come before the latter.
    /// </summary>
    public static List<(OfdVariant Variant, FilamentMaterial? Existing)> Match(
        IReadOnlyList<OfdVariant> variants, IReadOnlyList<FilamentMaterial> existing)
    {
        var byUuid = existing.Where(m => !string.IsNullOrEmpty(m.OfdVariantUuid)).ToLookup(m => m.OfdVariantUuid!);
        var byId = existing.Where(m => !string.IsNullOrEmpty(m.OfdVariantId)).ToLookup(m => m.OfdVariantId!);
        var listed = variants.Select(v => v.Uuid).OfType<string>().ToHashSet();
        var merged = variants.SelectMany(v => v.MovedFrom).ToHashSet();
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

        // Every pass runs over all variants, so the order of the CSV rows makes no difference.
        Pass(v => v.Uuid == null ? [] : byUuid[v.Uuid]);
        Pass(v => byId[v.Id].Where(IsLegacy));
        Pass(v => v.MovedFrom.Where(id => !listed.Contains(id)).SelectMany(id => byUuid[id]));
        Pass(v => byId[v.Id]
            .Where(m => !IsLegacy(m) && !listed.Contains(m.OfdVariantUuid!) && !merged.Contains(m.OfdVariantUuid!)));

        return variants.Select((v, i) => (v, result[i])).ToList();
    }

    /// <summary>Imported before SpoolHero stored OFD's permanent id.</summary>
    private static bool IsLegacy(FilamentMaterial m) => string.IsNullOrEmpty(m.OfdVariantUuid);
}
