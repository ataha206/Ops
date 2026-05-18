using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/fleet-map")]
public sealed class FleetMapController : ControllerBase
{
    private readonly FleetDbContext _db;

    public FleetMapController(FleetDbContext db)
    {
        _db = db;
    }

    public sealed record LiveVehiclePinDto(
        Guid VehicleId,
        string PlateNumber,
        double? Latitude,
        double? Longitude,
        DateTime? LastGpsAtUtc,
        VehicleLiveState LiveState,
        int? LastSpeedKph,
        double? LastHeadingDegrees,
        Guid? AssignedDriverId,
        string? DriverDisplayName);

    public sealed record LivePersonPinDto(
        Guid PersonId,
        string FirstName,
        string LastName,
        double? Latitude,
        double? Longitude,
        DateTime? LastGpsAtUtc,
        VehicleLiveState LiveState,
        int? LastSpeedKph,
        double? LastHeadingDegrees);

    public sealed record LiveFleetMapDto(
        IReadOnlyList<LiveVehiclePinDto> Vehicles,
        IReadOnlyList<LivePersonPinDto> Persons);

    [HttpGet("live")]
    public async Task<ActionResult<LiveFleetMapDto>> Live(CancellationToken cancellationToken)
    {
        var vehicles = await (
                from v in _db.Vehicles.AsNoTracking()
                join d in _db.Drivers.AsNoTracking() on v.AssignedDriverId equals d.Id into dj
                from d in dj.DefaultIfEmpty()
                orderby v.PlateNumber
                select new LiveVehiclePinDto(
                    v.Id,
                    v.PlateNumber,
                    v.LastLatitude,
                    v.LastLongitude,
                    v.LastGpsAtUtc,
                    v.LiveState,
                    v.LastSpeedKph,
                    v.LastHeadingDegrees,
                    v.AssignedDriverId,
                    d == null ? null : d.FirstName + " " + d.LastName))
            .ToListAsync(cancellationToken);

        // If a person is the same human as an assigned fleet driver, show them only on the vehicle row (no duplicate person row/map pin).
        var assignedDriverIds = vehicles
            .Select(v => v.AssignedDriverId)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .ToHashSet();

        var personIdsCoveredByVehicle = assignedDriverIds.Count == 0
            ? new HashSet<Guid>()
            : (await _db.Drivers.AsNoTracking()
                .Where(d => assignedDriverIds.Contains(d.Id) && d.PersonId != null)
                .Select(d => d.PersonId!.Value)
                .ToListAsync(cancellationToken))
                .ToHashSet();

        var persons = await _db.Persons.AsNoTracking()
            .Where(p => p.IsActive && !personIdsCoveredByVehicle.Contains(p.Id))
            .OrderBy(p => p.LastName).ThenBy(p => p.FirstName)
            .Select(p => new LivePersonPinDto(
                p.Id,
                p.FirstName,
                p.LastName,
                p.LastLatitude,
                p.LastLongitude,
                p.LastGpsAtUtc,
                p.LiveState,
                p.LastSpeedKph,
                p.LastHeadingDegrees))
            .ToListAsync(cancellationToken);

        return Ok(new LiveFleetMapDto(vehicles, persons));
    }
}
