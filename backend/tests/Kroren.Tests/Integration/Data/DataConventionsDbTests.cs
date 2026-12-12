using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Kroren.Tests.Unit.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Ortak kuralların gerçek PostgreSQL'de çalıştığını doğrular (docs/CONTRACT.md Bölüm 1).
/// Her test sınıfı KrorenApiFactory ile kendi geçici veritabanını alır; tablolar burada,
/// yalnızca bu sınıfın veritabanında, test bağlamından oluşturulur.
/// </summary>
public class DataConventionsDbTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>, IAsyncLifetime
{
    private string _connectionString = "";

    public async Task InitializeAsync()
    {
        using var scope = factory.Services.CreateScope();
        _connectionString = scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.GetConnectionString()!;

        // xUnit her test için yeni bir sınıf örneği açar; tablolar sınıfın veritabanında bir kez oluşturulur.
        await using var db = ConventionsTestDbContext.Create(_connectionString);
        var tablesExist = await db.Database
            .SqlQuery<bool>($"SELECT to_regclass('categories') IS NOT NULL AS \"Value\"")
            .SingleAsync();
        if (!tablesExist)
            await db.GetService<IRelationalDatabaseCreator>().CreateTablesAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact(DisplayName = "B1-CokDilliMetin · Çok dilli ad jsonb'ye yazılır, Türkçesi SQL ile okunur ve aynen geri gelir")]
    [Trait("Kural", "B1-CokDilliMetin"), Trait("Tur", "Entegrasyon")]
    public async Task LocalizedText_RoundTripsThroughPostgres()
    {
        // Verilen: "Çorbalar" kategorisi
        var name = new LocalizedText { Tr = "Çorbalar", En = "Soups", Zh = "汤" };
        await using (var db = ConventionsTestDbContext.Create(_connectionString))
        {
            db.Categories.Add(new Category { Name = name, SortOrder = 1 });
            await db.SaveChangesAsync();
        }

        // Ne zaman: yeni bir bağlamla okununca ve jsonb içi SQL ile sorgulanınca
        await using var read = ConventionsTestDbContext.Create(_connectionString);
        var category = await read.Categories.SingleAsync(c => c.SortOrder == 1);
        var trFromSql = await read.Database
            .SqlQuery<string>($"SELECT name->>'tr' AS \"Value\" FROM categories WHERE sort_order = 1")
            .SingleAsync();

        // O zaman: ad aynen geri gelir ve jsonb'nin "tr" anahtarı Türkçe adı taşır
        Assert.Equal(name, category.Name);
        Assert.Equal("Çorbalar", trFromSql);
    }

    [Fact(DisplayName = "B1-Enum · Personelin rolü veritabanına 'Cashier' metni olarak yazılır")]
    [Trait("Kural", "B1-Enum"), Trait("Tur", "Entegrasyon")]
    public async Task Enum_IsWrittenAsText()
    {
        // Verilen: kasiyer Ayşe Kaya
        await using (var db = ConventionsTestDbContext.Create(_connectionString))
        {
            db.Staff.Add(new Staff { Username = "kasa1", FullName = "Ayşe Kaya", Role = StaffRole.Cashier, PasswordHash = "test-ozet" });
            await db.SaveChangesAsync();
        }

        // Ne zaman: rol sütunu SQL ile okununca
        await using var read = ConventionsTestDbContext.Create(_connectionString);
        var role = await read.Database
            .SqlQuery<string>($"SELECT role AS \"Value\" FROM staff WHERE username = 'kasa1'")
            .SingleAsync();

        // O zaman: sayı değil, sözleşmedeki ad yazılıdır
        Assert.Equal("Cashier", role);
    }

    [Fact(DisplayName = "B1-Para · 215,00 TL fiyat kuruş kaybı olmadan yazılır ve okunur")]
    [Trait("Kural", "B1-Para"), Trait("Tur", "Entegrasyon")]
    public async Task Money_RoundTripsWithoutLoss()
    {
        // Verilen: fiyatı 215,00 TL olan ürün
        await using (var db = ConventionsTestDbContext.Create(_connectionString))
        {
            var category = new Category { Name = new LocalizedText { Tr = "Ana Yemekler" }, SortOrder = 2 };
            db.Products.Add(new Product { Category = category, Name = new LocalizedText { Tr = "Deneme" }, Price = 215.00m });
            await db.SaveChangesAsync();
        }

        // Ne zaman: okununca
        await using var read = ConventionsTestDbContext.Create(_connectionString);
        var product = await read.Products.SingleAsync();

        // O zaman: tutar aynen gelir
        Assert.Equal(215.00m, product.Price);
    }
}
