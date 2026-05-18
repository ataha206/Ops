using FleetManagement.Application.Abstractions;
using FleetManagement.Domain.Entities;
using FleetManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Infrastructure.Persistence;

public class FleetDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    private readonly ITenantContext _tenantContext;

    public FleetDbContext(DbContextOptions<FleetDbContext> options, ITenantContext tenantContext)
        : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<SystemListItem> SystemListItems => Set<SystemListItem>();
    public DbSet<TenantInsuranceCompany> TenantInsuranceCompanies => Set<TenantInsuranceCompany>();
    public DbSet<VehicleGpsTrackPoint> VehicleGpsTrackPoints => Set<VehicleGpsTrackPoint>();
    public DbSet<PersonGpsTrackPoint> PersonGpsTrackPoints => Set<PersonGpsTrackPoint>();
    public DbSet<VehicleTrip> VehicleTrips => Set<VehicleTrip>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Driver> Drivers => Set<Driver>();
    public DbSet<Person> Persons => Set<Person>();
    public DbSet<FleetJob> FleetJobs => Set<FleetJob>();
    public DbSet<FleetJobActivity> FleetJobActivities => Set<FleetJobActivity>();
    public DbSet<MaintenanceJob> MaintenanceJobs => Set<MaintenanceJob>();
    public DbSet<FuelLog> FuelLogs => Set<FuelLog>();
    public DbSet<FuelStation> FuelStations => Set<FuelStation>();
    public DbSet<FuelInvoice> FuelInvoices => Set<FuelInvoice>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<DriverBehaviorDailySummary> DriverBehaviorDailySummaries => Set<DriverBehaviorDailySummary>();
    public DbSet<DriverBehaviorAlert> DriverBehaviorAlerts => Set<DriverBehaviorAlert>();
    public DbSet<Geofence> Geofences => Set<Geofence>();
    public DbSet<FleetAlertRule> FleetAlertRules => Set<FleetAlertRule>();
    public DbSet<FleetAlertEvent> FleetAlertEvents => Set<FleetAlertEvent>();

    /// <summary>Used by global query filters (tenant isolation for fleet data).</summary>
    public Guid? TenantFilter => _tenantContext.TenantId;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Tenant>(entity =>
        {
            entity.Property(t => t.Name).HasMaxLength(256).IsRequired();
            entity.Property(t => t.Slug).HasMaxLength(128).IsRequired();
            entity.Property(t => t.CurrencyCode).HasMaxLength(3).IsRequired();
            entity.Property(t => t.CurrencySymbol).HasMaxLength(8);
            entity.HasIndex(t => t.Slug).IsUnique();
        });

        builder.Entity<SystemListItem>(entity =>
        {
            entity.Property(e => e.Name).HasMaxLength(256).IsRequired();
            entity.Property(e => e.NameEn).HasMaxLength(256);
            entity.Property(e => e.Code).HasMaxLength(64);
            entity.HasIndex(e => new { e.Category, e.Code }).IsUnique().HasFilter("[Code] IS NOT NULL");
            entity.HasIndex(e => e.ParentId);
            entity.HasOne<SystemListItem>().WithMany().HasForeignKey(e => e.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TenantInsuranceCompany>(entity =>
        {
            entity.Property(e => e.Name).HasMaxLength(256).IsRequired();
            entity.HasIndex(e => new { e.TenantId, e.Name });
            entity.HasQueryFilter(e =>
                TenantFilter.HasValue
                && e.TenantId == TenantFilter.Value);
        });

        builder.Entity<VehicleGpsTrackPoint>(entity =>
        {
            entity.HasIndex(e => new { e.TenantId, e.VehicleId, e.RecordedAtUtc });
            entity.HasOne<Vehicle>().WithMany().HasForeignKey(e => e.VehicleId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(e =>
                TenantFilter.HasValue
                && e.TenantId == TenantFilter.Value);
        });

        builder.Entity<PersonGpsTrackPoint>(entity =>
        {
            entity.HasIndex(e => new { e.TenantId, e.PersonId, e.RecordedAtUtc });
            entity.HasOne<Person>().WithMany().HasForeignKey(e => e.PersonId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(e =>
                TenantFilter.HasValue
                && e.TenantId == TenantFilter.Value);
        });

        builder.Entity<VehicleTrip>(entity =>
        {
            entity.HasIndex(e => new { e.TenantId, e.VehicleId, e.StartedAtUtc });
            entity.HasOne<Vehicle>().WithMany().HasForeignKey(e => e.VehicleId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasQueryFilter(e =>
                TenantFilter.HasValue
                && e.TenantId == TenantFilter.Value);
        });

        builder.Entity<Vehicle>(entity =>
        {
            entity.Property(v => v.PlateNumber).HasMaxLength(32).IsRequired();
            entity.Property(v => v.Make).HasMaxLength(128);
            entity.Property(v => v.Model).HasMaxLength(128);
            entity.Property(v => v.Vin).HasMaxLength(64);
            entity.Property(v => v.Color).HasMaxLength(64);
            entity.Property(v => v.TireSize).HasMaxLength(64);
            entity.Property(v => v.InsuranceCompany).HasMaxLength(256);
            entity.Property(v => v.InsurancePolicyNumber).HasMaxLength(128);
            entity.Property(v => v.AdditionalSpecifications).HasMaxLength(4000);
            entity.Property(v => v.PhotoUrl).HasMaxLength(512);
            entity.Property(v => v.TelematicsImei).HasMaxLength(20);
            entity.HasIndex(v => v.TelematicsImei).IsUnique().HasFilter("[TelematicsImei] IS NOT NULL");
            entity.HasIndex(v => new { v.TenantId, v.PlateNumber }).IsUnique();

            entity.HasOne<Driver>()
                .WithMany()
                .HasForeignKey(v => v.AssignedDriverId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne<TenantInsuranceCompany>()
                .WithMany()
                .HasForeignKey(v => v.TenantInsuranceCompanyId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne<SystemListItem>().WithMany().HasForeignKey(v => v.ColorListItemId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<SystemListItem>().WithMany().HasForeignKey(v => v.ManufacturerListItemId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<SystemListItem>().WithMany().HasForeignKey(v => v.VehicleModelListItemId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<SystemListItem>().WithMany().HasForeignKey(v => v.FuelTypeListItemId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<SystemListItem>().WithMany().HasForeignKey(v => v.BodyStyleListItemId)
                .OnDelete(DeleteBehavior.NoAction);

            entity.HasQueryFilter(v =>
                TenantFilter.HasValue
                && v.TenantId == TenantFilter.Value);
        });

        builder.Entity<Driver>(entity =>
        {
            entity.Property(d => d.FirstName).HasMaxLength(128).IsRequired();
            entity.Property(d => d.LastName).HasMaxLength(128).IsRequired();
            entity.Property(d => d.NationalId).HasMaxLength(32);
            entity.Property(d => d.LicenseNumber).HasMaxLength(64);
            entity.Property(d => d.Phone).HasMaxLength(32);
            entity.Property(d => d.Email).HasMaxLength(256);
            entity.Property(d => d.SafetyScore).HasPrecision(5, 2);
            entity.Property(d => d.StarRating).HasPrecision(3, 2);
            entity.HasIndex(d => new { d.TenantId, d.LicenseNumber });
            entity.HasIndex(d => new { d.TenantId, d.PersonId })
                .IsUnique()
                .HasFilter("[PersonId] IS NOT NULL");
            entity.HasOne<Person>().WithMany().HasForeignKey(d => d.PersonId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<SystemListItem>().WithMany().HasForeignKey(d => d.LicenseClassListItemId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<SystemListItem>().WithMany().HasForeignKey(d => d.PermittedVehicleClassListItemId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasQueryFilter(d =>
                TenantFilter.HasValue
                && d.TenantId == TenantFilter.Value);
        });

        builder.Entity<Person>(entity =>
        {
            entity.Property(p => p.FirstName).HasMaxLength(128).IsRequired();
            entity.Property(p => p.LastName).HasMaxLength(128).IsRequired();
            entity.Property(p => p.Phone).HasMaxLength(32);
            entity.Property(p => p.Email).HasMaxLength(256);
            entity.Property(p => p.Notes).HasMaxLength(4000);
            entity.HasIndex(p => new { p.TenantId, p.LastName, p.FirstName });
            entity.HasQueryFilter(p =>
                TenantFilter.HasValue
                && p.TenantId == TenantFilter.Value);
        });

        builder.Entity<FleetJob>(entity =>
        {
            entity.Property(j => j.Title).HasMaxLength(256).IsRequired();
            entity.HasIndex(j => new { j.TenantId, j.Status });
            entity.HasOne<Person>().WithMany().HasForeignKey(j => j.PersonId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasQueryFilter(j =>
                TenantFilter.HasValue
                && j.TenantId == TenantFilter.Value);
        });

        builder.Entity<FleetJobActivity>(entity =>
        {
            entity.Property(a => a.NoteText).HasMaxLength(4000);
            entity.Property(a => a.MediaUrl).HasMaxLength(1024);
            entity.Property(a => a.MediaMimeType).HasMaxLength(128);
            entity.Property(a => a.OriginalFileName).HasMaxLength(256);
            entity.HasIndex(a => new { a.TenantId, a.FleetJobId, a.OccurredAtUtc });
            entity.HasOne<FleetJob>().WithMany().HasForeignKey(a => a.FleetJobId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Driver>().WithMany().HasForeignKey(a => a.DriverId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<Person>().WithMany().HasForeignKey(a => a.PersonId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasQueryFilter(a =>
                TenantFilter.HasValue
                && a.TenantId == TenantFilter.Value);
        });

        builder.Entity<MaintenanceJob>(entity =>
        {
            entity.Property(m => m.Title).HasMaxLength(256).IsRequired();
            entity.HasIndex(m => new { m.TenantId, m.VehicleId });
            entity.HasQueryFilter(m =>
                TenantFilter.HasValue
                && m.TenantId == TenantFilter.Value);
        });

        builder.Entity<FuelStation>(entity =>
        {
            entity.Property(s => s.Name).HasMaxLength(256).IsRequired();
            entity.Property(s => s.Address).HasMaxLength(512);
            entity.Property(s => s.Notes).HasMaxLength(2000);
            entity.HasIndex(s => new { s.TenantId, s.Name });
            entity.HasQueryFilter(s =>
                TenantFilter.HasValue
                && s.TenantId == TenantFilter.Value);
        });

        builder.Entity<FuelInvoice>(entity =>
        {
            entity.Property(i => i.InvoiceNumber).HasMaxLength(128).IsRequired();
            entity.Property(i => i.SupplierName).HasMaxLength(256);
            entity.Property(i => i.Notes).HasMaxLength(4000);
            entity.Property(i => i.TotalAmount).HasPrecision(18, 4);
            entity.HasIndex(i => new { i.TenantId, i.InvoiceNumber });
            entity.HasQueryFilter(i =>
                TenantFilter.HasValue
                && i.TenantId == TenantFilter.Value);
        });

        builder.Entity<FuelLog>(entity =>
        {
            entity.Property(f => f.StationName).HasMaxLength(256);
            entity.Property(f => f.Notes).HasMaxLength(2000);
            entity.Property(f => f.Liters).HasPrecision(18, 4);
            entity.Property(f => f.Cost).HasPrecision(18, 4);
            entity.HasIndex(f => new { f.TenantId, f.VehicleId, f.FilledAtUtc });
            entity.HasOne<FuelStation>()
                .WithMany()
                .HasForeignKey(f => f.FuelStationId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<FuelInvoice>()
                .WithMany()
                .HasForeignKey(f => f.FuelInvoiceId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasQueryFilter(f =>
                TenantFilter.HasValue
                && f.TenantId == TenantFilter.Value);
        });

        builder.Entity<Incident>(entity =>
        {
            entity.Property(i => i.Title).HasMaxLength(256).IsRequired();
            entity.HasIndex(i => new { i.TenantId, i.OccurredAtUtc });
            entity.HasOne<Person>().WithMany().HasForeignKey(i => i.PersonId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasQueryFilter(i =>
                TenantFilter.HasValue
                && i.TenantId == TenantFilter.Value);
        });

        builder.Entity<Geofence>(entity =>
        {
            entity.Property(e => e.Name).HasMaxLength(256).IsRequired();
            entity.Property(e => e.Description).HasMaxLength(2000);
            entity.Property(e => e.PolygonJson).IsRequired();
            entity.Property(e => e.ColorHex).HasMaxLength(16);
            entity.HasIndex(e => new { e.TenantId, e.Name });
            entity.HasQueryFilter(e =>
                TenantFilter.HasValue
                && e.TenantId == TenantFilter.Value);
        });

        builder.Entity<FleetAlertRule>(entity =>
        {
            entity.Property(r => r.Name).HasMaxLength(256).IsRequired();
            entity.Property(r => r.ParametersJson).IsRequired();
            entity.Property(r => r.RecipientEmails).HasMaxLength(4000);
            entity.Property(r => r.RecipientPhones).HasMaxLength(2000);
            entity.Property(r => r.VehicleIdsJson).HasMaxLength(4000);
            entity.HasIndex(r => new { r.TenantId, r.IsEnabled });
            entity.HasIndex(r => new { r.TenantId, r.RuleType });
            entity.HasQueryFilter(r =>
                TenantFilter.HasValue
                && r.TenantId == TenantFilter.Value);
        });

        builder.Entity<FleetAlertEvent>(entity =>
        {
            entity.Property(e => e.Title).HasMaxLength(512).IsRequired();
            entity.Property(e => e.Detail).HasMaxLength(4000);
            entity.Property(e => e.DispatchLog).HasColumnType("nvarchar(max)");
            entity.HasIndex(e => new { e.TenantId, e.FiredAtUtc });
            entity.HasIndex(e => new { e.TenantId, e.VehicleId, e.FiredAtUtc });
            entity.HasIndex(e => new { e.TenantId, e.RuleId, e.FiredAtUtc });
            entity.HasIndex(e => e.RuleId);
            entity.HasIndex(e => e.VehicleId);
            entity.HasOne<FleetAlertRule>().WithMany().HasForeignKey(e => e.RuleId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Vehicle>().WithMany().HasForeignKey(e => e.VehicleId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasQueryFilter(e =>
                TenantFilter.HasValue
                && e.TenantId == TenantFilter.Value);
        });

        builder.Entity<DriverBehaviorDailySummary>(entity =>
        {
            entity.HasIndex(e => new { e.TenantId, e.DriverId, e.SummaryDateUtc }).IsUnique();
            entity.HasIndex(e => new { e.TenantId, e.SummaryDateUtc });
            entity.HasOne<Driver>().WithMany().HasForeignKey(e => e.DriverId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasQueryFilter(e =>
                TenantFilter.HasValue
                && e.TenantId == TenantFilter.Value);
        });

        builder.Entity<DriverBehaviorAlert>(entity =>
        {
            entity.HasIndex(e => new { e.TenantId, e.OccurredAtUtc });
            entity.HasIndex(e => new { e.TenantId, e.DriverId, e.OccurredAtUtc });
            entity.HasOne<Driver>().WithMany().HasForeignKey(e => e.DriverId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<Vehicle>().WithMany().HasForeignKey(e => e.VehicleId)
                .OnDelete(DeleteBehavior.NoAction);
            entity.HasQueryFilter(e =>
                TenantFilter.HasValue
                && e.TenantId == TenantFilter.Value);
        });

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.HasIndex(u => u.TenantId);
            entity.HasIndex(u => u.DriverId);
            entity.HasIndex(u => u.PersonId);
            entity.Property(u => u.FullName).HasMaxLength(256);
            entity.HasOne<Driver>().WithMany().HasForeignKey(u => u.DriverId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<Person>().WithMany().HasForeignKey(u => u.PersonId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
