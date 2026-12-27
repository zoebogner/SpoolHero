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
    /// The permanent UUID wins, then the derived id, then UUIDs that OFD merged into this variant.
    /// </summary>
    public static List<(OfdVariant Variant, FilamentMaterial? Existing)> Match(
        IReadOnlyList<OfdVariant> variants, IReadOnlyList<FilamentMaterial> existing)
    {
        var byUuid = Index(existing, m => m.OfdVariantUuid);
        var byId = Index(existing, m => m.OfdVariantId);
        var used = new HashSet<Guid>();
        var result = new FilamentMaterial?[variants.Count];

        void Pass(Func<OfdVariant, IEnumerable<string?>> keys, Dictionary<string, FilamentMaterial> index)
        {
            for (var i = 0; i < variants.Count; i++)
            {
                if (result[i] != null)
                    continue;
                foreach (var key in keys(variants[i]))
                {
                    if (key == null || !index.TryGetValue(key, out var m) || !used.Add(m.Id))
                        continue;
                    result[i] = m;
                    break;
                }
            }
        }

        Pass(v => [v.Uuid], byUuid);
        Pass(v => [v.Id], byId);
        Pass(v => v.MovedFrom, byUuid);

        return variants.Select((v, i) => (v, result[i])).ToList();
    }

    private static Dictionary<string, FilamentMaterial> Index(IEnumerable<FilamentMaterial> materials, Func<FilamentMaterial, string?> key) =>
        materials.Where(m => !string.IsNullOrEmpty(key(m)))
            .GroupBy(m => key(m)!)
            .ToDictionary(g => g.Key, g => g.First());
}
