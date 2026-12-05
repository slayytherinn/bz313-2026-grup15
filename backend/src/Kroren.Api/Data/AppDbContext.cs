using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Data;

/// <summary>
/// Sahibi: A · Veri. Bu dosyayı yalnızca veri iş kolu değiştirir.
/// Varlıklar: docs/CONTRACT.md Bölüm 3.
/// Her varlığın yapılandırması Data/Configurations/ altında ayrı bir dosyadadır (IEntityTypeConfiguration).
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    // DbSet tanımları A iş kolu tarafından eklenir.

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
