using System.Text.Json;
using System.Text.RegularExpressions;
using FleetManagement.Api.Geofencing;
using FleetManagement.Application.Abstractions;
using FleetManagement.Domain.Entities;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/geofences")]
public sealed class GeofencesController : ControllerBase
{
    private static readonly Regex HexColor = new("^[#][0-9A-Fa-f]{6}$", RegexOptions.Compiled);
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public GeofencesController(FleetDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public sealed record LatLngDto(double Latitude, double Longitude);

    public sealed record GeofenceDto(
        Guid Id,
        string Name,
        string? Description,
        IReadOnlyList<LatLngDto> Ring,
        string? ColorHex,
        bool IsActive,
        DateTime CreatedAtUtc,
        DateTime UpdatedAtUtc);

    public sealed record UpsertGeofenceRequest(
        string Name,
        string? Description,
        IReadOnlyList<LatLngDto> Ring,
        string? ColorHex,
        bool IsActive = true);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<GeofenceDto>>> List(CancellationToken cancellationToken)
    {
        var items = await _db.Geofences.AsNoTracking()
            .OrderBy(g => g.Name)
            .ToListAsync(cancellationToken);
        var list = new List<GeofenceDto>();
        foreach (var g in items)
        {
            if (!GeofencePolygon.TryParseRing(g.PolygonJson, out var ring, out _))
                continue;
            list.Add(Map(g, ring));
        }
        return Ok(list);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<GeofenceDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var g = await _db.Geofences.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (g == null) return NotFound();
        if (!GeofencePolygon.TryParseRing(g.PolygonJson, out var ring, out _))
            return BadRequest("Stored polygon is invalid.");
        return Ok(Map(g, ring));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost]
    public async Task<ActionResult<GeofenceDto>> Create([FromBody] UpsertGeofenceRequest request,
        CancellationToken cancellationToken)
    {
        var err = ValidateRequest(request, out var json);
        if (err != null) return BadRequest(err);

        var tenantId = _tenant.TenantId!.Value;
        var now = DateTime.UtcNow;
        var g = new Geofence
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            PolygonJson = json,
            ColorHex = request.ColorHex?.Trim(),
            IsActive = request.IsActive,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        };
        _db.Geofences.Add(g);
        await _db.SaveChangesAsync(cancellationToken);
        GeofencePolygon.TryParseRing(g.PolygonJson, out var ring, out _);
        return CreatedAtAction(nameof(Get), new { id = g.Id }, Map(g, ring!));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<GeofenceDto>> Update(Guid id, [FromBody] UpsertGeofenceRequest request,
        CancellationToken cancellationToken)
    {
        var err = ValidateRequest(request, out var json);
        if (err != null) return BadRequest(err);

        var g = await _db.Geofences.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (g == null) return NotFound();

        g.Name = request.Name.Trim();
        g.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        g.PolygonJson = json;
        g.ColorHex = request.ColorHex?.Trim();
        g.IsActive = request.IsActive;
        g.UpdatedAtUtc = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        GeofencePolygon.TryParseRing(g.PolygonJson, out var ring, out _);
        return Ok(Map(g, ring!));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var g = await _db.Geofences.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (g == null) return NotFound();
        _db.Geofences.Remove(g);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    private static GeofenceDto Map(Geofence g, List<GeofencePolygon.LatLng> ring) => new(
        g.Id,
        g.Name,
        g.Description,
        ring.Select(p => new LatLngDto(p.Latitude, p.Longitude)).ToList(),
        g.ColorHex,
        g.IsActive,
        g.CreatedAtUtc,
        g.UpdatedAtUtc);

    private static string? ValidateRequest(UpsertGeofenceRequest request, out string polygonJson)
    {
        polygonJson = "[]";
        if (string.IsNullOrWhiteSpace(request.Name))
            return "Name is required.";
        var pts = request.Ring?.ToList() ?? new List<LatLngDto>();
        if (pts.Count < 3)
            return "Ring must have at least 3 vertices.";
        var latLngs = pts.Select(p => new GeofencePolygon.LatLng(p.Latitude, p.Longitude)).ToList();
        polygonJson = GeofencePolygon.SerializeRing(latLngs);
        if (!GeofencePolygon.TryParseRing(polygonJson, out _, out var parseErr))
            return parseErr;
        if (!string.IsNullOrWhiteSpace(request.ColorHex) && !HexColor.IsMatch(request.ColorHex.Trim()))
            return "ColorHex must be like #RRGGBB.";
        return null;
    }
}
