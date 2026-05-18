namespace FleetManagement.Domain.Entities;

public class Driver
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }

    /// <summary>Optional link to the master <see cref="Person"/> record (identity / contact). Denormalized name fields stay in sync when the person is updated.</summary>
    public Guid? PersonId { get; set; }

    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";

    /// <summary>National / civil ID number.</summary>
    public string? NationalId { get; set; }

    public string? LicenseNumber { get; set; }
    public DateTime? LicenseExpiryUtc { get; set; }

    /// <summary>License class printed on the driver license (<see cref="FleetManagement.Domain.Enums.SystemListCategory.DriverLicenseClass"/>).</summary>
    public Guid? LicenseClassListItemId { get; set; }

    /// <summary>Highest / permitted vehicle license class this driver may operate.</summary>
    public Guid? PermittedVehicleClassListItemId { get; set; }

    public string? Phone { get; set; }
    public string? Email { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>0–100 driver safety score from behavior analytics.</summary>
    public decimal? SafetyScore { get; set; }

    /// <summary>1–5 average performance rating.</summary>
    public decimal? StarRating { get; set; }

    public int ViolationCount { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
