using LinqToDB;
using LinqToDB.Data;
using SpoolManager.Infrastructure.Data;
using SpoolManager.Infrastructure.Repositories;

namespace SpoolManager.Infrastructure.Services;

public interface IOfdSyncService
{
    /// <summary>Returns null if another sync is still running.</summary>
    Task<OfdSyncResult?> SyncAsync();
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
    // MySQL named locks apply to the whole server, so the name contains the database.
    private const string LockName = "CONCAT('ofd_sync_', MD5(DATABASE()))";

    public OfdSyncService(HttpClient http, SpoolManagerDb db, ISpoolRepository spools)
    {
        _http = http;
        _db = db;
        _spools = spools;
    }

    public async Task<OfdSyncResult?> SyncAsync()
    {
        // Two syncs at once would both create the materials that the other one has not saved yet.
        if (await _db.ExecuteAsync<long?>($"SELECT GET_LOCK({LockName}, 0)") != 1)
            return null;
        try
        {
            return await RunAsync();
        }
        finally
        {
            await _db.ExecuteAsync<long?>($"SELECT RELEASE_LOCK({LockName})");
        }
    }

    private async Task<OfdSyncResult> RunAsync()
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
        var firstWeights = new Dictionary<Guid, int>();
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
                // A sync only fills in weights that are missing.
                if (material.WeightGrams is { } weight && weight != weightBefore)
                    firstWeights[material.Id] = weight;
                result.Updated++;
            }
            else
            {
                result.Skipped++;
            }
        }

        await _spools.ApplyFirstMaterialWeightsAsync(firstWeights);
        await transaction.CommitAsync();
        return result;
    }
}
