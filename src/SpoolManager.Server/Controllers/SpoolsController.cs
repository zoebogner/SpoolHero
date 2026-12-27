using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SpoolManager.Infrastructure.Repositories;
using SpoolManager.Infrastructure.Services;
using SpoolManager.Infrastructure.Services.Webhooks;
using SpoolManager.Server.Filters;
using SpoolManager.Shared.DTOs.Spools;
using SpoolManager.Shared.Helpers;
using SpoolManager.Shared.Models;

namespace SpoolManager.Server.Controllers;

[ApiController]
[Route("api/spools")]
[Authorize]
[ServiceFilter(typeof(ProjectAuthFilter))]
public class SpoolsController : ControllerBase
{
    private readonly ISpoolRepository _spools;
    private readonly IMaterialRepository _materials;
    private readonly IAuditService _audit;
    private readonly IWebhookDispatcher _webhooks;
    private ProjectMember ProjectMember => (ProjectMember)HttpContext.Items["ProjectMember"]!;
    private string? UserName => User.FindFirst(ClaimTypes.Name)?.Value;
    private Guid UserId => Guid.Parse(User.FindFirst(ClaimTypes.NameIdentifier)!.Value);
    private string? ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString();

    public SpoolsController(ISpoolRepository spools, IMaterialRepository materials, IAuditService audit, IWebhookDispatcher webhooks)
    {
        _spools = spools;
        _materials = materials;
        _audit = audit;
        _webhooks = webhooks;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? materialId,
        [FromQuery] Guid? printerId,
        [FromQuery] Guid? storageId,
        [FromQuery] Guid? dryerId,
        [FromQuery] bool? consumed,
        [FromQuery] string? search,
        [FromQuery] string? owner)
    {
        var spools = await _spools.GetAllAsync(ProjectMember.ProjectId, materialId, printerId, storageId, dryerId, consumed, search, owner);
        return Ok(spools.Select(MapToDto));
    }

