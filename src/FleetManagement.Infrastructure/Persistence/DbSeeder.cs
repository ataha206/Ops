using FleetManagement.Application.Security;
using FleetManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FleetManagement.Infrastructure.Persistence;

public static class DbSeeder
{
    /// <summary>
    /// When <c>FLEET_SEED_WIPE=1</c> and the host environment is Development, deletes all rows from
    /// application tables (keeps <c>__EFMigrationsHistory</c>) then re-runs seed logic. Does not drop the
    /// database so it works with SQL logins that lack <c>CREATE DATABASE</c>. Never use on production.
    /// </summary>
    public static async Task SeedAsync(IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;

        var db = sp.GetRequiredService<FleetDbContext>();
        var configuration = sp.GetRequiredService<IConfiguration>();
        var env = sp.GetRequiredService<IHostEnvironment>();

        await db.Database.MigrateAsync(cancellationToken);

        var wipe = string.Equals(
            Environment.GetEnvironmentVariable("FLEET_SEED_WIPE"),
            "1",
            StringComparison.Ordinal);

        if (wipe)
        {
            if (!env.IsDevelopment())
            {
                throw new InvalidOperationException(
                    "FLEET_SEED_WIPE=1 is only allowed when ASPNETCORE_ENVIRONMENT is Development.");
            }

            await ClearAllApplicationDataAsync(db, cancellationToken);
        }

        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = sp.GetRequiredService<UserManager<ApplicationUser>>();

        string[] roles = { AppRoles.PlatformAdmin, AppRoles.TenantAdmin, AppRoles.TenantMember };
        foreach (var role in roles)
        {
            if (await roleManager.RoleExistsAsync(role))
                continue;

            await roleManager.CreateAsync(new IdentityRole<Guid>
            {
                Id = Guid.NewGuid(),
                Name = role,
                NormalizedName = role.ToUpperInvariant()
            });
        }

        var email = configuration["Seed:PlatformAdminEmail"] ?? "admin@platform.local";
        var password = configuration["Seed:PlatformAdminPassword"] ?? "Admin123!";

        var admin = await userManager.FindByEmailAsync(email);
        if (admin != null)
        {
            if (!await userManager.IsInRoleAsync(admin, AppRoles.PlatformAdmin))
                await userManager.AddToRoleAsync(admin, AppRoles.PlatformAdmin);
            if (admin.TenantId.HasValue)
            {
                admin.TenantId = null;
                await userManager.UpdateAsync(admin);
            }
        }
        else
        {
            admin = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = "Platform Administrator",
                TenantId = null
            };

            var result = await userManager.CreateAsync(admin, password);
            if (!result.Succeeded)
                throw new InvalidOperationException(string.Join("; ", result.Errors.Select(e => e.Description)));

            await userManager.AddToRoleAsync(admin, AppRoles.PlatformAdmin);
        }

        await SystemLookupSeedIds.EnsureSeedAsync(db, cancellationToken);
        await JawwalDemoSeeder.SeedIfEnabledAsync(services, configuration, cancellationToken);
        await JawwalDemoSeeder.EnsureDriverMemberLoginAsync(services, configuration, cancellationToken);
    }

    /// <summary>
    /// Removes all rows from user tables; preserves EF migration history so <see cref="DbContext.Database.MigrateAsync"/>
    /// does not try to recreate an existing schema.
    /// </summary>
    private static async Task ClearAllApplicationDataAsync(FleetDbContext db, CancellationToken cancellationToken)
    {
        const string sql = """
            DECLARE @sql nvarchar(max) = N'';

            SELECT @sql = @sql + N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) + N' NOCHECK CONSTRAINT ALL;' + CHAR(10)
            FROM sys.tables
            WHERE is_ms_shipped = 0;

            IF LEN(@sql) > 0
                EXEC sys.sp_executesql @sql;

            SET @sql = N'';

            SELECT @sql = @sql + N'DELETE FROM ' + QUOTENAME(TABLE_SCHEMA) + N'.' + QUOTENAME(TABLE_NAME) + N';' + CHAR(10)
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_TYPE = N'BASE TABLE'
              AND TABLE_SCHEMA = N'dbo'
              AND TABLE_NAME NOT IN (N'__EFMigrationsHistory');

            IF LEN(@sql) > 0
                EXEC sys.sp_executesql @sql;

            SET @sql = N'';

            SELECT @sql = @sql + N'ALTER TABLE ' + QUOTENAME(SCHEMA_NAME(schema_id)) + N'.' + QUOTENAME(name) + N' WITH CHECK CHECK CONSTRAINT ALL;' + CHAR(10)
            FROM sys.tables
            WHERE is_ms_shipped = 0;

            IF LEN(@sql) > 0
                EXEC sys.sp_executesql @sql;
            """;

        await db.Database.ExecuteSqlRawAsync(sql, cancellationToken);
    }
}
