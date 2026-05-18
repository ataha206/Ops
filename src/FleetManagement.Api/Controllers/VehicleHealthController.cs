using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

/// <summary>
/// Vehicle compliance & service horizon (manual odometer + calendar fields — no CAN).
/// </summary>
[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/vehicle-health")]
public sealed class VehicleHealthController : ControllerBase
{
    private readonly FleetDbContext _db;

    public VehicleHealthController(FleetDbContext db)
    {
        _db = db;
    }

    /// <summary>0 = OK, 1 = due soon, 2 = overdue / expired.</summary>
    public sealed record VehicleHealthRowDto(
        Guid VehicleId,
        string PlateNumber,
        int OdometerKm,
        DateTime? RegistrationExpiryUtc,
        DateTime? InsuranceExpiryUtc,
        DateTime? TechnicalInspectionExpiryUtc,
        int? NextMaintenanceDueOdometerKm,
        int? NextOilChangeDueOdometerKm,
        int? OilChangeIntervalKm,
        int? RegistrationDaysRemaining,
        int? InsuranceDaysRemaining,
        int? InspectionDaysRemaining,
        int? MaintenanceKmRemaining,
        int? OilKmRemaining,
        byte HealthBand);

    public sealed record ScheduledMaintenanceReminderDto(
        Guid JobId,
        Guid VehicleId,
        string PlateNumber,
        string Title,
        MaintenanceType Type,
        MaintenanceJobStatus Status,
        DateTime? ScheduledAtUtc,
        int? OdometerKm);

    public sealed record VehicleHealthOverviewDto(
        IReadOnlyList<VehicleHealthRowDto> Vehicles,
        IReadOnlyList<ScheduledMaintenanceReminderDto> ScheduledJobs);

    [HttpGet("overview")]
    public async Task<ActionResult<VehicleHealthOverviewDto>> Overview(
        [FromQuery] int jobHorizonDays = 90,
        CancellationToken cancellationToken = default)
    {
        if (jobHorizonDays is < 1 or > 365)
            return BadRequest("jobHorizonDays must be between 1 and 365.");

        var today = DateTime.UtcNow.Date;
        var jobUntil = today.AddDays(jobHorizonDays);

        var vehicles = await _db.Vehicles
            .AsNoTracking()
            .OrderBy(v => v.PlateNumber)
            .Select(v => new
            {
                v.Id,
                v.PlateNumber,
                v.OdometerKm,
                v.RegistrationExpiryUtc,
                v.InsuranceExpiryUtc,
                v.TechnicalInspectionExpiryUtc,
                v.NextMaintenanceDueOdometerKm,
                v.NextOilChangeDueOdometerKm,
                v.OilChangeIntervalKm,
            })
            .ToListAsync(cancellationToken);

        var rows = vehicles
            .Select(v =>
            {
                var regDays = DaysRemaining(v.RegistrationExpiryUtc, today);
                var insDays = DaysRemaining(v.InsuranceExpiryUtc, today);
                var inspDays = DaysRemaining(v.TechnicalInspectionExpiryUtc, today);
                var maintKm = KmRemaining(v.NextMaintenanceDueOdometerKm, v.OdometerKm);
                var oilKm = KmRemaining(v.NextOilChangeDueOdometerKm, v.OdometerKm);
                var band = ComputeHealthBand(regDays, insDays, inspDays, maintKm, oilKm);
                return new VehicleHealthRowDto(
                    v.Id,
                    v.PlateNumber,
                    v.OdometerKm,
                    v.RegistrationExpiryUtc,
                    v.InsuranceExpiryUtc,
                    v.TechnicalInspectionExpiryUtc,
                    v.NextMaintenanceDueOdometerKm,
                    v.NextOilChangeDueOdometerKm,
                    v.OilChangeIntervalKm,
                    regDays,
                    insDays,
                    inspDays,
                    maintKm,
                    oilKm,
                    band);
            })
            .OrderBy(r => r.HealthBand)
            .ThenBy(r => r.PlateNumber)
            .ToList();

        var scheduledJobs = await (
                from j in _db.MaintenanceJobs.AsNoTracking()
                join v in _db.Vehicles.AsNoTracking() on j.VehicleId equals v.Id
                where j.Status == MaintenanceJobStatus.Scheduled
                      && j.ScheduledAtUtc != null
                      && j.ScheduledAtUtc >= today
                      && j.ScheduledAtUtc <= jobUntil
                orderby j.ScheduledAtUtc
                select new ScheduledMaintenanceReminderDto(
                    j.Id,
                    j.VehicleId,
                    v.PlateNumber,
                    j.Title,
                    j.Type,
                    j.Status,
                    j.ScheduledAtUtc,
                    j.OdometerKm))
            .ToListAsync(cancellationToken);

        return Ok(new VehicleHealthOverviewDto(rows, scheduledJobs));
    }

    private static int? DaysRemaining(DateTime? expiryUtc, DateTime todayUtc)
    {
        if (expiryUtc == null) return null;
        var exp = DateTime.SpecifyKind(expiryUtc.Value, DateTimeKind.Utc).Date;
        return (exp - todayUtc).Days;
    }

    private static int? KmRemaining(int? dueOdometer, int currentOdometer)
    {
        if (dueOdometer == null) return null;
        return dueOdometer.Value - currentOdometer;
    }

    /// <summary>0 ok, 1 due soon, 2 critical.</summary>
    private static byte ComputeHealthBand(
        int? regDays,
        int? insDays,
        int? inspDays,
        int? maintKm,
        int? oilKm)
    {
        if (IsExpiredOrImminentDays(regDays) || IsExpiredOrImminentDays(insDays) || IsExpiredOrImminentDays(inspDays))
            return 2;
        if (maintKm is < 0 || oilKm is < 0)
            return 2;
        if (IsDueSoonDays(regDays) || IsDueSoonDays(insDays) || IsDueSoonDays(inspDays))
            return 1;
        if (maintKm is <= 1500 || oilKm is <= 1500)
            return 1;
        return 0;
    }

    /// <summary>Expired or within 7 days.</summary>
    private static bool IsExpiredOrImminentDays(int? days) => days is <= 7;

    /// <summary>Within 30 days but not already critical band.</summary>
    private static bool IsDueSoonDays(int? days) => days is > 7 and <= 30;
}
