using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Menu;

/// <summary>GET/POST/PUT /api/products (CONTRACT Bölüm 1.3, 4 madde 6 ve 28–30, 5.4).</summary>
public class ProductTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static LocalizedText Tr(string text) => new() { Tr = text };

    /// <summary>Kategori, Mercimek (90 TL; Limon aktif, Hamur pasif), Ayran (35 TL) ve ikisinden oluşan paket.</summary>
    private sealed record Arranged(int CategoryId, int SoupId, int AyranId, int BundleId);

    private async Task<Arranged> ArrangeAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var category = new Category { Name = Tr("Çorbalar"), SortOrder = 1 };
        var soup = new Product { Category = category, Name = Tr("Mercimek Çorbası"), Price = 90.00m };
        soup.Ingredients.Add(new Ingredient { Name = Tr("Limon") });
        soup.Ingredients.Add(new Ingredient { Name = Tr("Hamur"), IsActive = false });
        var ayran = new Product { Category = category, Name = Tr("Ayran"), Price = 35.00m, IsOnMenu = false, IsSoldOut = true };
        var bundle = new Product { Category = category, Name = Tr("Çorba + Ayran Menü"), Price = 110.00m, IsBundle = true };
        bundle.BundleItems.Add(new BundleItem { Product = soup, Quantity = 1 });
        bundle.BundleItems.Add(new BundleItem { Product = ayran, Quantity = 1 });
        db.AddRange(category, soup, ayran, bundle);
        await db.SaveChangesAsync();
        return new Arranged(category.Id, soup.Id, ayran.Id, bundle.Id);
    }

    private async Task<HttpClient> StaffAsync(StaffRole role)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff { Username = $"{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}"[..24], FullName = $"Deneme {role}", Role = role, PasswordHash = "test-ozet" };
        db.Staff.Add(staff);
        await db.SaveChangesAsync();

        var client = factory.CreateClient();
        var token = factory.Services.GetRequiredService<TokenService>().CreateStaffToken(staff.Id, staff.Username, role).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static object Body(int categoryId, string tr, decimal price, bool isBundle = false, params (int ProductId, int Quantity)[] items) => new
    {
        categoryId,
        name = new { tr, en = "", zh = "" },
        description = new { tr = "Limon ile servis edilir.", en = "", zh = "" },
        price,
        isFeatured = false,
        allergens = new[] { " gluten ", "" },
        isBundle,
        bundleItems = items.Select(i => new { productId = i.ProductId, quantity = i.Quantity }).ToArray(),
    };

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact(DisplayName = "B5.4 · Yönetici ürün ekler (201); ürün menüde, tükenmemiş ve alerjenleri temizlenmiş olarak gelir")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Create_Product()
    {
        // Verilen
        var a = await ArrangeAsync();
        var manager = await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var response = await manager.PostAsJsonAsync("/api/products", Body(a.CategoryId, " Ezogelin Çorbası ", 95.00m));

        // O zaman
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var product = await ReadAsync(response);
        Assert.Equal("Ezogelin Çorbası", product.GetProperty("name").GetProperty("tr").GetString());
        Assert.Equal(95.00m, product.GetProperty("price").GetDecimal());
        Assert.True(product.GetProperty("isOnMenu").GetBoolean());
        Assert.False(product.GetProperty("isSoldOut").GetBoolean());
        Assert.Equal(["gluten"], product.GetProperty("allergens").EnumerateArray().Select(x => x.GetString()));
    }

    [Fact(DisplayName = "B4-M28 · Yönetici paket menü ekler; içerik ürün adlarıyla döner")]
    [Trait("Kural", "B4-M28"), Trait("Tur", "Entegrasyon")]
    public async Task Create_Bundle()
    {
        var a = await ArrangeAsync();
        var manager = await StaffAsync(StaffRole.Manager);

        var response = await manager.PostAsJsonAsync("/api/products", Body(a.CategoryId, "İkili Menü", 199.00m, true, (a.SoupId, 2), (a.AyranId, 1)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var items = (await ReadAsync(response)).GetProperty("bundleItems").EnumerateArray().ToList();
        Assert.Equal([a.SoupId, a.AyranId], items.Select(i => i.GetProperty("productId").GetInt32()).Order());
        Assert.Equal("Mercimek Çorbası", items.Single(i => i.GetProperty("productId").GetInt32() == a.SoupId).GetProperty("name").GetProperty("tr").GetString());
    }

    [Fact(DisplayName = "B5.4 · Ürün listesi menüde olmayan, tükenmiş ürünleri ve pasif malzemeleri de içerir")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task List_IncludesOffMenuAndInactive()
    {
        // Verilen
        var a = await ArrangeAsync();
        var manager = await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var response = await manager.GetAsync("/api/products");

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = (await ReadAsync(response)).EnumerateArray().ToList();
        var ayran = list.Single(p => p.GetProperty("id").GetInt32() == a.AyranId);
        Assert.False(ayran.GetProperty("isOnMenu").GetBoolean());
        Assert.True(ayran.GetProperty("isSoldOut").GetBoolean());
        var ingredients = list.Single(p => p.GetProperty("id").GetInt32() == a.SoupId).GetProperty("ingredients").EnumerateArray().ToList();
        Assert.Equal(2, ingredients.Count);
        Assert.Contains(ingredients, i => !i.GetProperty("isActive").GetBoolean());
    }

    [Fact(DisplayName = "B4-M6 · Fiyat değişince PriceChanged kaydı oluşur; verilmiş siparişin fiyatı değişmez")]
    [Trait("Kural", "B4-M6"), Trait("Tur", "Entegrasyon")]
    public async Task Update_PriceChange_IsLoggedAndOrdersKeepPrice()
    {
        // Verilen: Mercimek 90 TL'den bir sipariş verilmiş
        var a = await ArrangeAsync();
        int orderItemId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var bill = new Bill { Table = new DiningTable { No = 1600, QrKey = Guid.NewGuid().ToString("N") }, OpenedAt = DateTimeOffset.UtcNow };
            var order = new Order { Bill = bill, CreatedAt = DateTimeOffset.UtcNow, IdempotencyKey = Guid.NewGuid().ToString() };
            var item = new OrderItem { Bill = bill, ProductId = a.SoupId, ProductNameTr = "Mercimek Çorbası", UnitPrice = 90.00m, Quantity = 1 };
            order.Items.Add(item);
            db.Orders.Add(order);
            await db.SaveChangesAsync();
            orderItemId = item.Id;
        }
        var manager = await StaffAsync(StaffRole.Manager);

        // Ne zaman: fiyat 100 TL yapılır
        var response = await manager.PutAsJsonAsync($"/api/products/{a.SoupId}", Body(a.CategoryId, "Mercimek Çorbası", 100.00m));

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(100.00m, (await ReadAsync(response)).GetProperty("price").GetDecimal());
        using var check = factory.Services.CreateScope();
        var checkDb = check.ServiceProvider.GetRequiredService<AppDbContext>();
        var log = await checkDb.AuditLogs.SingleAsync(l => l.EntityId == a.SoupId && l.Action == AuditAction.PriceChanged);
        Assert.Equal(90.00m, log.OldValue!.RootElement.GetProperty("price").GetDecimal());
        Assert.Equal(100.00m, log.NewValue!.RootElement.GetProperty("price").GetDecimal());
        Assert.Equal(90.00m, (await checkDb.OrderItems.SingleAsync(i => i.Id == orderItemId)).UnitPrice);
    }

    [Fact(DisplayName = "B4-M13 · Fiyat değişmeyen düzenleme PriceChanged kaydı üretmez")]
    [Trait("Kural", "B4-M13"), Trait("Tur", "Entegrasyon")]
    public async Task Update_WithoutPriceChange_NoLog()
    {
        var a = await ArrangeAsync();
        var manager = await StaffAsync(StaffRole.Manager);

        var response = await manager.PutAsJsonAsync($"/api/products/{a.SoupId}", Body(a.CategoryId, "Mercimek", 90.00m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.AuditLogs.AnyAsync(l => l.EntityId == a.SoupId && l.Action == AuditAction.PriceChanged));
    }

    [Fact(DisplayName = "B4-M30 · Paket içeriği düzeltilir: adet değişir, ürün çıkarılıp yenisi eklenir")]
    [Trait("Kural", "B4-M30"), Trait("Tur", "Entegrasyon")]
    public async Task Update_BundleItems()
    {
        // Verilen: paket = 1 Mercimek + 1 Ayran; üçüncü bir ürün var
        var a = await ArrangeAsync();
        var manager = await StaffAsync(StaffRole.Manager);
        var thirdId = (await ReadAsync(await manager.PostAsJsonAsync("/api/products", Body(a.CategoryId, "Salata", 60.00m)))).GetProperty("id").GetInt32();

        // Ne zaman: 2 Mercimek + 1 Salata
        var response = await manager.PutAsJsonAsync($"/api/products/{a.BundleId}", Body(a.CategoryId, "Çorba + Salata Menü", 150.00m, true, (a.SoupId, 2), (thirdId, 1)));

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var items = (await ReadAsync(response)).GetProperty("bundleItems").EnumerateArray()
            .ToDictionary(i => i.GetProperty("productId").GetInt32(), i => i.GetProperty("quantity").GetInt32());
        Assert.Equal(new Dictionary<int, int> { [a.SoupId] = 2, [thirdId] = 1 }, items);
    }

    [Fact(DisplayName = "B4-M30 · Bir paketin içindeki ürün pakete çevrilemez (400)")]
    [Trait("Kural", "B4-M30"), Trait("Tur", "Entegrasyon")]
    public async Task ProductInsideBundle_CannotBecomeBundle()
    {
        var a = await ArrangeAsync();
        var manager = await StaffAsync(StaffRole.Manager);
        var thirdId = (await ReadAsync(await manager.PostAsJsonAsync("/api/products", Body(a.CategoryId, "Salata", 60.00m)))).GetProperty("id").GetInt32();
        var fourthId = (await ReadAsync(await manager.PostAsJsonAsync("/api/products", Body(a.CategoryId, "Cacık", 40.00m)))).GetProperty("id").GetInt32();

        var response = await manager.PutAsJsonAsync($"/api/products/{a.SoupId}", Body(a.CategoryId, "Mercimek Çorbası", 90.00m, true, (thirdId, 1), (fourthId, 1)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadAsync(response)).GetProperty("code").GetString());
    }

    [Theory(DisplayName = "B1.3 · Geçersiz ürün eklenemez (400): olmayan kategori, sıfır fiyat, Türkçe adsız, tek ürünlü paket")]
    [InlineData("kategori")]
    [InlineData("fiyat")]
    [InlineData("ad")]
    [InlineData("paket")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task InvalidProduct_Returns400(string kind)
    {
        // Verilen
        var a = await ArrangeAsync();
        var manager = await StaffAsync(StaffRole.Manager);
        var body = kind switch
        {
            "kategori" => Body(999_999, "Salata", 60.00m),
            "fiyat" => Body(a.CategoryId, "Salata", 0.00m),
            "ad" => Body(a.CategoryId, "  ", 60.00m),
            _ => Body(a.CategoryId, "Tek Menü", 60.00m, true, (a.SoupId, 1)),
        };

        // Ne zaman
        var response = await manager.PostAsJsonAsync("/api/products", body);

        // O zaman
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B5.4 · Olmayan ürün düzeltilemez (404 NOT_FOUND)")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UpdateMissing_Returns404()
    {
        var a = await ArrangeAsync();
        var manager = await StaffAsync(StaffRole.Manager);

        var response = await manager.PutAsJsonAsync("/api/products/999999", Body(a.CategoryId, "Salata", 60.00m));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact(DisplayName = "B5.4 · Kasiyer ürün yönetemez (403); oturumsuz istek 401")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task NonManager_Forbidden()
    {
        var a = await ArrangeAsync();
        var cashier = await StaffAsync(StaffRole.Cashier);

        var create = await cashier.PostAsJsonAsync("/api/products", Body(a.CategoryId, "Salata", 60.00m));
        var anonymous = await factory.CreateClient().GetAsync("/api/products");

        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}
