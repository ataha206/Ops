using System.Globalization;
using FleetManagement.Api.Services;
using FleetManagement.Application.Abstractions;
using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/driver-behavior")]
public sealed class DriverBehaviorController : ControllerBase
{
    private const int MaxRangeDays = 92;

    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly DriverBehaviorProcessingService _processor;

    public DriverBehaviorController(
        FleetDbContext db,
        ITenantContext tenant,
        DriverBehaviorProcessingService processor)
    {
        _db = db;
        _tenant = tenant;
        _processor = processor;
    }

    public sealed record BehaviorSummaryDto(
        Guid? DriverId,
        string? DriverName,
        DateTime PeriodFromUtc,
        DateTime PeriodToUtcExclusive,
        double? AvgScore,
        int DaysWithData,
        int OverspeedCount,
        int HarshBrakingCount,
        int HarshAccelerationCount,
        int SharpCorneringCount,
        int ExcessiveIdleMinutes,
        double DistanceKm,
        int DrivingTimeMinutes);

    public sealed record LeaderboardRowDto(
        int Rank,
        Guid DriverId,
        string DriverName,
        double AvgScore,
        int DaysScored,
        double DistanceKm);

    public sealed record AlertDto(
        Guid Id,
        Guid DriverId,
        string DriverName,
        Guid VehicleId,
        string PlateNumber,
        DriverBehaviorAlertType AlertType,
        DateTime OccurredAtUtc,
        int? SpeedKph,
        double? MetricValue,
        DateTime? AcknowledgedAtUtc);

    public sealed record WeeklySliceDto(
        int IsoYear,
        int IsoWeek,
        DateTime WeekStartUtc,
        DateTime WeekEndUtcExclusive,
        IReadOnlyList<WeeklyDriverRowDto> Rows);

    public sealed record WeeklyDriverRowDto(
        Guid DriverId,
        string DriverName,
        double AvgScore,
        int EventTotal,
        double DistanceKm);

