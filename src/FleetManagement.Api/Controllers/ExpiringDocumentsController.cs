using FleetManagement.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Api.Controllers;

[Authorize(Policy = "TenantUser")]
[ApiController]
[Route("api/tenant/documents")]
public sealed class ExpiringDocumentsController : ControllerBase
{
    private readonly FleetDbContext _db;

    public ExpiringDocumentsController(FleetDbContext db)
    {
        _db = db;
    }

    public sealed record ExpiringItemDto(
        string Category,
        string EntityType,
        Guid EntityId,
        string Label,
        DateTime ExpiresAtUtc,
        bool IsExpired);

    /// <summary>Driver licenses, vehicle registration, insurance, and technical inspection expiries within the window.</summary>
    [HttpGet("expiring")]
    public async Task<ActionResult<IReadOnlyList<ExpiringItemDto>>> Expiring(
        [FromQuery] int withinDays = 90,
        CancellationToken cancellationToken = default)
    {
        if (withinDays < 1 || withinDays > 730)
            return BadRequest("withinDays must be between 1 and 730.");

        var now = DateTime.UtcNow;
        var until = now.AddDays(withinDays);

        var drivers = await _db.Drivers
            .AsNoTracking()
            .Where(d => d.LicenseExpiryUtc != null && d.LicenseExpiryUtc <= until)
            .Select(d => new ExpiringItemDto(
                "DriverLicense",
                "Driver",
                d.Id,
                d.FirstName + " " + d.LastName,
                d.LicenseExpiryUtc!.Value,
                d.LicenseExpiryUtc < now))
            .ToListAsync(cancellationToken);

        var reg = await _db.Vehicles
            .AsNoTracking()
            .Where(v => v.RegistrationExpiryUtc != null && v.RegistrationExpiryUtc <= until)
            .Select(v => new ExpiringItemDto(
                "VehicleRegistration",
                "Vehicle",
                v.Id,
                v.PlateNumber,
                v.RegistrationExpiryUtc!.Value,
                v.RegistrationExpiryUtc < now))
            .ToListAsync(cancellationToken);

        var ins = await _db.Vehicles
            .AsNoTracking()
            .Where(v => v.InsuranceExpiryUtc != null && v.InsuranceExpiryUtc <= until)
            .Select(v => new ExpiringItemDto(
                "VehicleInsurance",
                "Vehicle",
                v.Id,
                v.PlateNumber,
                v.InsuranceExpiryUtc!.Value,
                v.InsuranceExpiryUtc < now))
            .ToListAsync(cancellationToken);

        var insp = await _db.Vehicles
            .AsNoTracking()
            .Where(v => v.TechnicalInspectionExpiryUtc != null && v.TechnicalInspectionExpiryUtc <= until)
            .Select(v => new ExpiringItemDto(
                "TechnicalInspection",
                "Vehicle",
                v.Id,
                v.PlateNumber,
                v.TechnicalInspectionExpiryUtc!.Value,
                v.TechnicalInspectionExpiryUtc < now))
            .ToListAsync(cancellationToken);

        var merged = drivers
            .Concat(reg)
            .Concat(ins)
            .Concat(insp)
            .OrderBy(x => x.IsExpired ? 0 : 1)
            .ThenBy(x => x.ExpiresAtUtc)
            .ToList();

        return Ok(merged);
    }
}
