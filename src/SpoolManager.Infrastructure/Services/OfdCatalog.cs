using System.Globalization;
using System.Text;
using System.Text.Json;
using SpoolManager.Shared.DTOs.Materials;

namespace SpoolManager.Infrastructure.Services;

/// <summary>
/// One colour variant of the Open Filament Database in one filament width, with everything SpoolHero uses from it.
/// Widths are not interchangeable, so a variant sold in 1.75 and 2.85 mm counts twice.
/// </summary>
public sealed record OfdVariant
{
    public required string Id { get; init; }
    public string? Uuid { get; init; }
    public IReadOnlyList<string> MovedFrom { get; init; } = [];
    public required string FilamentId { get; init; }
    public required string Brand { get; init; }
    public required string Type { get; init; }
    public string? ProductName { get; init; }
    public string? ColorName { get; init; }
    public string ColorHex { get; init; } = "FFFFFF";
    public int MinTemp { get; init; }
    public int MaxTemp { get; init; }
    public int? BedTemp { get; init; }
    public decimal? Density { get; init; }
    public int? DryTemp { get; init; }
    public IReadOnlyList<string> Traits { get; init; } = [];
    public decimal DiameterMm { get; init; } = OfdCatalog.DefaultDiameterMm;
    /// <summary>Spool sizes sold in this width.</summary>
    public IReadOnlyList<SpoolSizeOption> Sizes { get; init; } = [];
}

/// <summary>Turns the OFD CSV exports into <see cref="OfdVariant"/>s.</summary>
public static class OfdCatalog
{
    public const int MaxProductNameLength = 200;
    public const decimal DefaultDiameterMm = 1.75m;

    public static List<OfdVariant> Parse(string brandsCsv, string filamentsCsv, string variantsCsv, string sizesCsv)
    {
        var brands = ParseCsv(brandsCsv).ToDictionary(b => b["id"], b => b["name"]);
        var filaments = ParseCsv(filamentsCsv).ToDictionary(f => f["id"]);
        var sizes = ParseCsv(sizesCsv).ToLookup(s => s.GetValueOrDefault("variant_id") ?? string.Empty);

        var result = new List<OfdVariant>();
        foreach (var variant in ParseCsv(variantsCsv))
        {
            if (!filaments.TryGetValue(variant["filament_id"], out var filament)
                || !brands.TryGetValue(filament["brand_id"], out var brand))
                continue;

            var colorHex = (variant.GetValueOrDefault("color_hex") ?? string.Empty).TrimStart('#');
            var item = new OfdVariant
            {
                Id = variant["id"],
                Uuid = NullIfEmpty(variant.GetValueOrDefault("uuid")),
                MovedFrom = ParseIdList(variant.GetValueOrDefault("moved_from")),
                FilamentId = variant["filament_id"],
                Brand = brand,
                Type = filament.GetValueOrDefault("material") ?? "PLA",
                ProductName = Limit(NullIfEmpty(filament.GetValueOrDefault("name"))),
                ColorName = variant.GetValueOrDefault("name"),
                ColorHex = string.IsNullOrWhiteSpace(colorHex) ? "FFFFFF" : colorHex,
                MinTemp = ParseInt(filament.GetValueOrDefault("min_print_temperature")) ?? 0,
                MaxTemp = ParseInt(filament.GetValueOrDefault("max_print_temperature")) ?? 0,
                BedTemp = ParseInt(filament.GetValueOrDefault("max_bed_temperature")),
                Density = ParseDecimal(filament.GetValueOrDefault("density")),
                DryTemp = ParseInt(filament.GetValueOrDefault("max_dry_temperature")),
                Traits = MergeTraits(filament.GetValueOrDefault("traits"), variant.GetValueOrDefault("traits"))
            };

            var widths = BuildSizes(sizes[variant["id"]]);
            if (widths.Count == 0)
                result.Add(item);
            foreach (var (diameter, options) in widths.OrderBy(w => w.Key))
                result.Add(item with { DiameterMm = diameter, Sizes = options });
        }
        return result;
    }