    /// <summary>Aggregated metrics for a period (defaults: last 7 days).</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<BehaviorSummaryDto>> GetSummary(
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] Guid? driverId,
        CancellationToken cancellationToken)
    {
        if (_tenant.TenantId is not { } tenantId)
            return Unauthorized();

        var to = (toUtc ?? DateTime.UtcNow).Date.AddDays(1);
        var from = (fromUtc ?? to.AddDays(-7)).Date;
        if (to <= from)
            return BadRequest("Invalid range.");
        if ((to - from).TotalDays > MaxRangeDays)
            return BadRequest($"Range must not exceed {MaxRangeDays} days.");

        if (driverId is { } did &&
            !await _db.Drivers.AsNoTracking().AnyAsync(d => d.Id == did, cancellationToken))
            return NotFound();

        var q = _db.DriverBehaviorDailySummaries.AsNoTracking()
            .Where(s => s.SummaryDateUtc >= from && s.SummaryDateUtc < to);
        if (driverId is { } d2)
            q = q.Where(s => s.DriverId == d2);

        var rows = await q.ToListAsync(cancellationToken);
        string? name = null;
        if (driverId is { } d3)
        {
            name = await _db.Drivers.AsNoTracking()
                .Where(d => d.Id == d3)
                .Select(d => d.FirstName + " " + d.LastName)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (rows.Count == 0)
        {
            return Ok(new BehaviorSummaryDto(
                driverId,
                name,
                from,
                to,
                null,
                0,
                0,
                0,
                0,
                0,
                0,
                0,
                0));
        }

        var avg = rows.Average(s => s.Score);
        var days = rows.Select(s => s.SummaryDateUtc.Date).Distinct().Count();

        return Ok(new BehaviorSummaryDto(
            driverId,
            name,
            from,
            to,
            Math.Round(avg, 1),
            days,
            rows.Sum(s => s.OverspeedCount),
            rows.Sum(s => s.HarshBrakingCount),
            rows.Sum(s => s.HarshAccelerationCount),
            rows.Sum(s => s.SharpCorneringCount),
            (int)Math.Round(rows.Sum(s => s.ExcessiveIdleSeconds) / 60.0),
            Math.Round(rows.Sum(s => s.DistanceKm), 1),
            (int)Math.Round(rows.Sum(s => s.DrivingTimeSeconds) / 60.0)));
    }

    /// <summary>Highest average daily scores in the period.</summary>
    [HttpGet("leaderboard")]
    public async Task<ActionResult<IReadOnlyList<LeaderboardRowDto>>> GetLeaderboard(
        [FromQuery] DateTime? fromUtc,
        [FromQuery] DateTime? toUtc,
        [FromQuery] int top = 30,
        CancellationToken cancellationToken = default)
    {
        if (_tenant.TenantId is null)
            return Unauthorized();

        var to = (toUtc ?? DateTime.UtcNow).Date.AddDays(1);
        var from = (fromUtc ?? to.AddDays(-30)).Date;
        if (to <= from)
            return BadRequest("Invalid range.");
        if ((to - from).TotalDays > MaxRangeDays)
            return BadRequest($"Range must not exceed {MaxRangeDays} days.");
        top = Math.Clamp(top, 5, 100);

        var grouped = await _db.DriverBehaviorDailySummaries.AsNoTracking()
            .Where(s => s.SummaryDateUtc >= from && s.SummaryDateUtc < to)
            .GroupBy(s => s.DriverId)
            .Select(g => new
            {
                DriverId = g.Key,
                AvgScore = g.Average(x => x.Score),
                Days = g.Count(),
                Dist = g.Sum(x => x.DistanceKm),
            })
            .OrderByDescending(x => x.AvgScore)
            .Take(top)
            .ToListAsync(cancellationToken);

        var ids = grouped.Select(x => x.DriverId).ToList();
        var names = await _db.Drivers.AsNoTracking()
            .Where(d => ids.Contains(d.Id))
            .Select(d => new { d.Id, Name = d.FirstName + " " + d.LastName })
            .ToListAsync(cancellationToken);
        var nameById = names.ToDictionary(x => x.Id, x => x.Name);

        var rank = 1;
        var list = grouped.Select(g => new LeaderboardRowDto(
            rank++,
            g.DriverId,
            nameById.GetValueOrDefault(g.DriverId, "?"),
            Math.Round(g.AvgScore, 1),
            g.Days,
            Math.Round(g.Dist, 1))).ToList();

        return Ok(list);
    }

    [HttpGet("alerts")]
    public async Task<ActionResult<IReadOnlyList<AlertDto>>> GetAlerts(
        [FromQuery] DateTime? fromUtc,
        [FromQuery] int take = 50,
        CancellationToken cancellationToken = default)
    {
        if (_tenant.TenantId is null)
            return Unauthorized();

        take = Math.Clamp(take, 10, 200);
        var sinceDay = (fromUtc ?? DateTime.UtcNow.AddDays(-14)).Date;

        var query =
            from a in _db.DriverBehaviorAlerts.AsNoTracking()
            join d in _db.Drivers.AsNoTracking() on a.DriverId equals d.Id
            join v in _db.Vehicles.AsNoTracking() on a.VehicleId equals v.Id
            where a.OccurredAtUtc >= sinceDay
            orderby a.OccurredAtUtc descending
            select new
            {
                a.Id,
                a.DriverId,
                DriverName = d.FirstName + " " + d.LastName,
                a.VehicleId,
                v.PlateNumber,
                a.AlertType,
                a.OccurredAtUtc,
                a.SpeedKph,
                a.MetricValue,
                a.AcknowledgedAtUtc,
            };

        var raw = await query.Take(take).ToListAsync(cancellationToken);

        var dtos = raw
            .Select(x => new AlertDto(
                x.Id,
                x.DriverId,
                x.DriverName,
                x.VehicleId,
                x.PlateNumber,
                x.AlertType,
                x.OccurredAtUtc,
                x.SpeedKph,
                x.MetricValue,
                x.AcknowledgedAtUtc))
            .ToList();

        return Ok(dtos);
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost("alerts/{id:guid}/acknowledge")]
    public async Task<ActionResult> AcknowledgeAlert(Guid id, CancellationToken cancellationToken)
    {
        if (_tenant.TenantId is null || _tenant.UserId is not { } uid)
            return Unauthorized();

        var a = await _db.DriverBehaviorAlerts.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (a == null)
            return NotFound();

        a.AcknowledgedAtUtc = DateTime.UtcNow;
        a.AcknowledgedByUserId = uid;
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>Per-ISO-week rollups for recent weeks.</summary>
    [HttpGet("weekly-report")]
    public async Task<ActionResult<IReadOnlyList<WeeklySliceDto>>> GetWeeklyReport(
        [FromQuery] int weeks = 4,
        CancellationToken cancellationToken = default)
    {
        if (_tenant.TenantId is null)
            return Unauthorized();

        weeks = Math.Clamp(weeks, 1, 12);
        var summaries = await _db.DriverBehaviorDailySummaries.AsNoTracking()
            .Where(s => s.SummaryDateUtc >= DateTime.UtcNow.Date.AddDays(-7 * weeks - 7))
            .Select(s => new
            {
                s.DriverId,
                s.SummaryDateUtc,
                s.Score,
                Events = s.OverspeedCount + s.HarshBrakingCount + s.HarshAccelerationCount + s.SharpCorneringCount,
                s.DistanceKm,
            })
            .ToListAsync(cancellationToken);

        var slices = new List<WeeklySliceDto>();
        var today = DateTime.UtcNow.Date;

        for (var i = 0; i < weeks; i++)
        {
            var refDay = today.AddDays(-7 * i);
            var isoYear = ISOWeek.GetYear(refDay);
            var isoWeek = ISOWeek.GetWeekOfYear(refDay);
            var start = ISOWeek.ToDateTime(isoYear, isoWeek, DayOfWeek.Monday).Date;
            var end = start.AddDays(7);

            var inWeek = summaries.Where(s => s.SummaryDateUtc >= start && s.SummaryDateUtc < end).ToList();
            var rows = inWeek
                .GroupBy(s => s.DriverId)
                .Select(g => new WeeklyDriverRowDto(
                    g.Key,
                    "",
                    Math.Round(g.Average(x => x.Score), 1),
                    g.Sum(x => x.Events),
                    Math.Round(g.Sum(x => x.DistanceKm), 1)))
                .OrderByDescending(r => r.AvgScore)
                .ToList();

            if (rows.Count > 0)
            {
                var ids = rows.Select(r => r.DriverId).ToList();
                var names = await _db.Drivers.AsNoTracking()
                    .Where(d => ids.Contains(d.Id))
                    .Select(d => new { d.Id, Name = d.FirstName + " " + d.LastName })
                    .ToListAsync(cancellationToken);
                var nb = names.ToDictionary(x => x.Id, x => x.Name);
                rows = rows
                    .Select(r => r with { DriverName = nb.GetValueOrDefault(r.DriverId, "?") })
                    .ToList();
            }

            slices.Add(new WeeklySliceDto(isoYear, isoWeek, start, end, rows));
        }

        return Ok(slices);
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost("rebuild")]
    public async Task<ActionResult> Rebuild(
        [FromQuery] DateTime fromUtc,
        [FromQuery] DateTime toUtc,
        CancellationToken cancellationToken)
    {
        if (_tenant.TenantId is not { } tenantId)
            return Unauthorized();

        var to = toUtc.Date;
        var from = fromUtc.Date;
        if (to < from)
            return BadRequest("toUtc must be on or after fromUtc.");
        if ((to - from).TotalDays > MaxRangeDays)
            return BadRequest($"Range must not exceed {MaxRangeDays} days.");

        await _processor.RebuildForTenantAsync(tenantId, from, to, cancellationToken);
        return NoContent();
    }
}
