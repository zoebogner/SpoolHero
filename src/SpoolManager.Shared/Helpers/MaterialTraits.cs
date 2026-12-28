namespace SpoolManager.Shared.Helpers;

/// <summary>Traits of a material as OFD keys such as "high_flow", stored comma separated in the traits column.</summary>
public static class MaterialTraits
{
    private const int MaxLength = 1000;

    public static List<string> Parse(string? value) =>
        [.. (value ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Distinct()];

    public static string? Serialize(IEnumerable<string>? traits)
    {
        var result = string.Empty;
        foreach (var trait in Parse(string.Join(',', traits ?? [])))
        {
            var next = result.Length == 0 ? trait : $"{result},{trait}";
            if (next.Length > MaxLength)
                break;
            result = next;
        }
        return result.Length == 0 ? null : result;
    }

    /// <summary>Readable fallback for keys without a translation: "high_flow" becomes "High flow".</summary>
    public static string Humanize(string key)
    {
        var text = key.Replace('_', ' ').Trim();
        return text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }
}
