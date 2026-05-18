using FleetManagement.Application.Abstractions;
using FleetManagement.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FleetManagement.Infrastructure.Persistence.Design;

/// <summary>Allows <c>dotnet ef</c> without starting the API (avoids file locks).</summary>
public sealed class FleetDbContextFactory : IDesignTimeDbContextFactory<FleetDbContext>
{
    public FleetDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<FleetDbContext>()
            .UseSqlServer(
                Environment.GetEnvironmentVariable("FLEET_DESIGN_SQL") ??
                "Server=(localdb)\\mssqllocaldb;Database=fleet_design;Trusted_Connection=True;MultipleActiveResultSets=true")
            .Options;

        return new FleetDbContext(options, DesignTimeTenantContext.Instance);
    }

    private sealed class DesignTimeTenantContext : ITenantContext
    {
        public static readonly DesignTimeTenantContext Instance = new();
        public Guid? TenantId => null;
        public bool IsPlatformAdmin => true;
        public Guid? UserId => null;
        public Guid? DriverId => null;
        public Guid? PersonId => null;
    }
}
