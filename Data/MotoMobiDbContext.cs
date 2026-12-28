using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using MotoMobiNardo.Models;

namespace MotoMobiNardo.Data;

public class MotoMobiDbContext(DbContextOptions options) : IdentityDbContext<Utilisateur>(options), IDataProtectionKeyContext
{
    public DbSet<Moto> Motorcycles => Set<Moto>();
    public DbSet<Client> Customers => Set<Client>();
    public DbSet<Vente> Sales => Set<Vente>();
    public DbSet<Marque> Marques => Set<Marque>();
    public DbSet<ModeleMoto> ModelesMoto => Set<ModeleMoto>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<DemandeClient> CustomerInquiries => Set<DemandeClient>();
    public DbSet<BusinessProfile> BusinessProfiles => Set<BusinessProfile>();
    public DbSet<MotorcyclePhoto> MotorcyclePhotos => Set<MotorcyclePhoto>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    public IQueryable<Moto> Catalog => Motorcycles.Include(m => m.Modele).ThenInclude(m => m!.Marque);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Utilisateur>().HasDiscriminator<string>("AccountType")
            .HasValue<Administrateur>(AccountRoles.Admin)
            .HasValue<CompteClient>(AccountRoles.Customer);
        modelBuilder.Entity<Utilisateur>().ToTable("AspNetUsers", table =>
            table.HasCheckConstraint("CK_AspNetUsers_Client", "\"AccountType\" <> 'CompteClient' OR \"ClientId\" IS NOT NULL"));
        modelBuilder.Entity<Utilisateur>().Property(u => u.IsActive).HasDefaultValue(true);
        modelBuilder.Entity<CompteClient>().HasOne(c => c.Client).WithOne(c => c.Account)
            .HasForeignKey<CompteClient>(c => c.ClientId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Marque>().HasIndex(b => b.Name).IsUnique();
        modelBuilder.Entity<ModeleMoto>().HasIndex(m => new { m.MarqueId, m.Name, m.EngineCc }).IsUnique();
        modelBuilder.Entity<ModeleMoto>().HasOne(m => m.Marque).WithMany()
            .HasForeignKey(m => m.MarqueId).OnDelete(DeleteBehavior.Restrict);

        var motorcycle = modelBuilder.Entity<Moto>();
        motorcycle.ToTable("Motorcycles", t =>
        {
            t.HasCheckConstraint("CK_Motorcycles_Stock", "\"Stock\" >= 0");
            t.HasCheckConstraint("CK_Motorcycles_UsedStock", "\"Condition\" <> 'Occasion' OR \"IsLegacyUsedLot\" OR \"Stock\" <= 1");
        });
        motorcycle.Property(m => m.Revision).IsConcurrencyToken();
        // Keep the original catalog columns available for pre-upgrade data recovery.
        motorcycle.Property<string>("LegacyBrand").HasColumnName("Brand").HasMaxLength(60).HasDefaultValue("").IsRequired();
        motorcycle.Property<string>("LegacyModel").HasColumnName("Model").HasMaxLength(80).HasDefaultValue("").IsRequired();
        motorcycle.Property<int>("LegacyEngineCc").HasColumnName("EngineCc").HasDefaultValue(125);
        motorcycle.HasOne(m => m.Modele).WithMany().HasForeignKey(m => m.ModeleMotoId).OnDelete(DeleteBehavior.Restrict);
        motorcycle.HasOne(m => m.Photo).WithOne().HasForeignKey<MotorcyclePhoto>(p => p.MotorcycleId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<MotorcyclePhoto>().HasKey(p => p.MotorcycleId);

        var customer = modelBuilder.Entity<Client>();
        customer.Property(c => c.Phone).Metadata.SetMaxLength(null);
        customer.Property(c => c.Email).Metadata.SetMaxLength(null);
        customer.HasIndex(c => c.Phone);
        customer.HasIndex(c => c.HistoryCodeHash).IsUnique();
        customer.Property(c => c.Revision).IsConcurrencyToken();
        customer.HasOne<Client>().WithMany().HasForeignKey(c => c.MergedIntoClientId).OnDelete(DeleteBehavior.Restrict);

        var sale = modelBuilder.Entity<Vente>();
        sale.HasIndex(s => s.SubmissionId).IsUnique();
        sale.Property(s => s.UnitPrice).HasPrecision(12, 2);
        sale.Property(s => s.Discount).HasPrecision(12, 2);
        // A sale date is a business calendar date stored in the existing timestamp column.
        sale.Property(s => s.SoldAt).HasConversion(value => DateTime.SpecifyKind(value, DateTimeKind.Utc), value => value);
        sale.Property(s => s.IsCancelled).IsConcurrencyToken();
        sale.Property(s => s.Channel).HasMaxLength(32).HasDefaultValue(SalesChannels.Unspecified);
        sale.HasOne<Moto>().WithMany().HasForeignKey(s => s.MotorcycleId).OnDelete(DeleteBehavior.Restrict);
        sale.HasOne<Client>().WithMany().HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);

        var inquiry = modelBuilder.Entity<DemandeClient>();
        inquiry.HasIndex(i => new { i.Status, i.CreatedAtUtc });
        inquiry.HasIndex(i => i.Phone);
        inquiry.Property(i => i.Revision).IsConcurrencyToken();
        inquiry.HasOne<Moto>().WithMany().HasForeignKey(i => i.MotorcycleId).OnDelete(DeleteBehavior.SetNull);
        inquiry.HasOne<Client>().WithMany().HasForeignKey(i => i.ClientId).OnDelete(DeleteBehavior.Restrict);

        var favorite = modelBuilder.Entity<Favorite>();
        favorite.HasKey(f => new { f.AccountId, f.MotorcycleId });
        favorite.HasOne<CompteClient>().WithMany().HasForeignKey(f => f.AccountId);
        favorite.HasOne(f => f.Motorcycle).WithMany().HasForeignKey(f => f.MotorcycleId);
        var profile = modelBuilder.Entity<BusinessProfile>();
        profile.HasIndex(p => p.Id);
        profile.Property<string>("LegacyLiveCatalogUrl").HasColumnName("LiveCatalogUrl").HasMaxLength(500);
        profile.Property<string>("LegacyOfficialWebsiteUrl").HasColumnName("OfficialWebsiteUrl").HasMaxLength(500);
    }
}
