using FleetManagement.Application.Security;
using FleetManagement.Domain.Entities;
using FleetManagement.Domain.Enums;
using FleetManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FleetManagement.Infrastructure.Persistence;

/// <summary>
/// Idempotent demo dataset for tenant slug <c>jawwal</c> (Jawwal field operations sample).
/// </summary>
public static class JawwalDemoSeeder
{
    public const string TenantSlug = "jawwal";

    public static async Task SeedIfEnabledAsync(IServiceProvider services, IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        var enabled = configuration.GetValue("Seed:JawwalDemo:Enabled", true);
        if (!enabled)
            return;

        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<FleetDbContext>();
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();

        Tenant tenant;
        if (await db.Tenants.AnyAsync(t => t.Slug == TenantSlug, cancellationToken))
        {
            tenant = await db.Tenants.FirstAsync(t => t.Slug == TenantSlug, cancellationToken);
            var hasFleetData = await db.Vehicles.IgnoreQueryFilters()
                    .AnyAsync(v => v.TenantId == tenant.Id, cancellationToken)
                || await db.Drivers.IgnoreQueryFilters()
                    .AnyAsync(d => d.TenantId == tenant.Id, cancellationToken);
            if (hasFleetData)
                return;
        }
        else
        {
            tenant = new Tenant
            {
                Id = Guid.NewGuid(),
                Name = "شركة جوال — أسطول الميدان",
                Slug = TenantSlug,
                ContactEmail = "fleet@jawwal.demo",
                SubscriptionPlan = SubscriptionPlan.Enterprise,
                IsActive = true,
                CurrencyCode = "ILS",
                CurrencySymbol = "₪",
                SettingsJson = """{"demo":true,"region":"PS","features":{"ptt":"planned","geofencing":"planned"}}""",
                CreatedAtUtc = DateTime.UtcNow.AddMonths(-14),
            };
            db.Tenants.Add(tenant);
        }

        var insArabiaId = Guid.NewGuid();
        var insTrustId = Guid.NewGuid();
        db.TenantInsuranceCompanies.AddRange(
            new TenantInsuranceCompany
            {
                Id = insArabiaId,
                TenantId = tenant.Id,
                Name = "العربية للتأمين",
                IsActive = true,
                SortOrder = 1,
                CreatedAtUtc = DateTime.UtcNow,
            },
            new TenantInsuranceCompany
            {
                Id = insTrustId,
                TenantId = tenant.Id,
                Name = "التأمين الوطنية",
                IsActive = true,
                SortOrder = 2,
                CreatedAtUtc = DateTime.UtcNow,
            });

        var adminEmail = configuration["Seed:JawwalDemo:AdminEmail"] ?? "fleet.admin@jawwal.demo";
        var adminPassword = configuration["Seed:JawwalDemo:AdminPassword"] ?? "JawwalDemo123!";

        var now = DateTime.UtcNow;
        var personRows = new[]
        {
            new Person
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, FirstName = "محمود", LastName = "نصر",
                Phone = "+970599111001", Email = "m.nasser@jawwal.demo",
                Kind = PersonKind.FieldWorker, IsActive = true, CreatedAtUtc = DateTime.UtcNow.AddYears(-2),
            },
            new Person
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, FirstName = "ليان", LastName = "عمر",
                Phone = "+970599111002", Email = "l.omar@jawwal.demo",
                Kind = PersonKind.FieldWorker, IsActive = true, CreatedAtUtc = DateTime.UtcNow.AddMonths(-18),
            },
            new Person
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, FirstName = "عدي", LastName = "الخالدي",
                Phone = "+970599111003", Email = "a.khalidi@jawwal.demo",
                Kind = PersonKind.FieldWorker, IsActive = true, CreatedAtUtc = DateTime.UtcNow.AddMonths(-30),
            },
            new Person
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, FirstName = "سارة", LastName = "حسين",
                Phone = "+970599111004", Email = "s.hussein@jawwal.demo",
                Kind = PersonKind.FieldWorker, IsActive = true, CreatedAtUtc = DateTime.UtcNow.AddMonths(-8),
            },
            new Person
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, FirstName = "كريم", LastName = "فتحي",
                Phone = "+970599111005", Email = "k.fathy@jawwal.demo",
                Kind = PersonKind.FieldWorker, IsActive = true, CreatedAtUtc = DateTime.UtcNow.AddYears(-4),
            },
        };
        db.Persons.AddRange(personRows);

        Person P(int i) => personRows[i];

        var driverEntities = new[]
        {
            new Driver
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, PersonId = P(0).Id,
                FirstName = P(0).FirstName, LastName = P(0).LastName, Phone = P(0).Phone, Email = P(0).Email,
                NationalId = "400123456",
                LicenseNumber = "PS-440992", LicenseExpiryUtc = DateTime.UtcNow.AddMonths(8),
                LicenseClassListItemId = SystemLookupSeedIds.LicCE,
                PermittedVehicleClassListItemId = SystemLookupSeedIds.LicCE,
                IsActive = true,
                SafetyScore = 87.5m, StarRating = 4.6m, ViolationCount = 1,
                CreatedAtUtc = P(0).CreatedAtUtc,
            },
            new Driver
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, PersonId = P(1).Id,
                FirstName = P(1).FirstName, LastName = P(1).LastName, Phone = P(1).Phone, Email = P(1).Email,
                NationalId = "401234567",
                LicenseNumber = "PS-551003", LicenseExpiryUtc = DateTime.UtcNow.AddMonths(3),
                LicenseClassListItemId = SystemLookupSeedIds.LicC,
                PermittedVehicleClassListItemId = SystemLookupSeedIds.LicC,
                IsActive = true,
                SafetyScore = 92.0m, StarRating = 4.8m, ViolationCount = 0,
                CreatedAtUtc = P(1).CreatedAtUtc,
            },
            new Driver
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, PersonId = P(2).Id,
                FirstName = P(2).FirstName, LastName = P(2).LastName, Phone = P(2).Phone, Email = P(2).Email,
                NationalId = "402345678",
                LicenseNumber = "PS-662114", LicenseExpiryUtc = DateTime.UtcNow.AddDays(45),
                LicenseClassListItemId = SystemLookupSeedIds.LicC,
                PermittedVehicleClassListItemId = SystemLookupSeedIds.LicCE,
                IsActive = true,
                SafetyScore = 74.2m, StarRating = 4.1m, ViolationCount = 4,
                CreatedAtUtc = P(2).CreatedAtUtc,
            },
            new Driver
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, PersonId = P(3).Id,
                FirstName = P(3).FirstName, LastName = P(3).LastName, Phone = P(3).Phone, Email = P(3).Email,
                NationalId = "403456789",
                LicenseNumber = "PS-773225", LicenseExpiryUtc = DateTime.UtcNow.AddMonths(11),
                LicenseClassListItemId = SystemLookupSeedIds.LicD,
                PermittedVehicleClassListItemId = SystemLookupSeedIds.LicD,
                IsActive = true,
                SafetyScore = 88.9m, StarRating = 4.7m, ViolationCount = 0,
                CreatedAtUtc = P(3).CreatedAtUtc,
            },
            new Driver
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, PersonId = P(4).Id,
                FirstName = P(4).FirstName, LastName = P(4).LastName, Phone = P(4).Phone, Email = P(4).Email,
                NationalId = "404567890",
                LicenseNumber = "PS-884336", LicenseExpiryUtc = DateTime.UtcNow.AddMonths(-2),
                LicenseClassListItemId = SystemLookupSeedIds.LicB,
                PermittedVehicleClassListItemId = SystemLookupSeedIds.LicC1,
                IsActive = true,
                SafetyScore = 68.0m, StarRating = 3.6m, ViolationCount = 6,
                CreatedAtUtc = P(4).CreatedAtUtc,
            },
        };
        db.Drivers.AddRange(driverEntities);

        var vehicles = new[]
        {
            NewVehicle(tenant.Id, driverEntities[0].Id, "JW-5001", "Mercedes", "Sprinter", 2022,
                SystemLookupSeedIds.ColorWhite, SystemLookupSeedIds.MakeMercedes, SystemLookupSeedIds.ModelSprinter,
                SystemLookupSeedIds.FuelDiesel, SystemLookupSeedIds.BodyVan, insArabiaId,
                31.9038, 35.2034, VehicleLiveState.Active, 42, 48200, 50000, now.AddMinutes(-2),
                telematicsImei: "356307042441013"),
            NewVehicle(tenant.Id, driverEntities[1].Id, "JW-5002", "Toyota", "Hiace", 2021,
                SystemLookupSeedIds.ColorSilver, SystemLookupSeedIds.MakeToyota, SystemLookupSeedIds.ModelHiace,
                SystemLookupSeedIds.FuelDiesel, SystemLookupSeedIds.BodyVan, insArabiaId,
                31.9522, 35.2332, VehicleLiveState.Idle, 0, 38900, 40000, now.AddMinutes(-8)),
            NewVehicle(tenant.Id, driverEntities[2].Id, "JW-5003", "Nissan", "Urvan", 2020,
                SystemLookupSeedIds.ColorWhite, SystemLookupSeedIds.MakeNissan, SystemLookupSeedIds.ModelUrvan,
                SystemLookupSeedIds.FuelDiesel, SystemLookupSeedIds.BodyVan, insTrustId,
                31.8561, 35.1706, VehicleLiveState.Active, 55, 51200, 50000, now.AddMinutes(-1)),
            NewVehicle(tenant.Id, driverEntities[3].Id, "JW-5004", "Peugeot", "Boxer", 2019,
                SystemLookupSeedIds.ColorBlack, SystemLookupSeedIds.MakePeugeot, SystemLookupSeedIds.ModelBoxer,
                SystemLookupSeedIds.FuelDiesel, SystemLookupSeedIds.BodyVan, insArabiaId,
                31.7683, 35.2289, VehicleLiveState.Offline, null, 60400, 61000, now.AddHours(-6)),
            NewVehicle(tenant.Id, null, "JW-5005", "Ford", "Transit", 2023,
                SystemLookupSeedIds.ColorWhite, SystemLookupSeedIds.MakeFord, SystemLookupSeedIds.ModelTransit,
                SystemLookupSeedIds.FuelDiesel, SystemLookupSeedIds.BodyVan, insTrustId,
                31.8859, 35.1914, VehicleLiveState.Active, 38, 12100, 15000, now.AddMinutes(-4)),
            NewVehicle(tenant.Id, driverEntities[4].Id, "JW-5006", "Iveco", "Daily", 2018,
                SystemLookupSeedIds.ColorSilver, SystemLookupSeedIds.MakeIveco, SystemLookupSeedIds.ModelDaily,
                SystemLookupSeedIds.FuelDiesel, SystemLookupSeedIds.BodyVan, insArabiaId,
                32.2211, 35.2544, VehicleLiveState.Idle, 0, 97300, 100000, now.AddMinutes(-25)),
        };
        db.Vehicles.AddRange(vehicles);

        db.FleetJobs.AddRange(
            new FleetJob
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, Title = "توصيل معدات — رام الله",
                Description = "مهمة VIP، تتبع ETA", VehicleId = vehicles[0].Id, DriverId = driverEntities[0].Id,
                Status = FleetJobStatus.InProgress, ScheduledAtUtc = now.AddHours(-1),
                CreatedAtUtc = now.AddHours(-3),
            },
            new FleetJob
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, Title = "زيارة موقع أبراج GSM",
                VehicleId = vehicles[2].Id, DriverId = driverEntities[2].Id,
                Status = FleetJobStatus.Pending, ScheduledAtUtc = now.AddHours(2),
                CreatedAtUtc = now.AddDays(-1),
            },
            new FleetJob
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, Title = "إرجاع مركبة صيانة", VehicleId = vehicles[3].Id,
                Status = FleetJobStatus.Completed, ScheduledAtUtc = now.AddDays(-2),
                CompletedAtUtc = now.AddDays(-2).AddHours(3),
                CreatedAtUtc = now.AddDays(-5),
            });

        db.MaintenanceJobs.AddRange(
            new MaintenanceJob
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, VehicleId = vehicles[2].Id,
                Title = "تغيير زيت — تنبيه تجاوز 5000 كم", Type = MaintenanceType.Preventive,
                OdometerKm = 51200, Status = MaintenanceJobStatus.Scheduled,
                ScheduledAtUtc = now.AddDays(1), Notes = "تجاوز عتبة الصيانة الدورية", CreatedAtUtc = now.AddDays(-3),
            },
            new MaintenanceJob
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, VehicleId = vehicles[0].Id,
                Title = "استبدال إطارات", Type = MaintenanceType.Corrective,
                Status = MaintenanceJobStatus.InProgress, ScheduledAtUtc = now.AddDays(2), CreatedAtUtc = now.AddDays(-1),
            });

        db.FuelLogs.AddRange(
            new FuelLog
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, VehicleId = vehicles[0].Id, Liters = 62, Cost = 285,
                OdometerKm = 48120, FilledAtUtc = now.AddDays(-2), StationName = "محطة رام الله",
            },
            new FuelLog
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, VehicleId = vehicles[0].Id, Liters = 58, Cost = 270,
                OdometerKm = 47910, FilledAtUtc = now.AddDays(-9), StationName = "محطة البيرة",
            },
            new FuelLog
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, VehicleId = vehicles[2].Id, Liters = 48, Cost = 220,
                OdometerKm = 51050, FilledAtUtc = now.AddDays(-1), StationName = "طولكرم",
            },
            new FuelLog
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, VehicleId = vehicles[4].Id, Liters = 55, Cost = 250,
                OdometerKm = 12020, FilledAtUtc = now.AddDays(-4), StationName = "نابلس",
            });

        db.Incidents.AddRange(
            new Incident
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, VehicleId = vehicles[1].Id, DriverId = driverEntities[1].Id,
                Title = "احتكاك خفيف — موقف", Description = "إصلاح في الورشة، بلا إصابات", Severity = IncidentSeverity.Low,
                OccurredAtUtc = now.AddDays(-12), CreatedAtUtc = now.AddDays(-12),
            },
            new Incident
            {
                Id = Guid.NewGuid(), TenantId = tenant.Id, VehicleId = null, DriverId = driverEntities[4].Id,
                Title = "مخالفة سرعة", Description = "تحذير سلوك قيادة", Severity = IncidentSeverity.Medium,
                OccurredAtUtc = now.AddDays(-5), CreatedAtUtc = now.AddDays(-5),
            });

        await db.SaveChangesAsync(cancellationToken);

        var v0 = vehicles[0];
        for (var i = 0; i < 36; i++)
        {
            var t = now.AddHours(-6).AddMinutes(i * 10);
            var lat = v0.LastLatitude!.Value + i * 0.0008;
            var lng = v0.LastLongitude!.Value + i * 0.0003;
            db.VehicleGpsTrackPoints.Add(new VehicleGpsTrackPoint
            {
                Id = Guid.NewGuid(),
                TenantId = tenant.Id,
                VehicleId = v0.Id,
                Latitude = lat,
                Longitude = lng,
                RecordedAtUtc = t,
                SpeedKph = i % 5 == 0 ? 0 : 40 + i % 20,
            });
        }

        await db.SaveChangesAsync(cancellationToken);

        var admin = await users.FindByEmailAsync(adminEmail);
        if (admin == null)
        {
            admin = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                FullName = "مسؤول أسطول جوال",
                TenantId = tenant.Id,
            };
            var r = await users.CreateAsync(admin, adminPassword);
            if (r.Succeeded)
                await users.AddToRoleAsync(admin, AppRoles.TenantAdmin);
        }
        else if (admin.TenantId != tenant.Id)
        {
            var alt = adminEmail.Insert(adminEmail.IndexOf('@'), "+" + tenant.Id.ToString("N")[..6]);
            admin = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = alt,
                Email = alt,
                EmailConfirmed = true,
                FullName = "مسؤول أسطول جوال",
                TenantId = tenant.Id,
            };
            if ((await users.CreateAsync(admin, adminPassword)).Succeeded)
                await users.AddToRoleAsync(admin, AppRoles.TenantAdmin);
        }
    }

    /// <summary>
    /// Ensures a <see cref="AppRoles.TenantMember"/> login exists for the Jawwal demo tenant (driver mobile app).
    /// Runs on every startup when Jawwal demo seeding is enabled, even if fleet data was already imported.
    /// </summary>
    public static async Task EnsureDriverMemberLoginAsync(
        IServiceProvider services,
        IConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        var enabled = configuration.GetValue("Seed:JawwalDemo:Enabled", true);
        if (!enabled)
            return;

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var tenant = await db.Tenants.AsNoTracking()
            .FirstOrDefaultAsync(t => t.Slug == TenantSlug, cancellationToken);
        if (tenant == null)
            return;

        var matchEmail = configuration["Seed:JawwalDemo:DriverMemberMatchDriverEmail"];
        var linkDriver = !string.IsNullOrWhiteSpace(matchEmail)
            ? await db.Drivers.AsNoTracking().IgnoreQueryFilters()
                .FirstOrDefaultAsync(
                    d => d.TenantId == tenant.Id && d.Email == matchEmail.Trim(),
                    cancellationToken)
            : null;
        linkDriver ??= await db.Drivers.AsNoTracking().IgnoreQueryFilters()
            .Where(d => d.TenantId == tenant.Id)
            .OrderBy(d => d.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (linkDriver == null)
            return;

        var driverEmail = configuration["Seed:JawwalDemo:DriverMemberEmail"] ?? "driver@jawwal.demo";
        var driverPassword = configuration["Seed:JawwalDemo:DriverMemberPassword"] ?? "DriverDemo123!";

        var user = await userManager.FindByEmailAsync(driverEmail);
        if (user == null)
        {
            user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = driverEmail,
                Email = driverEmail,
                EmailConfirmed = true,
                FullName = "سائق تجريبي — جوال (ROCAB Driver)",
                TenantId = tenant.Id,
                DriverId = linkDriver.Id,
            };
            var created = await userManager.CreateAsync(user, driverPassword);
            if (!created.Succeeded)
                return;
            await userManager.AddToRoleAsync(user, AppRoles.TenantMember);
            return;
        }

        if (user.TenantId != tenant.Id)
            return;

        if (!await userManager.IsInRoleAsync(user, AppRoles.TenantMember))
            await userManager.AddToRoleAsync(user, AppRoles.TenantMember);

        if (user.DriverId != linkDriver.Id)
        {
            user.DriverId = linkDriver.Id;
            await userManager.UpdateAsync(user);
        }
    }

    private static Vehicle NewVehicle(
        Guid tenantId,
        Guid? driverId,
        string plate,
        string make,
        string model,
        int year,
        Guid colorListId,
        Guid makeListId,
        Guid modelListId,
        Guid fuelListId,
        Guid bodyListId,
        Guid insuranceCoId,
        double lat,
        double lng,
        VehicleLiveState live,
        int? speed,
        int odometer,
        int? nextMaint,
        DateTime gpsUtc,
        string? telematicsImei = null)
    {
        var vinKey = plate.Replace("-", "", StringComparison.Ordinal);
        return new Vehicle
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            PlateNumber = plate,
            Make = make,
            Model = model,
            Year = year,
            Vin = $"VINJW{vinKey}{year % 100:D2}",
            Status = VehicleStatus.Active,
            OdometerKm = odometer,
            AssignedDriverId = driverId,
            ColorListItemId = colorListId,
            ManufacturerListItemId = makeListId,
            VehicleModelListItemId = modelListId,
            FuelTypeListItemId = fuelListId,
            BodyStyleListItemId = bodyListId,
            TenantInsuranceCompanyId = insuranceCoId,
            Color = "أبيض",
            BodyStyle = BodyStyle.Van,
            FuelType = FuelType.Diesel,
            Transmission = TransmissionType.Automatic,
            EngineDisplacementCc = 2200,
            EnginePowerHp = 150,
            SeatingCapacity = 14,
            RegistrationExpiryUtc = DateTime.UtcNow.AddMonths(6),
            InsuranceCompany = "العربية للتأمين",
            InsurancePolicyNumber = $"INS-{plate}",
            InsuranceExpiryUtc = DateTime.UtcNow.AddMonths(4),
            LastLatitude = lat,
            LastLongitude = lng,
            LastGpsAtUtc = gpsUtc,
            LiveState = live,
            LastSpeedKph = speed,
            NextMaintenanceDueOdometerKm = nextMaint,
            TechnicalInspectionExpiryUtc = DateTime.UtcNow.AddMonths(8),
            PhotoUrl = "https://picsum.photos/seed/" + Uri.EscapeDataString(plate) + "/600/400",
            AdditionalSpecifications = "بيانات تجريبية — تكامل GPS لاحقاً",
            CreatedAtUtc = DateTime.UtcNow.AddMonths(-20),
            TelematicsImei = telematicsImei,
        };
    }
}
