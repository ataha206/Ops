using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/fleet-alert-events")]
public sealed class FleetAlertEventsController : ControllerBase
{
    private readonly FleetDbContext _db;

    public FleetAlertEventsController(FleetDbContext db) => _db = db;

    public sealed record FleetAlertEventDto(
        Guid Id,
        Guid RuleId,
        string RuleName,
        Guid VehicleId,
        string VehiclePlate,
        FleetAlertRuleType RuleType,
        DateTime FiredAtUtc,
        string Title,
        string? Detail,
        FleetAlertChannels ChannelsDispatched,
        string? DispatchLog);

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<FleetAlertEventDto>>> Recent(CancellationToken cancellationToken,
        [FromQuery] int take = 100)
    {
        take = Math.Clamp(take, 1, 500);
        var rows = await (
                from e in _db.FleetAlertEvents.AsNoTracking()
                join r in _db.FleetAlertRules.AsNoTracking() on e.RuleId equals r.Id
                join v in _db.Vehicles.AsNoTracking() on e.VehicleId equals v.Id
                orderby e.FiredAtUtc descending
                select new FleetAlertEventDto(
                    e.Id,
                    e.RuleId,
                    r.Name,
                    e.VehicleId,
                    v.PlateNumber,
                    e.RuleType,
                    e.FiredAtUtc,
                    e.Title,
                    e.Detail,
                    e.ChannelsDispatched,
                    e.DispatchLog))
            .Take(take)
            .ToListAsync(cancellationToken);
        return Ok(rows);
    }
}
