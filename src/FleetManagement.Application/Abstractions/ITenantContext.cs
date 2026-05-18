namespace FleetManagement.Application.Abstractions;

public interface ITenantContext
{
    Guid? TenantId { get; }
    bool IsPlatformAdmin { get; }
    Guid? UserId { get; }

    /// <summary>From JWT claim <c>driver_id</c> when the user is linked to a driver profile.</summary>
    Guid? DriverId { get; }

    /// <summary>From JWT claim <c>person_id</c> when the user is linked to a <see cref="Domain.Entities.Person"/> (field app).</summary>
    Guid? PersonId { get; }
}
