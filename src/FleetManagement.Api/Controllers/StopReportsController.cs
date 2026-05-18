using FleetManagement.Api.Telemetry;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/reports/stop-periods")]
public sealed class StopReportsController : ControllerBase
{
    private const int MaxRangeDays = 31;

    private readonly FleetDbContext _db;

    public StopReportsController(FleetDbContext db) => _db = db;

    public sealed record StopPeriodRowDto(
        string SubjectKind,
        Guid SubjectId,
        string DisplayName,
        DateTime StartedAtUtc,
        DateTime EndedAtUtc,
        double Latitude,
        double Longitude,
        int DurationSeconds,
        double MaxRadiusMeters);

    /// <summary>
    /// vehicleIds / personIds: comma-separated GUIDs; omit = all tenant vehicles / persons respectively.
    /// Stops = low speed within radius of anchor for at least minStopMinutes.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<StopPeriodRowDto>>> GetStopPeriods(
        [FromQuery] DateTime fromUtc,
        [FromQuery] DateTime toUtc,
        [FromQuery] string? vehicleIds,
        [FromQuery] string? personIds,
        [FromQuery] int minStopMinutes = 3,
        [FromQuery] int maxSpeedKph = 5,
        [FromQuery] int radiusMeters = 50,
        CancellationToken cancellationToken = default)
    {
        if (toUtc <= fromUtc)
            return BadRequest("toUtc must be after fromUtc.");
        if ((toUtc - fromUtc).TotalDays > MaxRangeDays)
            return BadRequest($"Range must not exceed {MaxRangeDays} days.");
        if (minStopMinutes is < 1 or > 120)
            return BadRequest("minStopMinutes must be between 1 and 120.");
        if (maxSpeedKph is < 1 or > 40)
            return BadRequest("maxSpeedKph must be between 1 and 40.");
        if (radiusMeters is < 15 or > 500)
            return BadRequest("radiusMeters must be between 15 and 500.");

        var vehicleFilter = ParseIdFilter(vehicleIds);
        var personFilter = ParseIdFilter(personIds);

        var minDur = TimeSpan.FromMinutes(minStopMinutes);
        var allStops = new List<StopPeriodDetector.StopSegment>();

        var vehicleQuery = _db.Vehicles.AsNoTracking().Select(v => new { v.Id, v.PlateNumber });
        if (vehicleFilter != null)
            vehicleQuery = vehicleQuery.Where(v => vehicleFilter.Contains(v.Id));
        var vehicles = await vehicleQuery.ToListAsync(cancellationToken);
        if (vehicleFilter != null)
        {
            var found = vehicles.Select(v => v.Id).ToHashSet();
            foreach (var id in vehicleFilter)
            {
                if (!found.Contains(id))
                    return BadRequest($"Vehicle {id} was not found.");
            }
        }

        if (vehicles.Count > 0)
        {
            var vidList = vehicles.Select(v => v.Id).ToList();
            var plateById = vehicles.ToDictionary(v => v.Id, v => v.PlateNumber);
            var points = await _db.VehicleGpsTrackPoints.AsNoTracking()
                .Where(p => vidList.Contains(p.VehicleId) && p.RecordedAtUtc >= fromUtc && p.RecordedAtUtc <= toUtc)
                .OrderBy(p => p.VehicleId).ThenBy(p => p.RecordedAtUtc)
                .Select(p => new
                {
                    p.VehicleId,
                    p.Latitude,
                    p.Longitude,
                    p.RecordedAtUtc,
                    p.SpeedKph,
                })
                .ToListAsync(cancellationToken);

            var samples = points
                .Select(p => new StopPeriodDetector.GpsSample(
                    p.VehicleId,
                    plateById[p.VehicleId],
                    p.Latitude,
                    p.Longitude,
                    p.RecordedAtUtc,
                    p.SpeedKph))
                .ToList();

            foreach (var g in samples.GroupBy(s => s.EntityId))
                allStops.AddRange(StopPeriodDetector.DetectStops(g.ToList(), maxSpeedKph, radiusMeters, minDur));
        }

        var personQuery = _db.Persons.AsNoTracking()
            .Select(p => new { p.Id, Name = p.FirstName + " " + p.LastName });
        if (personFilter != null)
            personQuery = personQuery.Where(p => personFilter.Contains(p.Id));
        var persons = await personQuery.ToListAsync(cancellationToken);
        if (personFilter != null)
        {
            var found = persons.Select(p => p.Id).ToHashSet();
            foreach (var id in personFilter)
            {
                if (!found.Contains(id))
                    return BadRequest($"Person {id} was not found.");
            }
        }

        if (persons.Count > 0)
        {
            var pidList = persons.Select(p => p.Id).ToList();
            var nameById = persons.ToDictionary(p => p.Id, p => p.Name.Trim());
            var ppoints = await _db.PersonGpsTrackPoints.AsNoTracking()
                .Where(p => pidList.Contains(p.PersonId) && p.RecordedAtUtc >= fromUtc && p.RecordedAtUtc <= toUtc)
                .OrderBy(p => p.PersonId).ThenBy(p => p.RecordedAtUtc)
                .Select(p => new
                {
                    p.PersonId,
                    p.Latitude,
                    p.Longitude,
                    p.RecordedAtUtc,
                    p.SpeedKph,
                })
                .ToListAsync(cancellationToken);

            var samples = ppoints
                .Select(p => new StopPeriodDetector.GpsSample(
                    p.PersonId,
                    nameById[p.PersonId],
                    p.Latitude,
                    p.Longitude,
                    p.RecordedAtUtc,
                    p.SpeedKph))
                .ToList();

            foreach (var g in samples.GroupBy(s => s.EntityId))
                allStops.AddRange(StopPeriodDetector.DetectStops(g.ToList(), maxSpeedKph, radiusMeters, minDur));
        }

        var kindByEntity = new Dictionary<Guid, string>();
        foreach (var v in vehicles)
            kindByEntity[v.Id] = "vehicle";
        foreach (var p in persons)
            kindByEntity[p.Id] = "person";

        var dtos = allStops
            .OrderByDescending(s => s.StartedAtUtc)
            .Select(s => new StopPeriodRowDto(
                kindByEntity.GetValueOrDefault(s.EntityId, "vehicle"),
                s.EntityId,
                s.DisplayName,
                s.StartedAtUtc,
                s.EndedAtUtc,
                s.Latitude,
                s.Longitude,
                s.DurationSeconds,
                s.MaxRadiusMeters))
            .ToList();

        return Ok(dtos);
    }

    private static HashSet<Guid>? ParseIdFilter(string? csv)
    {
        if (string.IsNullOrWhiteSpace(csv))
            return null;
        var set = new HashSet<Guid>();
        foreach (var part in csv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Guid.TryParse(part, out var g))
                set.Add(g);
        }

        return set.Count == 0 ? null : set;
    }
}
