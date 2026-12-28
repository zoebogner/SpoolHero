using SpoolManager.Shared.Helpers;
using SpoolManager.Shared.Models;

namespace SpoolManager.Infrastructure.Services;

/// <summary>Finds the material that an OpenSpool tag describes among those of its brand and type.</summary>
public static class TagMaterialMatcher
{
    private const decimal WidthToleranceMm = 0.2m;

    /// <param name="diameterMm">Null if the tag has none, which means 1.75 mm in all tag formats.</param>
    public static FilamentMaterial? Best(IEnumerable<FilamentMaterial> candidates, string? subtype, string? colorHex, decimal? diameterMm)
    {
        var product = Words(subtype);
        var color = (colorHex ?? string.Empty).Trim().TrimStart('#');
        var width = diameterMm ?? OfdCatalog.DefaultDiameterMm;

        return candidates
            .Select(m => (Material: m, Product: ProductRank(m, product), Color: ColorRank(m, color)))
            // Tags without a subtype may stand for any product, so there the colour has a say first.
            .OrderByDescending(c => product.Length > 0 || c.Color > 0)
            .ThenByDescending(c => c.Product)
            .ThenByDescending(c => Math.Abs(c.Material.DiameterMm - width) <= WidthToleranceMm)
            .ThenByDescending(c => c.Color)
            .ThenBy(c => Math.Abs(c.Material.DiameterMm - width))
            .Select(c => c.Material)
            .FirstOrDefault();
    }

    /// <summary>
    /// The product on the tag, then products that contain its subtype, then the plain type: other tools use subtypes
    /// that SpoolHero does not know, e.g. "Basic".
    /// </summary>
    private static int ProductRank(FilamentMaterial m, string[] product)
    {
        var words = Words(m.ProductVariant());
        if (words.SequenceEqual(product))
            return 3;
        if (product.Length > 0 && product.All(words.Contains))
            return 2;
        return words.Length == 0 ? 1 : 0;
    }

    /// <summary>SpoolHero writes the nearest colour of the OpenSpool palette, so that counts as a match as well.</summary>
    private static int ColorRank(FilamentMaterial m, string color)
    {
        if (color.Length == 0)
            return 0;
        if (string.Equals(m.ColorHex, color, StringComparison.OrdinalIgnoreCase))
            return 2;
        return string.Equals(OpenSpoolService.NearestOpenSpoolHex(m.ColorHex), color, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
    }

    /// <summary>"PLA+" is written as "Plus" on tags, and other tools may write "+".</summary>
    private static string[] Words(string? variant) => (variant ?? string.Empty).ToLowerInvariant().Replace("+", " plus ")
        .Split([' ', '-', '_', '/'], StringSplitOptions.RemoveEmptyEntries);
}
