using LinqToDB;
using SpoolManager.Infrastructure.Data;
using SpoolManager.Infrastructure.Repositories;

namespace SpoolManager.Infrastructure.Services;

public interface IOfdSyncService
{
    Task<OfdSyncResult> SyncAsync();
}

public class OfdSyncResult
{
    public int Created { get; set; }
    public int Updated { get; set; }
    public int Skipped { get; set; }
}

public class OfdSyncService : IOfdSyncService
{
    private readonly HttpClient _http;
    private readonly SpoolManagerDb _db;
    private readonly ISpoolRepository _spools;
    private const string BaseUrl = "https://api.openfilamentdatabase.org/csv/";

    public OfdSyncService(HttpClient http, SpoolManagerDb db, ISpoolRepository spools)
    {
        _http = http;
        _db = db;
        _spools = spools;
    }

    public async Task<OfdSyncResult> SyncAsync()
    {
        var variants = OfdCatalog.Parse(
            await _http.GetStringAsync($"{BaseUrl}brands.csv"),
            await _http.GetStringAsync($"{BaseUrl}filaments.csv"),
            await _http.GetStringAsync($"{BaseUrl}variants.csv"),
            await _http.GetStringAsync($"{BaseUrl}sizes.csv"));

        var existing = await _db.FilamentMaterials
            .Where(m => m.ProjectId == null && m.OfdVariantId != null)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .ToListAsync();

        var result = new OfdSyncResult();
        await using var transaction = await _db.BeginTransactionAsync();

        foreach (var (variant, material) in OfdMaterialMerger.Match(variants, existing))
        {
            var weightBefore = material?.WeightGrams;
            if (material == null)
            {
                await _db.InsertAsync(OfdMaterialMerger.Create(variant));
                result.Created++;
            }
            else if (OfdMaterialMerger.Fill(material, variant))
            {
                // Only the columns a sync may change, so that clicks and edits made meanwhile are kept.
                await _db.FilamentMaterials.Where(m => m.Id == material.Id)
                    .Set(m => m.ProductName, material.ProductName)
                    .Set(m => m.Traits, material.Traits)
                    .Set(m => m.WeightGrams, material.WeightGrams)
                    .Set(m => m.SpoolWeightGrams, material.SpoolWeightGrams)
                    .Set(m => m.SizeOptions, material.SizeOptions)
                    .Set(m => m.DiameterMm, material.DiameterMm)
                    .Set(m => m.OfdFilamentId, material.OfdFilamentId)
                    .Set(m => m.OfdVariantId, material.OfdVariantId)
                    .Set(m => m.OfdVariantUuid, material.OfdVariantUuid)
                    .Set(m => m.UpdatedAt, DateTime.UtcNow)
                    .UpdateAsync();
                if (material.WeightGrams != weightBefore)
                    await _spools.RecalculatePercentAsync(material.Id, material.WeightGrams);
                result.Updated++;
            }
            else
            {
                result.Skipped++;
            }
        }

        await transaction.CommitAsync();
        return result;
    }
}
