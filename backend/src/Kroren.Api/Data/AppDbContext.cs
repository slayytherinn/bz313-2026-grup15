using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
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

    // Kişi 1: menü, masa, personel ve gün sonu tabloları (docs/CONTRACT.md Bölüm 3).
    public DbSet<DiningTable> DiningTables => Set<DiningTable>();
    public DbSet<Staff> Staff => Set<Staff>();
    public DbSet<DailyReport> DailyReports => Set<DailyReport>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Ingredient> Ingredients => Set<Ingredient>();
    public DbSet<BundleItem> BundleItems => Set<BundleItem>();
    public DbSet<TableSession> TableSessions => Set<TableSession>();
    public DbSet<WaiterCall> WaiterCalls => Set<WaiterCall>();

    // Kişi 2: adisyon ve sipariş tabloları (docs/CONTRACT.md Bölüm 3).
    public DbSet<Bill> Bills => Set<Bill>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<OrderItemRemovedIngredient> OrderItemRemovedIngredients => Set<OrderItemRemovedIngredient>();

    // Kişi 2: ödeme, değişiklik kaydı ve fiş tabloları (docs/CONTRACT.md Bölüm 3).
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<PaymentItem> PaymentItems => Set<PaymentItem>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<PrintJob> PrintJobs => Set<PrintJob>();

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        // Tablo ve sütun adları snake_case (CONTRACT.md Bölüm 1): IsSoldOut → is_sold_out.
        // Program.cs'teki AddDbContext ayarlarının üstüne eklenir.
        optionsBuilder.UseSnakeCaseNamingConvention();
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Para: NUMERIC(10,2) (CONTRACT.md Bölüm 1). Modeldeki bütün decimal alanlar paradır.
        configurationBuilder.Properties<decimal>().HavePrecision(10, 2);

        // Sabit değerler metin olarak saklanır ('PendingApproval'), sayı olarak değil.
        configurationBuilder.Properties<Enum>().HaveConversion<string>();

        // Çok dilli metin: jsonb { "tr", "en", "zh" }.
        configurationBuilder.Properties<LocalizedText>()
            .HaveConversion<LocalizedTextConverter, LocalizedTextComparer>()
            .HaveColumnType("jsonb");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }
}
