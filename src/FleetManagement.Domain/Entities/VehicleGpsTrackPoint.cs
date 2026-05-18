namespace FleetManagement.Domain.Entities;

/// <summary>Historical GPS sample for route playback.</summary>
public class VehicleGpsTrackPoint
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid VehicleId { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public DateTime RecordedAtUtc { get; set; }
    public int? SpeedKph { get; set; }

    /// <summary>Course over ground, degrees clockwise from north (0–360), when provided by device.</summary>
    public double? HeadingDegrees { get; set; }
}
