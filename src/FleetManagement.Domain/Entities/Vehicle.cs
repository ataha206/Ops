using FleetManagement.Domain.Enums;

namespace FleetManagement.Domain.Entities;

public class Vehicle
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string PlateNumber { get; set; } = "";
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public string? Vin { get; set; }
    public VehicleStatus Status { get; set; } = VehicleStatus.Active;
    public int OdometerKm { get; set; }
    public Guid? AssignedDriverId { get; set; }

    /// <summary>Optional link to system color list.</summary>
    public Guid? ColorListItemId { get; set; }

    public Guid? ManufacturerListItemId { get; set; }
    public Guid? VehicleModelListItemId { get; set; }
    public Guid? FuelTypeListItemId { get; set; }
    public Guid? BodyStyleListItemId { get; set; }

    /// <summary>Optional link to tenant insurance directory.</summary>
    public Guid? TenantInsuranceCompanyId { get; set; }

    /// <summary>Exterior color.</summary>
    public string? Color { get; set; }

    public BodyStyle BodyStyle { get; set; } = BodyStyle.Unspecified;
    public FuelType FuelType { get; set; } = FuelType.Unspecified;
    public TransmissionType Transmission { get; set; } = TransmissionType.Unspecified;

    /// <summary>Engine displacement in cubic centimeters.</summary>
    public int? EngineDisplacementCc { get; set; }

    /// <summary>Engine power in metric horsepower (PS).</summary>
    public int? EnginePowerHp { get; set; }

    public int? SeatingCapacity { get; set; }
    public int? CurbWeightKg { get; set; }

    /// <summary>Gross vehicle weight (kg) where applicable.</summary>
    public int? GrossVehicleWeightKg { get; set; }

    /// <summary>Design max payload capacity (kg).</summary>
    public int? PayloadCapacityKg { get; set; }

    public int? AxleCount { get; set; }
    public string? TireSize { get; set; }

    public DateTime? RegistrationExpiryUtc { get; set; }
    public string? InsuranceCompany { get; set; }
    public string? InsurancePolicyNumber { get; set; }
    public DateTime? InsuranceExpiryUtc { get; set; }
    public DateTime? PurchaseDateUtc { get; set; }

    /// <summary>Free-text technical specs / notes.</summary>
    public string? AdditionalSpecifications { get; set; }

    // —— Live tracking (demo / telematics integration) ——
    public double? LastLatitude { get; set; }
    public double? LastLongitude { get; set; }
    public DateTime? LastGpsAtUtc { get; set; }
    public VehicleLiveState LiveState { get; set; } = VehicleLiveState.Offline;
    public int? LastSpeedKph { get; set; }

    /// <summary>Course over ground from last telematics fix, degrees clockwise from north (0–360).</summary>
    public double? LastHeadingDegrees { get; set; }

    /// <summary>Geofence zone containing the last known position (null = outside configured zones).</summary>
    public Guid? InsideGeofenceId { get; set; }

    /// <summary>Start of continuous idle/low-speed interval for long-stop detection.</summary>
    public DateTime? IdleSinceUtc { get; set; }

    /// <summary>Device-reported battery level (0–100) when the protocol provides it.</summary>
    public int? LastBatteryPercent { get; set; }

    /// <summary>Optional Teltonika / FM device IMEI for inbound telematics (TCP Codec 8 / 8E).</summary>
    public string? TelematicsImei { get; set; }

    /// <summary>Public or blob URL for primary vehicle photo.</summary>
    public string? PhotoUrl { get; set; }

    /// <summary>Odometer value at which next routine service is due (preventive scheduling).</summary>
    public int? NextMaintenanceDueOdometerKm { get; set; }

    public DateTime? TechnicalInspectionExpiryUtc { get; set; }

    /// <summary>Odometer at which oil change is due (manual / fleet rule, no CAN).</summary>
    public int? NextOilChangeDueOdometerKm { get; set; }

    /// <summary>Typical km between oil changes for this vehicle (e.g. 8000–15000).</summary>
    public int? OilChangeIntervalKm { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
