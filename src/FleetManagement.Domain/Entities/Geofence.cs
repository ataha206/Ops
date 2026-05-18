namespace FleetManagement.Domain.Entities;

/// <summary>Tenant-defined polygon zone for geofencing (WGS84 lat/lng vertices).</summary>
public sealed class Geofence
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    /// <summary>JSON array: [{"latitude":..,"longitude":..},...] at least three vertices.</summary>
    public string PolygonJson { get; set; } = "[]";
    /// <summary>Optional CSS color e.g. #4285F4 for map display.</summary>
    public string? ColorHex { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
