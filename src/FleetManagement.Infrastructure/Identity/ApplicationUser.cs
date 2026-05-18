using Microsoft.AspNetCore.Identity;

namespace FleetManagement.Infrastructure.Identity;

public class ApplicationUser : IdentityUser<Guid>
{
    public Guid? TenantId { get; set; }

    /// <summary>Optional link to a <see cref="Domain.Entities.Driver"/> for mobile / field logins (same tenant).</summary>
    public Guid? DriverId { get; set; }

    /// <summary>Optional link to a <see cref="Domain.Entities.Person"/> for the field app (same tenant). Separate from <see cref="DriverId"/>.</summary>
    public Guid? PersonId { get; set; }

    public string? FullName { get; set; }
}
