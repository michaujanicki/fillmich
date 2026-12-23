using FillmichAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace FillmichAPI.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>()
            .HasIndex(user => user.Email)
            .IsUnique();

        modelBuilder.Entity<Product>()
            .HasIndex(product => new { product.RetailName, product.ActiveIngredient })
            .IsUnique()
            .HasDatabaseName("UX_Products_RetailName_ActiveIngredient");
        
        modelBuilder.Entity<Package>().HasIndex(package => new { package.ProductId, package.SerialNumber, package.LotNumber, package.OwnerId })
            .IsUnique();
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<Package> Packages => Set<Package>();
    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();


}
