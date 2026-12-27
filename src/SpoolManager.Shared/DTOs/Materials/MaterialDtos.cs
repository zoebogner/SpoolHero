using System.Text.Json.Serialization;
using SpoolManager.Shared.Helpers;

namespace SpoolManager.Shared.DTOs.Materials;

public class SpoolSizeOption
{
    public int WeightGrams { get; set; }
    public int? SpoolWeightGrams { get; set; }
}

public class FilamentMaterialDto
{
    public Guid Id { get; set; }
    public string Type { get; set; } = string.Empty;
    /// <summary>Product line within the type, e.g. "RAPID PETG" or "PETG-CF".</summary>
    public string? ProductName { get; set; }
    public string ColorHex { get; set; } = "FFFFFF";
    public string Brand { get; set; } = string.Empty;
    public int MinTempCelsius { get; set; }
    public int MaxTempCelsius { get; set; }
    public string? ColorName { get; set; }
    public decimal DiameterMm { get; set; } = 1.75m;
    public int? WeightGrams { get; set; }
    public int? SpoolWeightGrams { get; set; }
    public int? BedTempCelsius { get; set; }
    public decimal? DensityGCm3 { get; set; }
    public int? DryTempCelsius { get; set; }
    public int? DryTimeHours { get; set; }
    public string? Notes { get; set; }
    public string? ReorderUrl { get; set; }
    public decimal? PricePerKg { get; set; }
    public bool IsPublic { get; set; }
    public int ReorderClickCount { get; set; }
    public string? OfdFilamentId { get; set; }
    public string? OfdVariantId { get; set; }
    /// <summary>Trait keys from OFD, e.g. "high_flow".</summary>
    public List<string> Traits { get; set; } = [];
    /// <summary>Spool sizes this material is sold in (from OFD).</summary>
    public List<SpoolSizeOption> SizeOptions { get; set; } = [];
    /// <summary>True for materials of the global database (no project), read-only for projects.</summary>
    public bool IsGlobal { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Type and product for display, without the brand.</summary>
    [JsonIgnore] public string ProductLabel => MaterialNames.Label(Brand, Type, ProductName);
    [JsonIgnore] public string FullName => MaterialNames.Full(Brand, Type, ProductName);
}

public class MaterialSummaryDto
{
    public Guid Id { get; set; }
    public string Type { get; set; } = string.Empty;
    /// <summary>Product line within the type, e.g. "RAPID PETG" or "PETG-CF".</summary>
    public string? ProductName { get; set; }
    public string Brand { get; set; } = string.Empty;
    public string ColorHex { get; set; } = "FFFFFF";
    public string? ColorName { get; set; }
    public int MinTempCelsius { get; set; }
    public int MaxTempCelsius { get; set; }
    public decimal DiameterMm { get; set; }
    public string? ReorderUrl { get; set; }
    public string? OfdVariantId { get; set; }
    public bool HasActiveSpool { get; set; }
    /// <summary>True for materials of the global database (OFD / admin), which projects cannot edit or delete.</summary>
    public bool IsGlobal { get; set; }
    public int? BedTempCelsius { get; set; }
    public int? WeightGrams { get; set; }
    public decimal? PricePerKg { get; set; }

    /// <summary>Type and product for display, without the brand.</summary>
    [JsonIgnore] public string ProductLabel => MaterialNames.Label(Brand, Type, ProductName);
    [JsonIgnore] public string FullName => MaterialNames.Full(Brand, Type, ProductName);
}

public class PaginatedResult<T>
{
    public List<T> Items { get; set; } = [];
    public int TotalCount { get; set; }
    public List<string> Types { get; set; } = [];
    public List<string> Brands { get; set; } = [];
    public List<string> Colors { get; set; } = [];
}

public class CreateMaterialRequest
{
    public string Type { get; set; } = string.Empty;
    /// <summary>Product line within the type, e.g. "RAPID PETG" or "PETG-CF".</summary>
    public string? ProductName { get; set; }
    public string ColorHex { get; set; } = "FFFFFF";
    public string Brand { get; set; } = string.Empty;
    public int MinTempCelsius { get; set; }
    public int MaxTempCelsius { get; set; }
    public string? ColorName { get; set; }
    public decimal DiameterMm { get; set; } = 1.75m;
    public int? WeightGrams { get; set; }
    public int? SpoolWeightGrams { get; set; }
    public int? BedTempCelsius { get; set; }
    public decimal? DensityGCm3 { get; set; }
    public int? DryTempCelsius { get; set; }
    public int? DryTimeHours { get; set; }
    public string? Notes { get; set; }
    public string? ReorderUrl { get; set; }
    public decimal? PricePerKg { get; set; }
    public bool IsPublic { get; set; }
    /// <summary>Only used on creation, so that a cloned material keeps its traits.</summary>
    public List<string> Traits { get; set; } = [];
    /// <summary>Only used on creation, so that a cloned material keeps its spool sizes.</summary>
    public List<SpoolSizeOption> SizeOptions { get; set; } = [];
}

public class UpdateMaterialRequest : CreateMaterialRequest { }

public class MaterialExportPayload
{
    public int Version { get; set; } = 1;
    public DateTime ExportedAt { get; set; }
    public List<FilamentMaterialDto> Materials { get; set; } = [];
}
