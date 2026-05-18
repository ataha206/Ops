namespace FleetManagement.Domain.Entities;

/// <summary>Historical GPS sample from a field person (mobile app), for tracks / geofence / stops.</summary>
public class PersonGpsTrackPoint
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid PersonId { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public DateTime RecordedAtUtc { get; set; }
    public int? SpeedKph { get; set; }
    public double? HeadingDegrees { get; set; }
}
