using FleetManagement.Domain.Entities;
using FleetManagement.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FleetManagement.Infrastructure.Persistence;

/// <summary>Stable GUIDs for core reference rows (avoid cross-env FK breaks in demo seed).</summary>
public static class SystemLookupSeedIds
{
    public static readonly Guid ColorWhite = new("c1111111-1111-1111-1111-111111111101");
    public static readonly Guid ColorSilver = new("c1111111-1111-1111-1111-111111111102");
    public static readonly Guid ColorBlack = new("c1111111-1111-1111-1111-111111111103");

    public static readonly Guid MakeMercedes = new("a2222222-2222-2222-2222-222222222201");
    public static readonly Guid MakeToyota = new("a2222222-2222-2222-2222-222222222202");
    public static readonly Guid MakeNissan = new("a2222222-2222-2222-2222-222222222203");
    public static readonly Guid MakePeugeot = new("a2222222-2222-2222-2222-222222222204");
    public static readonly Guid MakeFord = new("a2222222-2222-2222-2222-222222222205");
    public static readonly Guid MakeIveco = new("a2222222-2222-2222-2222-222222222206");

    public static readonly Guid ModelSprinter = new("b3333333-3333-3333-3333-333333333301");
    public static readonly Guid ModelHiace = new("b3333333-3333-3333-3333-333333333302");
    public static readonly Guid ModelUrvan = new("b3333333-3333-3333-3333-333333333303");
    public static readonly Guid ModelBoxer = new("b3333333-3333-3333-3333-333333333304");
    public static readonly Guid ModelTransit = new("b3333333-3333-3333-3333-333333333305");
    public static readonly Guid ModelDaily = new("b3333333-3333-3333-3333-333333333306");

    public static readonly Guid FuelDiesel = new("f4444444-4444-4444-4444-444444444401");
    public static readonly Guid FuelPetrol = new("f4444444-4444-4444-4444-444444444402");
    public static readonly Guid FuelElectric = new("f4444444-4444-4444-4444-444444444403");

    public static readonly Guid BodyVan = new("b5555555-5555-5555-5555-555555555501");
    public static readonly Guid BodyTruck = new("b5555555-5555-5555-5555-555555555502");
    public static readonly Guid BodySedan = new("b5555555-5555-5555-5555-555555555503");

    public static readonly Guid LicB = new("d6666666-6666-6666-6666-666666666601");
    public static readonly Guid LicC = new("d6666666-6666-6666-6666-666666666602");
    public static readonly Guid LicC1 = new("d6666666-6666-6666-6666-666666666603");
    public static readonly Guid LicD = new("d6666666-6666-6666-6666-666666666604");
    public static readonly Guid LicCE = new("d6666666-6666-6666-6666-666666666605");

    /// <summary>Deterministic id for model year rows (first int group = year).</summary>
    public static Guid YearId(int year) => new(year, 0x4d59, 0x7246, 0x19, 0x72, 0, 0, 0, 0, 0, 0);

    private static int Sort(SystemListCategory cat, int i) => (int)cat * 10_000 + i;

