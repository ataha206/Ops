namespace FleetManagement.Api.Telematics;

public sealed record TeltonikaGpsRecord(
    double Latitude,
    double Longitude,
    DateTime RecordedAtUtc,
    int? SpeedKph,
    double? HeadingDegrees,
    int? BatteryPercent = null);
