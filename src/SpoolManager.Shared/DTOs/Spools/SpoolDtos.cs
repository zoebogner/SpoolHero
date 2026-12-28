using System.Text.Json.Serialization;
using SpoolManager.Shared.Helpers;

namespace SpoolManager.Shared.DTOs.Spools;

public class SpoolDto
{
    public Guid Id { get; set; }
    public int SpoolmanId { get; set; }
    public Guid ProjectId { get; set; }
    public Guid FilamentMaterialId { get; set; }
    public string MaterialType { get; set; } = string.Empty;
    public string? MaterialProductName { get; set; }
    public decimal MaterialDiameterMm { get; set; } = 1.75m;
    public string MaterialBrand { get; set; } = string.Empty;
    public string MaterialColorHex { get; set; } = "FFFFFF";
    public string? MaterialColorName { get; set; }
    public string? RfidTagUid { get; set; }
    public DateTime? OpenedAt { get; set; }
    public DateTime? RepackagedAt { get; set; }
    public DateTime? ReopenedAt { get; set; }
    public DateTime? DriedAt { get; set; }
    public DateTime? ConsumedAt { get; set; }
    public decimal RemainingWeightGrams { get; set; }
    public decimal RemainingPercent { get; set; }
    public Guid? PrinterId { get; set; }
    public string? PrinterName { get; set; }
    public Guid? StorageLocationId { get; set; }
    public string? StorageLocationName { get; set; }
    public Guid? DryerId { get; set; }
    public string? DryerName { get; set; }
    public int? MaterialDryTimeHours { get; set; }
    public int? MaterialWeightGrams { get; set; }
    /// <summary>Empty weight of a spool of this size according to the material.</summary>
    public int? MaterialSpoolWeightGrams { get; set; }
    public DateTime? PurchasedAt { get; set; }
    public decimal? PurchasePrice { get; set; }
    public string? ReorderUrl { get; set; }
    public string? Notes { get; set; }
    public string? OwnerName { get; set; }
    public decimal? EmptySpoolWeightGrams { get; set; }
    /// <summary>Filament on this spool when full. Null uses the weight of the material.</summary>
    public int? NominalWeightGrams { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    /// <summary>Type, product and unusual width for display, without the brand.</summary>
    [JsonIgnore] public string MaterialLabel =>
        MaterialNames.Label(MaterialBrand, MaterialType, MaterialProductName) + MaterialNames.WidthSuffix(MaterialDiameterMm);
    /// <summary>Filament on this spool when full: the spool's own value, otherwise the material's.</summary>
    [JsonIgnore] public int? FullWeightGrams => SpoolWeightCalculator.EffectiveNominal(NominalWeightGrams, MaterialWeightGrams);
}

public class CreateSpoolRequest
{
    public Guid FilamentMaterialId { get; set; }
    public string? RfidTagUid { get; set; }
    public decimal RemainingWeightGrams { get; set; }
    public decimal RemainingPercent { get; set; } = 100;
    public Guid? PrinterId { get; set; }
    public Guid? StorageLocationId { get; set; }
    public Guid? DryerId { get; set; }
    public DateTime? PurchasedAt { get; set; }
    public decimal? PurchasePrice { get; set; }
    public string? ReorderUrl { get; set; }
    public string? Notes { get; set; }
    public string? OwnerName { get; set; }
    public decimal? EmptySpoolWeightGrams { get; set; }
    /// <summary>Filament on this spool when full. Null uses the weight of the material.</summary>
    public int? NominalWeightGrams { get; set; }
}

public class UpdateSpoolRequest
{
    public Guid FilamentMaterialId { get; set; }
    public decimal RemainingWeightGrams { get; set; }
    public decimal RemainingPercent { get; set; }
    public string? RfidTagUid { get; set; }
    public Guid? PrinterId { get; set; }
    public Guid? StorageLocationId { get; set; }
    public Guid? DryerId { get; set; }
    public DateTime? PurchasedAt { get; set; }
    public decimal? PurchasePrice { get; set; }
    public string? ReorderUrl { get; set; }
    public string? Notes { get; set; }
    public string? OwnerName { get; set; }
    public decimal? EmptySpoolWeightGrams { get; set; }
    /// <summary>Filament on this spool when full. Null uses the weight of the material.</summary>
    public int? NominalWeightGrams { get; set; }
}

public class UpdateRemainingRequest
{
    public decimal RemainingWeightGrams { get; set; }
    public decimal RemainingPercent { get; set; }
}

public class WeighSpoolRequest
{
    public decimal GrossWeightGrams { get; set; }
    public decimal? EmptySpoolWeightGrams { get; set; }
}
