using System.Text.Json;
using SpoolManager.Shared.DTOs.Materials;

namespace SpoolManager.Shared.Helpers;

/// <summary>Reads and writes the spool sizes stored with a material (JSON column size_options).</summary>
public static class SpoolSizes
{
    public static List<SpoolSizeOption> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return [];
        try
        {
            return JsonSerializer.Deserialize<List<SpoolSizeOption>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static string? Serialize(IReadOnlyCollection<SpoolSizeOption>? sizes) =>
        sizes is { Count: > 0 } ? JsonSerializer.Serialize(sizes) : null;
}
