using FleetManagement.Domain.Enums;

namespace FleetManagement.Domain.Entities;

/// <summary>Platform-wide lookup row (colors, makes, models, years, fuel, body, license classes).</summary>
public class SystemListItem
{
    public Guid Id { get; set; }
    public SystemListCategory Category { get; set; }

    /// <summary>For <see cref="SystemListCategory.VehicleModel"/> links to <see cref="SystemListCategory.Manufacturer"/> item.</summary>
    public Guid? ParentId { get; set; }

    /// <summary>Stable code for seeding and integrations (e.g. MAKE-TOYOTA).</summary>
    public string? Code { get; set; }

    /// <summary>Primary display name (typically Arabic).</summary>
    public string Name { get; set; } = "";

    public string? NameEn { get; set; }

    /// <summary>For <see cref="SystemListCategory.ModelYear"/>.</summary>
    public int? YearValue { get; set; }

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
