namespace FleetManagement.Domain.Entities;

/// <summary>GPS-derived movement segment between stationary periods (inputs for fuel, scoring, billing).</summary>
public class VehicleTrip
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid VehicleId { get; set; }

    public DateTime StartedAtUtc { get; set; }
    public DateTime EndedAtUtc { get; set; }

    public double StartLatitude { get; set; }
    public double StartLongitude { get; set; }
    public double EndLatitude { get; set; }
    public double EndLongitude { get; set; }

    /// <summary>Path length from GPS polyline (km), not map-matched.</summary>
    public double DistanceKm { get; set; }

    public int DurationSeconds { get; set; }

    /// <summary>Time spent in short idle / micro-stops inside the trip (seconds).</summary>
    public int IdleSeconds { get; set; }

    public int? MaxSpeedKph { get; set; }
    public int PointCount { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
