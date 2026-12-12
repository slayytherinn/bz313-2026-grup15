using Kroren.Api.Data.Entities;
using Kroren.Api.Data.Seed;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Ortak deneme verisi (docs/CONTRACT.md Bölüm 9). Testler aynı veritabanını paylaşır: her test önce deneme verisini
/// geliştirme ortamında yükler; zaten yüklüyse yükleme bir şey yapmaz. Beklenen değerler sözleşmeden elle yazılmıştır.
/// </summary>
public class DevelopmentSeedTests(KrorenApiFactory factory) : DataTestBase(factory)
{
    private static readonly HostingEnvironment Development = new() { EnvironmentName = Environments.Development };

    private Task<bool> SeedAsync() =>
        DevelopmentSeedExtensions.SeedIfDevelopmentAsync(Services, Development, NullLogger.Instance);

    [Fact(DisplayName = "B9-DenemeVerisi · 1–10 numaralı masalar aktif; Masa 7'nin QR anahtarı sözleşmedeki değer")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Tables_MatchContract()
    {
        // Verilen: deneme verisi geliştirme ortamında yüklendi
        await SeedAsync();

        // Ne zaman: masalar okununca
        var tables = await NewDb().DiningTables.OrderBy(t => t.No).ToListAsync();

        // O zaman: 1–10 aktif, kimlik = numara; Masa 7'nin anahtarı sabit, diğerleri en az 22 karakter ve hepsi farklı
        Assert.Equal(Enumerable.Range(1, 10), tables.Select(t => t.No));
        Assert.All(tables, t => Assert.Equal(t.No, t.Id));
        Assert.All(tables, t => Assert.True(t.IsActive));
        Assert.Equal("k7Qm2xR9vLp4Tn8wYb3Hs1", tables.Single(t => t.No == 7).QrKey);
        Assert.All(tables, t => Assert.True(t.QrKey.Length >= 22));
        Assert.Distinct(tables.Select(t => t.QrKey));
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Kategoriler sözleşmedeki numara, ad ve sırayla yüklenir")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Categories_MatchContract()
    {
        // Verilen: deneme verisi geliştirme ortamında yüklendi
        await SeedAsync();

        // Ne zaman: 1–5 numaralı kategoriler sıralarına göre okununca
        var categories = await NewDb().Categories.Where(c => c.Id <= 5).OrderBy(c => c.SortOrder).ToListAsync();

        // O zaman: Kampanyalı Menüler (5) en başta, sonra 1–4
        Assert.Equal(new[] { 5, 1, 2, 3, 4 }, categories.Select(c => c.Id));
        Assert.Equal(
            new[] { "Kampanyalı Menüler", "Çorbalar", "Ana Yemekler", "İçecekler", "Tatlılar" },
            categories.Select(c => c.Name.Tr));
        Assert.Equal(0, categories[0].SortOrder);
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Ürünler sözleşmedeki fiyat ve kategoride; Künefe tükendi, 501 paket")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Products_MatchContract()
    {
        // Verilen: deneme verisi geliştirme ortamında yüklendi
        await SeedAsync();

        // Ne zaman: ürünler okununca
        var products = await NewDb().Products.OrderBy(p => p.Id).ToListAsync();

        // O zaman: numara, ad, kategori ve fiyat sözleşmedeki gibi
        Assert.Equal(new[]
        {
            (101, "Mercimek Çorbası", 1, 90.00m),
            (201, "Ayran", 3, 35.00m),
            (301, "Mantı", 2, 180.00m),
            (302, "Tavuk Döner", 2, 160.00m),
            (401, "Künefe", 4, 120.00m),
            (501, "Döner + Ayran Menü", 5, 199.00m),
        }, products.Select(p => (p.Id, p.Name.Tr, p.CategoryId, p.Price)));
        Assert.Equal(new[] { 401 }, products.Where(p => p.IsSoldOut).Select(p => p.Id));
        Assert.Equal(new[] { 101 }, products.Where(p => p.IsFeatured).Select(p => p.Id));
        Assert.Equal(new[] { 501 }, products.Where(p => p.IsBundle).Select(p => p.Id));
        Assert.All(products, p => Assert.True(p.IsOnMenu));
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Paket 501 = 1 × Tavuk Döner + 1 × Ayran")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Bundle501_ContainsDonerAndAyran()
    {
        // Verilen: deneme verisi geliştirme ortamında yüklendi
        await SeedAsync();

        // Ne zaman: paket içerikleri okununca
        var items = await NewDb().BundleItems.OrderBy(b => b.ProductId).ToListAsync();

        // O zaman: yalnızca 501'in iki satırı var: Ayran (201) ve Tavuk Döner (302), birer adet
        Assert.Equal(
            new[] { (501, 201, 1), (501, 302, 1) },
            items.Select(b => (b.BundleProductId, b.ProductId, b.Quantity)));
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Malzemeler: Limon ve Yoğurt çıkarılabilir, Hamur çıkarılamaz")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Ingredients_MatchContract()
    {
        // Verilen: deneme verisi geliştirme ortamında yüklendi
        await SeedAsync();

        // Ne zaman: malzemeler okununca
        var ingredients = await NewDb().Ingredients.OrderBy(i => i.Id).ToListAsync();

        // O zaman: numara (ekiple paylaşılan öneri), ad, ürün ve çıkarılabilirlik
        Assert.Equal(new[]
        {
            (1, "Limon", 101, true),
            (2, "Yoğurt", 301, true),
            (3, "Hamur", 301, false),
        }, ingredients.Select(i => (i.Id, i.Name.Tr, i.ProductId, i.IsRemovable)));
    }

    [Fact(DisplayName = "B9-DenemeVerisi · 4 personel doğru rolde; parola ve onay PIN'i yalnızca özet olarak")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Staff_MatchContract_WithHashedSecrets()
    {
        // Verilen: deneme verisi geliştirme ortamında yüklendi
        await SeedAsync();

        // Ne zaman: personel okununca
        var staff = await NewDb().Staff.OrderBy(s => s.Id).ToListAsync();

        // O zaman: kullanıcı adları ve roller sözleşmedeki gibi; kasa1 = Ayşe Kaya
        Assert.Equal(new[]
        {
            ("yonetici", StaffRole.Manager),
            ("kasa1", StaffRole.Cashier),
            ("garson1", StaffRole.Waiter),
            ("yazici", StaffRole.Printer),
        }, staff.Select(s => (s.Username, s.Role)));
        Assert.Equal("Ayşe Kaya", staff.Single(s => s.Username == "kasa1").FullName);

        // O zaman: parola düz yazılmamış ama özet deneme parolasını doğruluyor
        var hasher = new PasswordHasher<Staff>();
        Assert.All(staff, s =>
        {
            Assert.NotEqual("deneme-parola", s.PasswordHash);
            Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(s, s.PasswordHash, "deneme-parola"));
        });

        // O zaman: onay PIN'i yalnızca yöneticide ve 1234'ü doğruluyor
        var manager = staff.Single(s => s.Role == StaffRole.Manager);
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(manager, manager.ApprovalPinHash!, "1234"));
        Assert.All(staff.Where(s => s.Role != StaffRole.Manager), s => Assert.Null(s.ApprovalPinHash));
    }

    [Fact(DisplayName = "B9-DenemeVerisi · İkinci yükleme yeni satır eklemez")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task SecondSeed_AddsNothing()
    {
        // Verilen: deneme verisi yüklü
        await SeedAsync();
        var before = await CountRowsAsync();

        // Ne zaman: ikinci kez yüklenmek istenince
        var seededAgain = await SeedAsync();

        // O zaman: hiçbir tabloya satır eklenmez
        Assert.False(seededAgain);
        Assert.Equal(before, await CountRowsAsync());
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Yüklemeden sonra eklenen kategori 6 numarasını alır (sayaç ilerletilmiş)")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task NewCategoryAfterSeed_GetsId6()
    {
        // Verilen: deneme verisi yüklü (kategoriler 1–5 elle numaralandı)
        await SeedAsync();

        // Ne zaman: yönetici yeni bir kategori ekleyince
        var db = NewDb();
        var category = new Category { Name = new LocalizedText { Tr = "Deneme Kategorisi" } };
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        // O zaman: sayaç 5'ten devam eder; 1 numarayla çakışmaz
        Assert.Equal(6, category.Id);
    }

    private async Task<(int Tables, int Categories, int Products, int Ingredients, int BundleItems, int Staff)> CountRowsAsync()
    {
        var db = NewDb();
        return (await db.DiningTables.CountAsync(), await db.Categories.CountAsync(), await db.Products.CountAsync(),
            await db.Ingredients.CountAsync(), await db.BundleItems.CountAsync(), await db.Staff.CountAsync());
    }
}
