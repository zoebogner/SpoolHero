namespace SpoolManager.Shared.Models;

public class FilamentMaterial
{
    public Guid Id { get; set; }
    public Guid? ProjectId { get; set; }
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
    /// <summary>OFD's permanent id. Unlike OfdVariantId it survives renames in OFD.</summary>
    public string? OfdVariantUuid { get; set; }
    /// <summary>OFD trait keys such as "high_flow", comma separated (see MaterialTraits).</summary>
    public string? Traits { get; set; }
    /// <summary>Spool sizes this material is sold in, as JSON (see SpoolSizes).</summary>
    public string? SizeOptions { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