    /// <summary>Traits of the filament apply to every colour; a colour can add traits or switch them off.</summary>
    private static List<string> MergeTraits(string? filamentJson, string? variantJson)
    {
        var traits = ParseTraits(filamentJson);
        foreach (var (key, value) in ParseTraits(variantJson))
            traits[key] = value;
        return [.. traits.Where(t => t.Value).Select(t => t.Key).Order(StringComparer.Ordinal)];
    }

    private static Dictionary<string, bool> ParseTraits(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind != JsonValueKind.Object
                ? []
                : doc.RootElement.EnumerateObject()
                    .Where(p => p.Value.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    .GroupBy(p => p.Name)
                    .ToDictionary(g => g.Key, g => g.Last().Value.GetBoolean());
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static Dictionary<decimal, List<SpoolSizeOption>> BuildSizes(IEnumerable<Dictionary<string, string>> rows) =>
        rows.Select(r => new
            {
                Weight = ParseInt(r.GetValueOrDefault("filament_weight")),
                Diameter = ParseDecimal(r.GetValueOrDefault("diameter")) ?? DefaultDiameterMm,
                Tare = IsRefill(r) ? null : ParseInt(r.GetValueOrDefault("empty_spool_weight"))
            })
            .Where(s => s.Weight is > 0)
            .GroupBy(s => s.Diameter)
            .ToDictionary(g => g.Key, g => g
                .GroupBy(s => s.Weight!.Value)
                .OrderBy(w => w.Key)
                .Select(w =>
                {
                    // The same weight can be listed on different spools. Only use an unambiguous empty weight.
                    var tares = w.Select(s => s.Tare).Where(t => t is > 0).Distinct().ToList();
                    return new SpoolSizeOption { WeightGrams = w.Key, SpoolWeightGrams = tares.Count == 1 ? tares[0] : null };
                })
                .ToList());

    private static bool IsRefill(Dictionary<string, string> row) =>
        row.GetValueOrDefault("spool_refill") == "1" || row.GetValueOrDefault("container_material") == "refill";

    private static List<string> ParseIdList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>RFC 4180 parser: quoted fields may contain commas, quotes and line breaks.</summary>
    public static List<Dictionary<string, string>> ParseCsv(string csv)
    {
        var rows = new List<Dictionary<string, string>>();
        List<string>? headers = null;
        var fields = new List<string>();
        var current = new StringBuilder();
        var inQuotes = false;

        void EndRow()
        {
            fields.Add(current.ToString().Trim());
            current.Clear();
            if (fields.Count > 1 || fields[0].Length > 0)
            {
                if (headers == null)
                    headers = [.. fields];
                else
                    rows.Add(headers.Zip(fields).ToDictionary(p => p.First, p => p.Second));
            }
            fields.Clear();
        }

        // Skip a byte order mark, which would otherwise become part of the first header.
        for (var i = csv.StartsWith('\uFEFF') ? 1 : 0; i < csv.Length; i++)
        {
            var c = csv[i];
            if (inQuotes)
            {
                if (c != '"')
                    current.Append(c);
                else if (i + 1 < csv.Length && csv[i + 1] == '"')
                {
                    current.Append('"');
                    i++;
                }
                else
                    inQuotes = false;
            }
            else if (c == '"')
                inQuotes = true;
            else if (c == ',')
            {
                fields.Add(current.ToString().Trim());
                current.Clear();
            }
            else if (c == '\n')
                EndRow();
            else if (c != '\r')
                current.Append(c);
        }
        if (current.Length > 0 || fields.Count > 0)
            EndRow();

        return rows;
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    private static string? Limit(string? value) =>
        value is { Length: > MaxProductNameLength } ? value[..MaxProductNameLength] : value;

    private static int? ParseInt(string? value) =>
        int.TryParse(value, CultureInfo.InvariantCulture, out var v) ? v : null;

    private static decimal? ParseDecimal(string? value) =>
        decimal.TryParse(value, CultureInfo.InvariantCulture, out var v) ? v : null;
}
