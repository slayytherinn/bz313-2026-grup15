using System.Net;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Menu;

/// <summary>
/// GET /api/public/menu (H1; CONTRACT Bölüm 5.1). Test menüsü: Mercimek 90 TL (Limon çıkarılabilir, Hamur çıkarılamaz),
/// Ayran 35 TL, tükenmiş Künefe ve Çorba + Ayran paketi (OrderApiTestData).
/// </summary>
public class PublicMenuTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static async Task<JsonElement> MenuAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/public/menu");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    private static JsonElement Product(JsonElement menu, int id) =>
        menu.GetProperty("categories").EnumerateArray()
            .SelectMany(c => c.GetProperty("products").EnumerateArray())
            .Single(p => p.GetProperty("id").GetInt32() == id);

    private static bool Contains(JsonElement menu, int id) =>
        menu.GetProperty("categories").EnumerateArray()
            .SelectMany(c => c.GetProperty("products").EnumerateArray())
            .Any(p => p.GetProperty("id").GetInt32() == id);

    [Fact(DisplayName = "H1 AC1 · Masa oturumuyla menü görünür: ürün adı, fiyatı ve çıkarılabilir malzemeleri")]
    [Trait("Hikaye", "H1"), Trait("AC", "AC1"), Trait("Tur", "Entegrasyon")]
    public async Task Menu_ShowsProductsWithIngredients()
    {
        // Verilen
        var t = await ArrangeAsync(factory);

        // Ne zaman
        var menu = await MenuAsync(Client(factory, t.Token));

        // O zaman
        var soup = Product(menu, t.SoupId);
        Assert.Equal("Mercimek Çorbası", soup.GetProperty("name").GetProperty("tr").GetString());
        Assert.Equal(90.00m, soup.GetProperty("price").GetDecimal());
        Assert.True(soup.GetProperty("isAvailable").GetBoolean());
        var ingredients = soup.GetProperty("ingredients").EnumerateArray().ToList();
        Assert.Equal([t.LemonId, t.DoughId], ingredients.Select(i => i.GetProperty("id").GetInt32()));
        Assert.True(ingredients[0].GetProperty("isRemovable").GetBoolean());
        Assert.False(ingredients[1].GetProperty("isRemovable").GetBoolean());
    }

    [Fact(DisplayName = "H1 · Kategoriler sıra numarasına göre gelir")]
    [Trait("Hikaye", "H1"), Trait("Kural", "B4-M31"), Trait("Tur", "Entegrasyon")]
    public async Task Categories_AreOrderedBySortOrder()
    {
        var t = await ArrangeAsync(factory);

        var menu = await MenuAsync(Client(factory, t.Token));

        var orders = menu.GetProperty("categories").EnumerateArray().Select(c => c.GetProperty("sortOrder").GetInt32()).ToList();
        Assert.Equal(orders.Order(), orders);
    }

    [Fact(DisplayName = "B4-M8 · Tükenmiş ürün menüde görünür ama isAvailable = false")]
    [Trait("Kural", "B4-M8"), Trait("Tur", "Entegrasyon")]
    public async Task SoldOutProduct_IsNotAvailable()
    {
        var t = await ArrangeAsync(factory);

        var menu = await MenuAsync(Client(factory, t.Token));

        Assert.False(Product(menu, t.SoldOutId).GetProperty("isAvailable").GetBoolean());
    }

    [Fact(DisplayName = "B4-M30 · Paket menü içindeki ürünlerle gelir; malzeme çıkarma yoktur")]
    [Trait("Kural", "B4-M30"), Trait("Tur", "Entegrasyon")]
    public async Task Bundle_ListsItemsWithoutIngredients()
    {
        var t = await ArrangeAsync(factory);

        var menu = await MenuAsync(Client(factory, t.Token));

        var bundle = Product(menu, t.BundleId);
        Assert.True(bundle.GetProperty("isBundle").GetBoolean());
        Assert.True(bundle.GetProperty("isAvailable").GetBoolean());
        Assert.Equal([t.SoupId, t.AyranId],
            bundle.GetProperty("bundleItems").EnumerateArray().Select(b => b.GetProperty("productId").GetInt32()).Order());
        Assert.Empty(bundle.GetProperty("ingredients").EnumerateArray());
    }

    [Fact(DisplayName = "B4-M30 · İçindeki ürün tükenen paket isAvailable = false gelir")]
    [Trait("Kural", "B4-M30"), Trait("Tur", "Entegrasyon")]
    public async Task BundleWithSoldOutItem_IsNotAvailable()
    {
        // Verilen: paketteki Ayran tükendi
        var t = await ArrangeAsync(factory);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Products.Where(p => p.Id == t.AyranId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsSoldOut, true));
        }

        // Ne zaman
        var menu = await MenuAsync(Client(factory, t.Token));

        // O zaman
        Assert.False(Product(menu, t.BundleId).GetProperty("isAvailable").GetBoolean());
    }

    [Fact(DisplayName = "B4-M8 · Menüden kaldırılan ürün ve pasif malzeme gelmez")]
    [Trait("Kural", "B4-M8"), Trait("Tur", "Entegrasyon")]
    public async Task OffMenuProductAndInactiveIngredient_AreHidden()
    {
        // Verilen: Künefe menüden kaldırıldı, Limon pasifleştirildi
        var t = await ArrangeAsync(factory);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Products.Where(p => p.Id == t.SoldOutId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsOnMenu, false));
            await db.Ingredients.Where(i => i.Id == t.LemonId).ExecuteUpdateAsync(s => s.SetProperty(i => i.IsActive, false));
        }

        // Ne zaman
        var menu = await MenuAsync(Client(factory, t.Token));

        // O zaman
        Assert.False(Contains(menu, t.SoldOutId));
        Assert.Equal([t.DoughId],
            Product(menu, t.SoupId).GetProperty("ingredients").EnumerateArray().Select(i => i.GetProperty("id").GetInt32()));
    }

    [Fact(DisplayName = "H1 · Masa oturumu olmadan menü alınamaz (401)")]
    [Trait("Hikaye", "H1"), Trait("Tur", "Entegrasyon")]
    public async Task WithoutSession_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/api/public/menu");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
