using System.Text.Json;
using FleetManagement.Application.Abstractions;
using FleetManagement.Domain.Entities;
using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/fleet-alert-rules")]
public sealed class FleetAlertRulesController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public FleetAlertRulesController(FleetDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public sealed record FleetAlertRuleDto(
        Guid Id,
        string Name,
        bool IsEnabled,
        FleetAlertRuleType RuleType,
        string ParametersJson,
        FleetAlertChannels Channels,
        int CooldownMinutes,
        string? RecipientEmails,
        string? RecipientPhones,
        string? VehicleIdsJson,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc);

    public sealed record UpsertFleetAlertRuleRequest(
        string Name,
        bool IsEnabled,
        FleetAlertRuleType RuleType,
        string ParametersJson,
        FleetAlertChannels Channels,
        int CooldownMinutes,
        string? RecipientEmails,
        string? RecipientPhones,
        string? VehicleIdsJson);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FleetAlertRuleDto>>> List(CancellationToken cancellationToken)
    {
        var items = await _db.FleetAlertRules.AsNoTracking()
            .OrderBy(r => r.Name)
            .Select(r => new FleetAlertRuleDto(
                r.Id,
                r.Name,
                r.IsEnabled,
                r.RuleType,
                r.ParametersJson,
                r.Channels,
                r.CooldownMinutes,
                r.RecipientEmails,
                r.RecipientPhones,
                r.VehicleIdsJson,
                r.CreatedAtUtc,
                r.UpdatedAtUtc))
            .ToListAsync(cancellationToken);
        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<FleetAlertRuleDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var r = await _db.FleetAlertRules.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (r == null) return NotFound();
        return Ok(new FleetAlertRuleDto(
            r.Id,
            r.Name,
            r.IsEnabled,
            r.RuleType,
            r.ParametersJson,
            r.Channels,
            r.CooldownMinutes,
            r.RecipientEmails,
            r.RecipientPhones,
            r.VehicleIdsJson,
            r.CreatedAtUtc,
            r.UpdatedAtUtc));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost]
    public async Task<ActionResult<FleetAlertRuleDto>> Create([FromBody] UpsertFleetAlertRuleRequest request,
        CancellationToken cancellationToken)
    {
        var err = Validate(request);
        if (err != null) return BadRequest(err);

        var tenantId = _tenant.TenantId!.Value;
        var now = DateTime.UtcNow;
        var r = new FleetAlertRule
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = request.Name.Trim(),
            IsEnabled = request.IsEnabled,
            RuleType = request.RuleType,
            ParametersJson = NormalizeJson(request.ParametersJson),
            Channels = request.Channels,
            CooldownMinutes = Math.Max(1, request.CooldownMinutes),
            RecipientEmails = string.IsNullOrWhiteSpace(request.RecipientEmails) ? null : request.RecipientEmails.Trim(),
            RecipientPhones = string.IsNullOrWhiteSpace(request.RecipientPhones) ? null : request.RecipientPhones.Trim(),
            VehicleIdsJson = NormalizeOptionalJsonArray(request.VehicleIdsJson),
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        _db.FleetAlertRules.Add(r);
        await _db.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = r.Id }, Map(r));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<FleetAlertRuleDto>> Update(Guid id, [FromBody] UpsertFleetAlertRuleRequest request,
        CancellationToken cancellationToken)
    {
        var err = Validate(request);
        if (err != null) return BadRequest(err);

        var r = await _db.FleetAlertRules.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (r == null) return NotFound();

        r.Name = request.Name.Trim();
        r.IsEnabled = request.IsEnabled;
        r.RuleType = request.RuleType;
        r.ParametersJson = NormalizeJson(request.ParametersJson);
        r.Channels = request.Channels;
        r.CooldownMinutes = Math.Max(1, request.CooldownMinutes);
        r.RecipientEmails = string.IsNullOrWhiteSpace(request.RecipientEmails) ? null : request.RecipientEmails.Trim();
        r.RecipientPhones = string.IsNullOrWhiteSpace(request.RecipientPhones) ? null : request.RecipientPhones.Trim();
        r.VehicleIdsJson = NormalizeOptionalJsonArray(request.VehicleIdsJson);
        r.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        return Ok(Map(r));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var r = await _db.FleetAlertRules.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (r == null) return NotFound();
        _db.FleetAlertRules.Remove(r);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private static FleetAlertRuleDto Map(FleetAlertRule r) => new(
        r.Id,
        r.Name,
        r.IsEnabled,
        r.RuleType,
        r.ParametersJson,
        r.Channels,
        r.CooldownMinutes,
        r.RecipientEmails,
        r.RecipientPhones,
        r.VehicleIdsJson,
        r.CreatedAtUtc,
        r.UpdatedAtUtc);

    private static string? Validate(UpsertFleetAlertRuleRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            return "Name is required.";
        if (request.Channels == FleetAlertChannels.None)
            return "Select at least one notification channel.";
        try
        {
            JsonDocument.Parse(request.ParametersJson);
        }
        catch (JsonException)
        {
            return "ParametersJson must be valid JSON.";
        }

        if (!string.IsNullOrWhiteSpace(request.VehicleIdsJson))
        {
            try
            {
                var ids = JsonSerializer.Deserialize<List<Guid>>(request.VehicleIdsJson);
                if (ids == null || ids.Count == 0)
                    return "VehicleIdsJson must be a non-empty JSON array of GUIDs when provided.";
            }
            catch (JsonException)
            {
                return "VehicleIdsJson must be a JSON array of GUID strings.";
            }
        }

        return null;
    }

    private static string NormalizeJson(string json) => string.IsNullOrWhiteSpace(json) ? "{}" : json.Trim();

    private static string? NormalizeOptionalJsonArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        return json.Trim();
    }
}
