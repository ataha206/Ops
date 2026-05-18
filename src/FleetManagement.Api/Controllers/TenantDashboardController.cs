using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/dashboard")]
public sealed class TenantDashboardController : ControllerBase
{
    private readonly FleetDbContext _db;

    public TenantDashboardController(FleetDbContext db)
    {
        _db = db;
    }

    public sealed record TenantDashboardDto(
        int Vehicles,
        int Drivers,
        int OpenJobs,
        int ScheduledMaintenance,
        int IncidentsLast30Days,
        decimal FuelCostLast30Days);

    [HttpGet("summary")]
    public async Task<ActionResult<TenantDashboardDto>> Summary(CancellationToken cancellationToken)
    {
        var from = DateTime.UtcNow.AddDays(-30);

        var vehicles = await _db.Vehicles.AsNoTracking().CountAsync(cancellationToken);
        var drivers = await _db.Drivers.AsNoTracking().CountAsync(cancellationToken);
        var openJobs = await _db.FleetJobs.AsNoTracking()
            .CountAsync(j => j.Status == FleetJobStatus.Pending || j.Status == FleetJobStatus.InProgress, cancellationToken);
        var maint = await _db.MaintenanceJobs.AsNoTracking()
            .CountAsync(m => m.Status == MaintenanceJobStatus.Scheduled || m.Status == MaintenanceJobStatus.InProgress, cancellationToken);
        var incidents = await _db.Incidents.AsNoTracking()
            .CountAsync(i => i.OccurredAtUtc >= from, cancellationToken);
        var fuel = await _db.FuelLogs.AsNoTracking()
            .Where(f => f.FilledAtUtc >= from)
            .SumAsync(f => f.Cost, cancellationToken);

        return Ok(new TenantDashboardDto(vehicles, drivers, openJobs, maint, incidents, fuel));
    }
}
