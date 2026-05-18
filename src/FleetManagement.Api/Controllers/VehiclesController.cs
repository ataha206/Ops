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
[Route("api/tenant/vehicles")]
public sealed class VehiclesController : ControllerBase
{
    private readonly FleetDbContext _db;
    private readonly ITenantContext _tenant;

    public VehiclesController(FleetDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public sealed record VehicleDto(
        Guid Id,
        string PlateNumber,
        string? Make,
        string? Model,
        int? Year,
        string? Vin,
        VehicleStatus Status,
        int OdometerKm,
        Guid? AssignedDriverId,
        string? Color,
        BodyStyle BodyStyle,
        FuelType FuelType,
        TransmissionType Transmission,
        int? EngineDisplacementCc,
        int? EnginePowerHp,
        int? SeatingCapacity,
        int? CurbWeightKg,
        int? GrossVehicleWeightKg,
        int? PayloadCapacityKg,
        int? AxleCount,
        string? TireSize,
        DateTime? RegistrationExpiryUtc,
        string? InsuranceCompany,
        string? InsurancePolicyNumber,
        DateTime? InsuranceExpiryUtc,
        DateTime? PurchaseDateUtc,
        string? AdditionalSpecifications,
        double? LastLatitude,
        double? LastLongitude,
        DateTime? LastGpsAtUtc,
        VehicleLiveState LiveState,
        int? LastSpeedKph,
        string? PhotoUrl,
        int? NextMaintenanceDueOdometerKm,
        int? NextOilChangeDueOdometerKm,
        int? OilChangeIntervalKm,
        DateTime? TechnicalInspectionExpiryUtc,
        Guid? ColorListItemId,
        Guid? ManufacturerListItemId,
        Guid? VehicleModelListItemId,
        Guid? FuelTypeListItemId,
        Guid? BodyStyleListItemId,
        Guid? TenantInsuranceCompanyId,
        string? TelematicsImei,
        DateTime CreatedAtUtc);

    public sealed record UpsertVehicleRequest(
        string PlateNumber,
        string? Make,
        string? Model,
        int? Year,
        string? Vin,
        VehicleStatus Status,
        int OdometerKm,
        Guid? AssignedDriverId,
        string? Color,
        BodyStyle BodyStyle,
        FuelType FuelType,
        TransmissionType Transmission,
        int? EngineDisplacementCc,
        int? EnginePowerHp,
        int? SeatingCapacity,
        int? CurbWeightKg,
        int? GrossVehicleWeightKg,
        int? PayloadCapacityKg,
        int? AxleCount,
        string? TireSize,
        DateTime? RegistrationExpiryUtc,
        string? InsuranceCompany,
        string? InsurancePolicyNumber,
        DateTime? InsuranceExpiryUtc,
        DateTime? PurchaseDateUtc,
        string? AdditionalSpecifications,
        string? PhotoUrl = null,
        int? NextMaintenanceDueOdometerKm = null,
        int? NextOilChangeDueOdometerKm = null,
        int? OilChangeIntervalKm = null,
        DateTime? TechnicalInspectionExpiryUtc = null,
        Guid? ColorListItemId = null,
        Guid? ManufacturerListItemId = null,
        Guid? VehicleModelListItemId = null,
        Guid? FuelTypeListItemId = null,
        Guid? BodyStyleListItemId = null,
        Guid? TenantInsuranceCompanyId = null,
        string? TelematicsImei = null);

    private static VehicleDto Map(Vehicle v) => new(
        v.Id,
        v.PlateNumber,
        v.Make,
        v.Model,
        v.Year,
        v.Vin,
        v.Status,
        v.OdometerKm,
        v.AssignedDriverId,
        v.Color,
        v.BodyStyle,
        v.FuelType,
        v.Transmission,
        v.EngineDisplacementCc,
        v.EnginePowerHp,
        v.SeatingCapacity,
        v.CurbWeightKg,
        v.GrossVehicleWeightKg,
        v.PayloadCapacityKg,
        v.AxleCount,
        v.TireSize,
        v.RegistrationExpiryUtc,
        v.InsuranceCompany,
        v.InsurancePolicyNumber,
        v.InsuranceExpiryUtc,
        v.PurchaseDateUtc,
        v.AdditionalSpecifications,
        v.LastLatitude,
        v.LastLongitude,
        v.LastGpsAtUtc,
        v.LiveState,
        v.LastSpeedKph,
        v.PhotoUrl,
        v.NextMaintenanceDueOdometerKm,
        v.NextOilChangeDueOdometerKm,
        v.OilChangeIntervalKm,
        v.TechnicalInspectionExpiryUtc,
        v.ColorListItemId,
        v.ManufacturerListItemId,
        v.VehicleModelListItemId,
        v.FuelTypeListItemId,
        v.BodyStyleListItemId,
        v.TenantInsuranceCompanyId,
        v.TelematicsImei,
        v.CreatedAtUtc);

    private void ApplyUpsert(Vehicle v, UpsertVehicleRequest request, string? telematicsImei)
    {
        v.PlateNumber = request.PlateNumber.Trim();
        v.Make = request.Make?.Trim();
        v.Model = request.Model?.Trim();
        v.Year = request.Year;
        v.Vin = request.Vin?.Trim();
        v.Status = request.Status;
        v.OdometerKm = request.OdometerKm;
        v.AssignedDriverId = request.AssignedDriverId;
        v.Color = request.Color?.Trim();
        v.BodyStyle = request.BodyStyle;
        v.FuelType = request.FuelType;
        v.Transmission = request.Transmission;
        v.EngineDisplacementCc = request.EngineDisplacementCc;
        v.EnginePowerHp = request.EnginePowerHp;
        v.SeatingCapacity = request.SeatingCapacity;
        v.CurbWeightKg = request.CurbWeightKg;
        v.GrossVehicleWeightKg = request.GrossVehicleWeightKg;
        v.PayloadCapacityKg = request.PayloadCapacityKg;
        v.AxleCount = request.AxleCount;
        v.TireSize = request.TireSize?.Trim();
        v.RegistrationExpiryUtc = request.RegistrationExpiryUtc;
        v.InsuranceCompany = request.InsuranceCompany?.Trim();
        v.InsurancePolicyNumber = request.InsurancePolicyNumber?.Trim();
        v.InsuranceExpiryUtc = request.InsuranceExpiryUtc;
        v.PurchaseDateUtc = request.PurchaseDateUtc;
        v.AdditionalSpecifications = string.IsNullOrWhiteSpace(request.AdditionalSpecifications)
            ? null
            : request.AdditionalSpecifications.Trim();
        v.PhotoUrl = string.IsNullOrWhiteSpace(request.PhotoUrl) ? null : request.PhotoUrl.Trim();
        v.NextMaintenanceDueOdometerKm = request.NextMaintenanceDueOdometerKm;
        v.NextOilChangeDueOdometerKm = request.NextOilChangeDueOdometerKm;
        v.OilChangeIntervalKm = request.OilChangeIntervalKm;
        v.TechnicalInspectionExpiryUtc = request.TechnicalInspectionExpiryUtc;
        v.ColorListItemId = request.ColorListItemId;
        v.ManufacturerListItemId = request.ManufacturerListItemId;
        v.VehicleModelListItemId = request.VehicleModelListItemId;
        v.FuelTypeListItemId = request.FuelTypeListItemId;
        v.BodyStyleListItemId = request.BodyStyleListItemId;
        v.TenantInsuranceCompanyId = request.TenantInsuranceCompanyId;
        v.TelematicsImei = telematicsImei;
    }

    private static bool TryParseTelematicsImei(string? raw, out string? imei, out string? error)
    {
        imei = null;
        error = null;
        if (string.IsNullOrWhiteSpace(raw))
            return true;
        var digits = new string(raw.Where(char.IsAsciiDigit).ToArray());
        if (digits.Length is < 14 or > 20)
        {
            error = "Telematics IMEI must be 14–20 digits.";
            return false;
        }

        imei = digits;
        return true;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<VehicleDto>>> List(CancellationToken cancellationToken)
    {
        var items = await _db.Vehicles
            .AsNoTracking()
            .OrderBy(v => v.PlateNumber)
            .Select(v => new VehicleDto(
                v.Id,
                v.PlateNumber,
                v.Make,
                v.Model,
                v.Year,
                v.Vin,
                v.Status,
                v.OdometerKm,
                v.AssignedDriverId,
                v.Color,
                v.BodyStyle,
                v.FuelType,
                v.Transmission,
                v.EngineDisplacementCc,
                v.EnginePowerHp,
                v.SeatingCapacity,
                v.CurbWeightKg,
                v.GrossVehicleWeightKg,
                v.PayloadCapacityKg,
                v.AxleCount,
                v.TireSize,
                v.RegistrationExpiryUtc,
                v.InsuranceCompany,
                v.InsurancePolicyNumber,
                v.InsuranceExpiryUtc,
                v.PurchaseDateUtc,
                v.AdditionalSpecifications,
                v.LastLatitude,
                v.LastLongitude,
                v.LastGpsAtUtc,
                v.LiveState,
                v.LastSpeedKph,
                v.PhotoUrl,
                v.NextMaintenanceDueOdometerKm,
                v.NextOilChangeDueOdometerKm,
                v.OilChangeIntervalKm,
                v.TechnicalInspectionExpiryUtc,
                v.ColorListItemId,
                v.ManufacturerListItemId,
                v.VehicleModelListItemId,
                v.FuelTypeListItemId,
                v.BodyStyleListItemId,
                v.TenantInsuranceCompanyId,
                v.TelematicsImei,
                v.CreatedAtUtc))
            .ToListAsync(cancellationToken);

        return Ok(items);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<VehicleDto>> Get(Guid id, CancellationToken cancellationToken)
    {
        var v = await _db.Vehicles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (v == null)
            return NotFound();

        return Ok(Map(v));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPost]
    public async Task<ActionResult<VehicleDto>> Create([FromBody] UpsertVehicleRequest request, CancellationToken cancellationToken)
    {
        var tenantId = _tenant.TenantId!.Value;
        var plate = request.PlateNumber.Trim();
        if (await _db.Vehicles.AnyAsync(v => v.PlateNumber == plate, cancellationToken))
            return Conflict("Plate number already exists for this tenant.");

        if (request.AssignedDriverId.HasValue &&
            !await _db.Drivers.AnyAsync(d => d.Id == request.AssignedDriverId.Value, cancellationToken))
            return BadRequest("Assigned driver was not found.");

        if (request.TenantInsuranceCompanyId.HasValue &&
            !await _db.TenantInsuranceCompanies.AnyAsync(i => i.Id == request.TenantInsuranceCompanyId.Value, cancellationToken))
            return BadRequest("Insurance company was not found.");

        if (!TryParseTelematicsImei(request.TelematicsImei, out var telematicsImei, out var imeiErr))
            return BadRequest(imeiErr);
        if (telematicsImei != null &&
            await _db.Vehicles.IgnoreQueryFilters().AnyAsync(v => v.TelematicsImei == telematicsImei, cancellationToken))
            return Conflict("Telematics IMEI is already assigned to another vehicle.");

        var v = new Vehicle { Id = Guid.NewGuid(), TenantId = tenantId, CreatedAtUtc = DateTime.UtcNow };
        ApplyUpsert(v, request with { PlateNumber = plate }, telematicsImei);

        _db.Vehicles.Add(v);
        await _db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = v.Id }, Map(v));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<VehicleDto>> Update(Guid id, [FromBody] UpsertVehicleRequest request, CancellationToken cancellationToken)
    {
        var v = await _db.Vehicles.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (v == null)
            return NotFound();

        var plate = request.PlateNumber.Trim();
        if (await _db.Vehicles.AnyAsync(x => x.PlateNumber == plate && x.Id != id, cancellationToken))
            return Conflict("Plate number already exists for this tenant.");

        if (request.AssignedDriverId.HasValue &&
            !await _db.Drivers.AnyAsync(d => d.Id == request.AssignedDriverId.Value, cancellationToken))
            return BadRequest("Assigned driver was not found.");

        if (request.TenantInsuranceCompanyId.HasValue &&
            !await _db.TenantInsuranceCompanies.AnyAsync(i => i.Id == request.TenantInsuranceCompanyId.Value, cancellationToken))
            return BadRequest("Insurance company was not found.");

        if (!TryParseTelematicsImei(request.TelematicsImei, out var telematicsImei, out var imeiErr))
            return BadRequest(imeiErr);
        if (telematicsImei != null &&
            await _db.Vehicles.IgnoreQueryFilters()
                .AnyAsync(x => x.TelematicsImei == telematicsImei && x.Id != id, cancellationToken))
            return Conflict("Telematics IMEI is already assigned to another vehicle.");

        ApplyUpsert(v, request with { PlateNumber = plate }, telematicsImei);

        await _db.SaveChangesAsync(cancellationToken);

        return Ok(Map(v));
    }

    [Authorize(Policy = "TenantAdmin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var v = await _db.Vehicles.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (v == null)
            return NotFound();

        _db.Vehicles.Remove(v);
        await _db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }
}