    [HttpGet("owners")]
    public async Task<IActionResult> GetOwners() =>
        Ok(await _spools.GetOwnersAsync(ProjectMember.ProjectId));

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(Guid id)
    {
        var spool = await _spools.GetByIdAsync(id, ProjectMember.ProjectId);
        return spool == null ? NotFound() : Ok(MapToDto(spool));
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateSpoolRequest request)
    {
        var spool = new Spool
        {
            ProjectId = ProjectMember.ProjectId,
            FilamentMaterialId = request.FilamentMaterialId,
            RfidTagUid = request.RfidTagUid,
            RemainingWeightGrams = request.RemainingWeightGrams,
            RemainingPercent = request.RemainingPercent,
            PrinterId = request.PrinterId,
            StorageLocationId = request.StorageLocationId,
            DryerId = request.DryerId,
            PurchasedAt = request.PurchasedAt,
            PurchasePrice = request.PurchasePrice,
            ReorderUrl = request.ReorderUrl,
            Notes = request.Notes,
            OwnerName = NormalizeOwner(request.OwnerName),
            EmptySpoolWeightGrams = request.EmptySpoolWeightGrams is > 0 ? request.EmptySpoolWeightGrams : null,
            NominalWeightGrams = request.NominalWeightGrams is > 0 ? request.NominalWeightGrams : null
        };
        UpdatePercent(spool, await _materials.GetByIdAsync(spool.FilamentMaterialId));

        var id = await _spools.CreateAsync(spool);
        var created = await _spools.GetByIdAsync(id, ProjectMember.ProjectId);
        return CreatedAtAction(nameof(GetById), new { id }, MapToDto(created!));
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(Guid id, UpdateSpoolRequest request)
    {
        var spool = await _spools.GetByIdAsync(id, ProjectMember.ProjectId);
        if (spool == null)
            return NotFound();

        spool.FilamentMaterialId = request.FilamentMaterialId;
        spool.RemainingWeightGrams = request.RemainingWeightGrams;
        spool.RemainingPercent = request.RemainingPercent;
        spool.RfidTagUid = request.RfidTagUid;
        spool.PrinterId = request.PrinterId;
        spool.StorageLocationId = request.StorageLocationId;
        spool.DryerId = request.DryerId;
        spool.PurchasedAt = request.PurchasedAt;
        spool.PurchasePrice = request.PurchasePrice;
        spool.ReorderUrl = request.ReorderUrl;
        spool.Notes = request.Notes;
        spool.OwnerName = NormalizeOwner(request.OwnerName);
        spool.EmptySpoolWeightGrams = request.EmptySpoolWeightGrams is > 0 ? request.EmptySpoolWeightGrams : null;
        spool.NominalWeightGrams = request.NominalWeightGrams is > 0 ? request.NominalWeightGrams : null;
        UpdatePercent(spool, await _materials.GetByIdAsync(spool.FilamentMaterialId));
        spool.UpdatedAt = DateTime.UtcNow;

        await _spools.UpdateAsync(spool);
        return Ok(MapToDto((await _spools.GetByIdAsync(id, ProjectMember.ProjectId))!));
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var spool = await _spools.GetByIdAsync(id, ProjectMember.ProjectId);
        if (spool == null)
            return NotFound();

        var name = spool.FilamentMaterial != null ? spool.FilamentMaterial.FullName() : $"Spool #{id}";
        await _audit.LogAsync("spool.delete",
            userId: UserId, username: UserName,
            entityType: "spool", entityId: id.ToString(), entityName: name,
            projectId: ProjectMember.ProjectId,
            ipAddress: ClientIp);

        await _spools.DeleteAsync(id);
        return NoContent();
    }

    [HttpPut("{id}/open")]
    public async Task<IActionResult> MarkOpened(Guid id)
    {
        var spool = await _spools.GetByIdAsync(id, ProjectMember.ProjectId);
        if (spool == null)
            return NotFound();
        spool.OpenedAt = DateTime.UtcNow;
        spool.UpdatedAt = DateTime.UtcNow;
        await _spools.UpdateAsync(spool);
        return Ok(MapToDto((await _spools.GetByIdAsync(id, ProjectMember.ProjectId))!));
    }

    [HttpPut("{id}/dry")]
    public async Task<IActionResult> MarkDried(Guid id)
    {
        var spool = await _spools.GetByIdAsync(id, ProjectMember.ProjectId);
        if (spool == null)
            return NotFound();
        spool.DriedAt = DateTime.UtcNow;
        spool.UpdatedAt = DateTime.UtcNow;
        await _spools.UpdateAsync(spool);
        return Ok(MapToDto((await _spools.GetByIdAsync(id, ProjectMember.ProjectId))!));
    }

    [HttpPut("{id}/repackage")]
    public async Task<IActionResult> MarkRepackaged(Guid id)
    {
        var spool = await _spools.GetByIdAsync(id, ProjectMember.ProjectId);
        if (spool == null)
            return NotFound();
        spool.RepackagedAt = DateTime.UtcNow;
        spool.UpdatedAt = DateTime.UtcNow;
        await _spools.UpdateAsync(spool);
        return Ok(MapToDto((await _spools.GetByIdAsync(id, ProjectMember.ProjectId))!));
    }

    [HttpPut("{id}/reopen")]
    public async Task<IActionResult> MarkReopened(Guid id)
    {
        var spool = await _spools.GetByIdAsync(id, ProjectMember.ProjectId);
        if (spool == null)
            return NotFound();
        spool.ReopenedAt = DateTime.UtcNow;
        spool.UpdatedAt = DateTime.UtcNow;
        await _spools.UpdateAsync(spool);
        return Ok(MapToDto((await _spools.GetByIdAsync(id, ProjectMember.ProjectId))!));
    }

    [HttpPut("{id}/consume")]
    public async Task<IActionResult> MarkConsumed(Guid id)
    {
        var spool = await _spools.GetByIdAsync(id, ProjectMember.ProjectId);
        if (spool == null)
            return NotFound();
        var wasConsumed = spool.ConsumedAt != null;
        spool.ConsumedAt = DateTime.UtcNow;
        spool.RemainingWeightGrams = 0;
        spool.RemainingPercent = 0;
        spool.UpdatedAt = DateTime.UtcNow;
        await _spools.UpdateAsync(spool);

        var name = spool.FilamentMaterial != null ? spool.FilamentMaterial.FullName() : $"Spool #{id}";
        await _audit.LogAsync("spool.consume",
            userId: UserId, username: UserName,
            entityType: "spool", entityId: id.ToString(), entityName: name,
            projectId: ProjectMember.ProjectId,
            ipAddress: ClientIp);

        if (!wasConsumed)
            _webhooks.Enqueue(WebhookEventData.ForSpool(WebhookEvents.SpoolConsumed, spool));

        return Ok(MapToDto((await _spools.GetByIdAsync(id, ProjectMember.ProjectId))!));
    }

    [HttpPatch("{id}/remaining")]
    public async Task<IActionResult> UpdateRemaining(Guid id, UpdateRemainingRequest request)
    {
        var spool = await _spools.GetByIdAsync(id, ProjectMember.ProjectId);
        if (spool == null)
            return NotFound();
        spool.RemainingWeightGrams = request.RemainingWeightGrams;
        spool.RemainingPercent = request.RemainingPercent;
        UpdatePercent(spool, spool.FilamentMaterial);
        spool.UpdatedAt = DateTime.UtcNow;
        await _spools.UpdateAsync(spool);
        return Ok(MapToDto((await _spools.GetByIdAsync(id, ProjectMember.ProjectId))!));
    }

    [HttpPut("{id}/weigh")]
    public async Task<IActionResult> Weigh(Guid id, WeighSpoolRequest request)
    {
        if (request.GrossWeightGrams < 0)
            return BadRequest(new { message = "Weight must not be negative." });

        var spool = await _spools.GetByIdAsync(id, ProjectMember.ProjectId);
        if (spool == null)
            return NotFound();

        if (request.EmptySpoolWeightGrams is > 0)
            spool.EmptySpoolWeightGrams = request.EmptySpoolWeightGrams;

        var tare = SpoolWeightCalculator.EffectiveTare(spool.EmptySpoolWeightGrams, MaterialTare(spool));
        if (tare == null)
            return BadRequest(new { message = "empty_spool_weight_unknown" });

        spool.RemainingWeightGrams = SpoolWeightCalculator.RemainingFromGross(request.GrossWeightGrams, tare);
        var percent = SpoolWeightCalculator.Percent(spool.RemainingWeightGrams,
            SpoolWeightCalculator.EffectiveNominal(spool.NominalWeightGrams, spool.FilamentMaterial?.WeightGrams));
        if (percent.HasValue)
            spool.RemainingPercent = percent.Value;
        spool.UpdatedAt = DateTime.UtcNow;
        await _spools.UpdateAsync(spool);
        return Ok(MapToDto((await _spools.GetByIdAsync(id, ProjectMember.ProjectId))!));
    }

    /// <summary>The grams decide. A percentage sent along only counts if the full weight or the grams are unknown.</summary>
    private static void UpdatePercent(Spool spool, FilamentMaterial? material)
    {
        if (spool.RemainingWeightGrams > 0 && SpoolWeightCalculator.Percent(spool.RemainingWeightGrams,
                SpoolWeightCalculator.EffectiveNominal(spool.NominalWeightGrams, material?.WeightGrams)) is { } percent)
            spool.RemainingPercent = percent;
    }

    private static int? MaterialTare(Spool spool) => spool.FilamentMaterial is { } m
        ? SpoolWeightCalculator.MaterialTare(spool.NominalWeightGrams, m.WeightGrams, m.SpoolWeightGrams, SpoolSizes.Parse(m.SizeOptions))
        : null;

    private static string? NormalizeOwner(string? owner)
    {
        var trimmed = owner?.Trim();
        if (string.IsNullOrEmpty(trimmed))
            return null;
        return trimmed.Length > 100 ? trimmed[..100] : trimmed;
    }

    private static SpoolDto MapToDto(Spool s) => new()
    {
        Id = s.Id,
        SpoolmanId = s.SpoolmanId,
        ProjectId = s.ProjectId,
        FilamentMaterialId = s.FilamentMaterialId,
        MaterialType = s.FilamentMaterial?.Type ?? string.Empty,
        MaterialProductName = s.FilamentMaterial?.ProductName,
        MaterialDiameterMm = s.FilamentMaterial?.DiameterMm ?? 1.75m,
        MaterialBrand = s.FilamentMaterial?.Brand ?? string.Empty,
        MaterialColorHex = s.FilamentMaterial?.ColorHex ?? "FFFFFF",
        MaterialColorName = s.FilamentMaterial?.ColorName,
        RfidTagUid = s.RfidTagUid,
        OpenedAt = s.OpenedAt,
        RepackagedAt = s.RepackagedAt,
        ReopenedAt = s.ReopenedAt,
        DriedAt = s.DriedAt,
        ConsumedAt = s.ConsumedAt,
        RemainingWeightGrams = s.RemainingWeightGrams,
        RemainingPercent = s.RemainingPercent,
        PrinterId = s.PrinterId,
        PrinterName = s.Printer?.Name,
        StorageLocationId = s.StorageLocationId,
        StorageLocationName = s.StorageLocation?.Name,
        DryerId = s.DryerId,
        DryerName = s.Dryer?.Name,
        MaterialDryTimeHours = s.FilamentMaterial?.DryTimeHours,
        MaterialWeightGrams = s.FilamentMaterial?.WeightGrams,
        MaterialSpoolWeightGrams = MaterialTare(s),
        PurchasedAt = s.PurchasedAt,
        PurchasePrice = s.PurchasePrice,
        ReorderUrl = s.ReorderUrl,
        Notes = s.Notes,
        OwnerName = s.OwnerName,
        EmptySpoolWeightGrams = s.EmptySpoolWeightGrams,
        NominalWeightGrams = s.NominalWeightGrams,
        CreatedAt = s.CreatedAt,
        UpdatedAt = s.UpdatedAt
    };
}
