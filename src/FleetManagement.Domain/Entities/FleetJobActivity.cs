using FleetManagement.Domain.Enums;

namespace FleetManagement.Domain.Entities;

public class FleetJobActivity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid FleetJobId { get; set; }

    /// <summary>Fleet driver when the event is attributed to vehicle/driver context; optional if <see cref="PersonId"/> is set.</summary>
    public Guid? DriverId { get; set; }

    /// <summary>Field-app person when the event comes from the mobile app user.</summary>
    public Guid? PersonId { get; set; }

    public FleetJobActivityType Type { get; set; }
    public DateTime OccurredAtUtc { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public FleetJobStatus? PreviousStatus { get; set; }
    public FleetJobStatus? NewStatus { get; set; }
    public string? NoteText { get; set; }

    /// <summary>Relative URL served under configured static files (e.g. /job-uploads/...).</summary>
    public string? MediaUrl { get; set; }
    public string? MediaMimeType { get; set; }
    public string? OriginalFileName { get; set; }
}
