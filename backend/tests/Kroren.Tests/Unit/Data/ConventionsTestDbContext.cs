using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Tests.Unit.Data;

/// <summary>
/// Yalnızca testler için: AppDbContext'in ortak kurallarını (snake_case, enum'ların metin olarak
/// saklanması, çok dilli metin, para) birkaç gerçek varlıkla denetler.
/// AppDbContext henüz DbSet içermediği için (her veri PR'ı kendi DbSet'ini ekler) bu sınıf gerekir.
/// </summary>
public sealed class ConventionsTestDbContext(DbContextOptions<AppDbContext> options) : AppDbContext(options)
{
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<DiningTable> DiningTables => Set<DiningTable>();
    public DbSet<TableSession> TableSessions => Set<TableSession>();
    public DbSet<Staff> Staff => Set<Staff>();

    public static ConventionsTestDbContext Create(string connectionString) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Paket içeriğinin iki ürün ilişkisi menü PR'ında yapılandırılacak; burada gerekmiyor.
        modelBuilder.Entity<Product>().Ignore(p => p.BundleItems);
    }
}
