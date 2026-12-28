using SpoolManager.Shared.Models;

namespace SpoolManager.Shared.Helpers;

/// <summary>
/// Builds display names from brand, type and product name. Product names usually repeat the type
/// ("RAPID PETG", "PETG-CF") and sometimes the brand, so simply joining the parts would duplicate words.
/// </summary>
public static class MaterialNames
{
    private static readonly char[] Separators = [' ', '-', '_', '/', '·', '™', '®'];

    /// <summary>Type and product without the brand, e.g. "RAPID PETG", "PLA Matte" or just "PETG".</summary>
    public static string Label(string? brand, string? type, string? productName)
    {
        var t = (type ?? string.Empty).Trim();
        var name = WithoutBrand(brand, productName);
        if (name.Length == 0)
            return t;
        return t.Length == 0 || IndexOfType(name, t) >= 0 ? name : $"{t} {name}";
    }

    /// <summary>Brand, type and product, e.g. "ELEGOO RAPID PETG".</summary>
    public static string Full(string? brand, string? type, string? productName) =>
        $"{brand?.Trim()} {Label(brand, type, productName)}".Trim();

    /// <summary>What distinguishes the product from its plain type, e.g. "RAPID" or "CF"; null if nothing does.</summary>
    public static string? Variant(string? brand, string? type, string? productName)
    {
        var t = (type ?? string.Empty).Trim();
        var name = WithoutBrand(brand, productName);
        var index = t.Length == 0 ? -1 : IndexOfType(name, t);
        if (index >= 0)
        {
            var after = name[(index + t.Length)..];
            if (after.StartsWith('+'))
                after = " Plus " + after[1..];
            var before = name[..index];
            // "ePLA": the single letter belongs to the type and says nothing on its own.
            if (before.Length > 0 && char.IsLetter(before[^1]) && (before.Length == 1 || Separators.Contains(before[^2])))
                before = before[..^1];
            name = $"{before.Trim(Separators)} {after.Trim(Separators)}";
        }

        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => !w.Equals("filament", StringComparison.OrdinalIgnoreCase)
                     && !w.Equals("filaments", StringComparison.OrdinalIgnoreCase));
        var variant = string.Join(' ', words).Replace("\"", "").Replace("'", "").Trim(Separators);
        return variant.Length == 0 ? null : variant;
    }

    public static string ProductLabel(this FilamentMaterial m) => Label(m.Brand, m.Type, m.ProductName);

    /// <summary>" 2.85 mm" for every width but the usual 1.75 mm, to append to a label.</summary>
    public static string WidthSuffix(decimal diameterMm) => diameterMm is > 0 and not 1.75m
        ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $" {diameterMm:0.00} mm") : string.Empty;

    public static string FullName(this FilamentMaterial m) => Full(m.Brand, m.Type, m.ProductName);

    public static string? ProductVariant(this FilamentMaterial m) => Variant(m.Brand, m.Type, m.ProductName);

    private static string WithoutBrand(string? brand, string? productName)
    {
        var name = (productName ?? string.Empty).Trim();
        var b = (brand ?? string.Empty).Trim();
        if (b.Length == 0 || !name.StartsWith(b, StringComparison.OrdinalIgnoreCase))
            return name;
        var rest = name[b.Length..];
        // Only a whole word counts, and a name that is nothing but the brand stays as it is.
        if (rest.Length == 0 || char.IsLetterOrDigit(rest[0]))
            return name;
        rest = rest.Trim(Separators);
        return rest.Length == 0 ? name : rest;
    }

    /// <summary>
    /// Finds the type as its own part of the name: "RAPID PETG", "PETG-CF" and "ePLA" contain their type,
    /// "Splash" does not contain PLA and "PETG" does not contain PET.
    /// </summary>
    private static int IndexOfType(string name, string type)
    {
        for (var i = name.IndexOf(type, StringComparison.OrdinalIgnoreCase); i >= 0;
             i = i + 1 < name.Length ? name.IndexOf(type, i + 1, StringComparison.OrdinalIgnoreCase) : -1)
        {
            var end = i + type.Length;
            char? before = i > 0 ? name[i - 1] : null;
            char? after = end < name.Length ? name[end] : null;

            if (!IsLetter(before) && !IsLetterOrDigit(after))
                return i;
            // Joined words: the type stands out by its case ("ePLA", "PolyPETG", "PLAplus").
            var exactCase = string.CompareOrdinal(name, i, type, 0, type.Length) == 0;
            if (exactCase && !(before is { } p && char.IsUpper(p)) && !(after is { } n && (char.IsUpper(n) || char.IsDigit(n))))
                return i;
        }
        return -1;
    }

    private static bool IsLetter(char? c) => c is { } x && char.IsLetter(x);
    private static bool IsLetterOrDigit(char? c) => c is { } x && char.IsLetterOrDigit(x);
}
