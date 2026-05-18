namespace FleetManagement.Domain.Enums;

/// <summary>Global reference-data lists (platform-managed).</summary>
public enum SystemListCategory
{
    VehicleColor = 0,
    Manufacturer = 1,
    VehicleModel = 2,
    ModelYear = 3,
    FuelType = 4,
    BodyStyle = 5,

    /// <summary>Driver license class (e.g. B, C1, heavy).</summary>
    DriverLicenseClass = 6,
}
