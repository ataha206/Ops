using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/analytics")]
public sealed class TenantAnalyticsController : ControllerBase
{
    private readonly FleetDbContext _db;

    public TenantAnalyticsController(FleetDbContext db)
    {
        _db = db;
    }

    public sealed record FleetAnalyticsOverviewDto(
        int VehiclesActiveLive,
        int VehiclesIdleLive,
        int VehiclesOfflineLive,
        decimal? AverageDriverSafetyScore,
        decimal? AverageDriverStarRating,
        int TotalDriverViolations,
        int VehiclesOdometerPastMaintenanceThreshold,
        decimal FuelCostLast30Days,
        decimal FuelLitersLast30Days);

    [HttpGet("overview")]
    public async Task<ActionResult<FleetAnalyticsOverviewDto>> Overview(CancellationToken cancellationToken)
    {
        var from = DateTime.UtcNow.AddDays(-30);

        var active = await _db.Vehicles.AsNoTracking().CountAsync(v => v.LiveState == VehicleLiveState.Active, cancellationToken);
        var idle = await _db.Vehicles.AsNoTracking().CountAsync(v => v.LiveState == VehicleLiveState.Idle, cancellationToken);
        var offline = await _db.Vehicles.AsNoTracking().CountAsync(v => v.LiveState == VehicleLiveState.Offline, cancellationToken);

        var scored = await _db.Drivers.AsNoTracking()
            .Where(d => d.SafetyScore != null)
            .Select(d => d.SafetyScore!.Value)
            .ToListAsync(cancellationToken);
        var avgSafety = scored.Count == 0 ? (decimal?)null : scored.Average(x => x);

        var rated = await _db.Drivers.AsNoTracking()
            .Where(d => d.StarRating != null)
            .Select(d => d.StarRating!.Value)
            .ToListAsync(cancellationToken);
        var avgStars = rated.Count == 0 ? (decimal?)null : rated.Average(x => x);

        var violations = await _db.Drivers.AsNoTracking().SumAsync(d => d.ViolationCount, cancellationToken);

        var maintDue = await _db.Vehicles.AsNoTracking()
            .CountAsync(v =>
                v.NextMaintenanceDueOdometerKm != null
                && v.OdometerKm >= v.NextMaintenanceDueOdometerKm, cancellationToken);

        var fuelCost = await _db.FuelLogs.AsNoTracking()
            .Where(f => f.FilledAtUtc >= from)
            .SumAsync(f => f.Cost, cancellationToken);
        var fuelLiters = await _db.FuelLogs.AsNoTracking()
            .Where(f => f.FilledAtUtc >= from)
            .SumAsync(f => f.Liters, cancellationToken);

        return Ok(new FleetAnalyticsOverviewDto(
            active,
            idle,
            offline,
            avgSafety,
            avgStars,
            violations,
            maintDue,
            fuelCost,
            fuelLiters));
    }
}
