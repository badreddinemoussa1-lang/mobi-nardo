using System.Text.Json;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MotoMobiNardo.Models;

namespace MotoMobiNardo.Data;

internal static class DealershipSeed
{
    public static void Initialize(MotoMobiDbContext database, IConfiguration configuration, bool demoMode)
    {
        if (database.Database.IsSqlite() && database.Database.GetPendingMigrations().Any()
            && database.Database.GetAppliedMigrations().Any())
            BackupBeforeMigration((SqliteConnection)database.Database.GetDbConnection());
        database.Database.Migrate();
        var profile = database.BusinessProfiles.SingleOrDefault();
        if (profile is null)
        {
            profile = configuration.GetSection("BusinessProfile").Get<BusinessProfile>() ?? new BusinessProfile();
            profile.Id = 1;
            if (demoMode) profile.Name += " · DÉMO";
            database.BusinessProfiles.Add(profile);
            database.SaveChanges();
        }

        if (!database.Motorcycles.Any())
        {
            var rows = configuration.GetSection("InitialMotorcycles").Get<List<InitialMotorcycle>>() ?? [];
            if (demoMode)
                rows.AddRange([
                    new() { Brand = "HONDA", Model = "CB125F", Year = DateTime.Today.Year - 1, Price = 14500, Stock = 1 },
                    new() { Brand = "YAMAHA", Model = "NMAX 155", Year = DateTime.Today.Year - 2, EngineCc = 155, Price = 32000, Stock = 1, Category = "Scooter" },
                    new() { Brand = "KYMCO", Model = "AGILITY 125", Year = DateTime.Today.Year - 1, Price = 20000, Stock = 3, Category = "Scooter", Condition = "Neuve" },
                    new() { Brand = "SUZUKI", Model = "ADDRESS 110", Year = DateTime.Today.Year - 3, EngineCc = 110, Price = 13500, Stock = 1, Category = "Scooter" }
                ]);
            var models = database.ModelesMoto.Include(m => m.Marque).ToList();
            var brands = database.Marques.ToList();
            foreach (var row in rows)
            {
                var brand = brands.Find(b => b.Name == row.Brand);
                if (brand is null)
                {
                    brand = new Marque { Name = row.Brand };
                    brands.Add(brand);
                }
                var model = models.Find(m => m.Name == row.Model && m.Marque == brand && m.EngineCc == row.EngineCc);
                if (model is null)
                {
                    model = new ModeleMoto { Name = row.Model, EngineCc = row.EngineCc, Marque = brand };
                    models.Add(model);
                }
                database.Motorcycles.Add(new Moto
                {
                    Modele = model, Year = row.Year, Price = row.Price, Stock = row.Stock,
                    Category = row.Category, Condition = row.Condition, Description = row.Description,
                    IsLegacyUsedLot = row.Condition == MotorcycleConditions.Used && row.Stock > 1
                });
            }
            database.SaveChanges();
            if (demoMode) SeedSales(database, profile);
        }

        var previousSales = database.Sales.Where(s => s.InvoiceSnapshotJson == null).ToList();
        if (previousSales.Count == 0) return;
        var vehicleIds = previousSales.Select(s => s.MotorcycleId).Distinct().ToArray();
        var customerIds = previousSales.Select(s => s.CustomerId).Distinct().ToArray();
        var vehicles = database.Catalog.Where(m => vehicleIds.Contains(m.Id)).ToDictionary(m => m.Id);
        var customers = database.Customers.Where(c => customerIds.Contains(c.Id)).ToDictionary(c => c.Id);
        foreach (var sale in previousSales)
            sale.InvoiceSnapshotJson = JsonSerializer.Serialize(InvoiceSnapshot.Capture(vehicles[sale.MotorcycleId], customers[sale.CustomerId], profile));
        database.SaveChanges();
    }

    private static void BackupBeforeMigration(SqliteConnection source)
    {
        var path = Path.GetFullPath(source.DataSource) + $".{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid():N}.bak";
        var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        using (new FileStream(path, options)) { }
        using var backup = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        source.Open();
        try
        {
            backup.Open();
            source.BackupDatabase(backup);
        }
        finally { source.Close(); }
    }

    private static void SeedSales(MotoMobiDbContext database, BusinessProfile profile)
    {
        var customers = new Client[]
        {
            new() { FullName = "DÉMO · Salma Exemple", Phone = "+212600000101", Email = "salma@example.test", Address = "Bouskoura · donnée fictive" },
            new() { FullName = "DÉMO · Yassine Exemple", Phone = "+212600000102", Email = "yassine@example.test", Address = "Casablanca · donnée fictive" }
        };
        database.Customers.AddRange(customers);
        database.SaveChanges();
        var motorcycles = database.Catalog.Where(m => m.Modele!.Marque!.Name == "KYMCO" || m.Modele.Marque.Name == "YAMAHA").ToList();
        foreach (var (name, customer, daysAgo) in new[] { ("AGILITY 125", customers[0], 38), ("NMAX 155", customers[1], 11) })
        {
            var motorcycle = motorcycles.Single(m => m.Model == name);
            if (!motorcycle.TrySell(1)) continue;
            database.Sales.Add(new Vente
            {
                MotorcycleId = motorcycle.Id, CustomerId = customer.Id, Channel = SalesChannels.Showroom,
                Quantity = 1, UnitPrice = motorcycle.Price, SoldAt = DateTime.Today.AddDays(-daysAgo),
                InvoiceSnapshotJson = JsonSerializer.Serialize(InvoiceSnapshot.Capture(motorcycle, customer, profile))
            });
        }
        database.CustomerInquiries.Add(new DemandeClient
        {
            Name = "DÉMO · Amine Prospect", Phone = "+212600000111", ConsentToContact = true,
            Type = CustomerInquiryTypes.Availability, Message = "Donnée fictive pour montrer une demande sans moto."
        });
        database.SaveChanges();
    }

    private sealed class InitialMotorcycle
    {
        public string Brand { get; set; } = "";
        public string Model { get; set; } = "";
        public int Year { get; set; }
        public int EngineCc { get; set; } = 125;
        public decimal Price { get; set; }
        public int Stock { get; set; }
        public string Category { get; set; } = MotorcycleCategories.Motorcycle;
        public string Condition { get; set; } = MotorcycleConditions.Used;
        public string Description { get; set; } = "";
    }
}