    public static async Task EnsureSeedAsync(FleetDbContext db, CancellationToken cancellationToken = default)
    {
        if (await db.SystemListItems.AnyAsync(cancellationToken))
            return;

        var items = new List<SystemListItem>
        {
            new() { Id = ColorWhite, Category = SystemListCategory.VehicleColor, Code = "COLOR-WHITE", Name = "أبيض", NameEn = "White", SortOrder = Sort(SystemListCategory.VehicleColor, 1) },
            new() { Id = ColorSilver, Category = SystemListCategory.VehicleColor, Code = "COLOR-SILVER", Name = "فضي", NameEn = "Silver", SortOrder = Sort(SystemListCategory.VehicleColor, 2) },
            new() { Id = ColorBlack, Category = SystemListCategory.VehicleColor, Code = "COLOR-BLACK", Name = "أسود", NameEn = "Black", SortOrder = Sort(SystemListCategory.VehicleColor, 3) },

            new() { Id = MakeMercedes, Category = SystemListCategory.Manufacturer, Code = "MAKE-MERCEDES", Name = "مرسيدس", NameEn = "Mercedes-Benz", SortOrder = Sort(SystemListCategory.Manufacturer, 1) },
            new() { Id = MakeToyota, Category = SystemListCategory.Manufacturer, Code = "MAKE-TOYOTA", Name = "تويوتا", NameEn = "Toyota", SortOrder = Sort(SystemListCategory.Manufacturer, 2) },
            new() { Id = MakeNissan, Category = SystemListCategory.Manufacturer, Code = "MAKE-NISSAN", Name = "نيسان", NameEn = "Nissan", SortOrder = Sort(SystemListCategory.Manufacturer, 3) },
            new() { Id = MakePeugeot, Category = SystemListCategory.Manufacturer, Code = "MAKE-PEUGEOT", Name = "بيجو", NameEn = "Peugeot", SortOrder = Sort(SystemListCategory.Manufacturer, 4) },
            new() { Id = MakeFord, Category = SystemListCategory.Manufacturer, Code = "MAKE-FORD", Name = "فورد", NameEn = "Ford", SortOrder = Sort(SystemListCategory.Manufacturer, 5) },
            new() { Id = MakeIveco, Category = SystemListCategory.Manufacturer, Code = "MAKE-IVECO", Name = "إيفيكو", NameEn = "Iveco", SortOrder = Sort(SystemListCategory.Manufacturer, 6) },

            new() { Id = ModelSprinter, Category = SystemListCategory.VehicleModel, ParentId = MakeMercedes, Code = "MODEL-SPRINTER", Name = "سبرينتر", NameEn = "Sprinter", SortOrder = 1 },
            new() { Id = ModelHiace, Category = SystemListCategory.VehicleModel, ParentId = MakeToyota, Code = "MODEL-HIACE", Name = "هايس", NameEn = "Hiace", SortOrder = 2 },
            new() { Id = ModelUrvan, Category = SystemListCategory.VehicleModel, ParentId = MakeNissan, Code = "MODEL-URVAN", Name = "أورفان", NameEn = "Urvan", SortOrder = 3 },
            new() { Id = ModelBoxer, Category = SystemListCategory.VehicleModel, ParentId = MakePeugeot, Code = "MODEL-BOXER", Name = "بوكسير", NameEn = "Boxer", SortOrder = 4 },
            new() { Id = ModelTransit, Category = SystemListCategory.VehicleModel, ParentId = MakeFord, Code = "MODEL-TRANSIT", Name = "ترانزيت", NameEn = "Transit", SortOrder = 5 },
            new() { Id = ModelDaily, Category = SystemListCategory.VehicleModel, ParentId = MakeIveco, Code = "MODEL-DAILY", Name = "ديلي", NameEn = "Daily", SortOrder = 6 },

            new() { Id = FuelDiesel, Category = SystemListCategory.FuelType, Code = "FUEL-DIESEL", Name = "ديزل", NameEn = "Diesel", SortOrder = 1 },
            new() { Id = FuelPetrol, Category = SystemListCategory.FuelType, Code = "FUEL-PETROL", Name = "بنزين", NameEn = "Petrol", SortOrder = 2 },
            new() { Id = FuelElectric, Category = SystemListCategory.FuelType, Code = "FUEL-ELECTRIC", Name = "كهربائي", NameEn = "Electric", SortOrder = 3 },

            new() { Id = BodyVan, Category = SystemListCategory.BodyStyle, Code = "BODY-VAN", Name = "فان", NameEn = "Van", SortOrder = 1 },
            new() { Id = BodyTruck, Category = SystemListCategory.BodyStyle, Code = "BODY-TRUCK", Name = "شاحنة", NameEn = "Truck", SortOrder = 2 },
            new() { Id = BodySedan, Category = SystemListCategory.BodyStyle, Code = "BODY-SEDAN", Name = "سيدان", NameEn = "Sedan", SortOrder = 3 },

            new() { Id = LicB, Category = SystemListCategory.DriverLicenseClass, Code = "LIC-B", Name = "رخصة خصوصي (B)", NameEn = "Class B", SortOrder = 1 },
            new() { Id = LicC, Category = SystemListCategory.DriverLicenseClass, Code = "LIC-C", Name = "رخصة شاحنة (C)", NameEn = "Class C", SortOrder = 2 },
            new() { Id = LicC1, Category = SystemListCategory.DriverLicenseClass, Code = "LIC-C1", Name = "رخصة شاحنة متوسطة (C1)", NameEn = "Class C1", SortOrder = 3 },
            new() { Id = LicD, Category = SystemListCategory.DriverLicenseClass, Code = "LIC-D", Name = "رخصة حافلة (D)", NameEn = "Class D", SortOrder = 4 },
            new() { Id = LicCE, Category = SystemListCategory.DriverLicenseClass, Code = "LIC-CE", Name = "رخصة مركبة ثقيلة مع مقطورة", NameEn = "Class CE", SortOrder = 5 },
        };

        for (var year = 2015; year <= 2026; year++)
        {
            items.Add(new SystemListItem
            {
                Id = YearId(year),
                Category = SystemListCategory.ModelYear,
                Code = $"YEAR-{year}",
                Name = year.ToString(),
                NameEn = year.ToString(),
                YearValue = year,
                SortOrder = year,
            });
        }

        db.SystemListItems.AddRange(items);
        await db.SaveChangesAsync(cancellationToken);
    }
}
