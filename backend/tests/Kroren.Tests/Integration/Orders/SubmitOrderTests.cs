using System.Net;
using Kroren.Api.Data;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Orders;

/// <summary>
/// POST /api/public/orders (CONTRACT Bölüm 5.1). Her test kendi masasını açar.
/// </summary>
public class SubmitOrderTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    [Fact(DisplayName = "H2 AC1 · Masa 7 örneği (2 Mercimek + 1 Ayran) 215 TL ile onay bekliyor olarak kaydedilir")]
    [Trait("Hikaye", "H2"), Trait("AC", "AC1"), Trait("Tur", "Entegrasyon")]
    public async Task SampleOrder_IsSavedAsPendingApproval()
    {
        // Verilen
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);

        // Ne zaman
        var response = await SubmitAsync(client, SampleOrder(table));

        // O zaman
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await ReadJsonAsync(response);
        Assert.Equal("PendingApproval", order.GetProperty("status").GetString());
        Assert.Equal(table.TableNo, order.GetProperty("tableNo").GetInt32());
        Assert.Equal(215.00m, order.GetProperty("total").GetDecimal());
        Assert.Equal("Çorbalar sıcak olsun.", order.GetProperty("customerNote").GetString());

        var soup = order.GetProperty("items")[0];
        Assert.Equal(90.00m, soup.GetProperty("unitPrice").GetDecimal());
        Assert.Equal(180.00m, soup.GetProperty("lineTotal").GetDecimal());
        Assert.Equal(table.LemonId, soup.GetProperty("removedIngredients")[0].GetProperty("id").GetInt32());
    }

    [Fact(DisplayName = "H2 AC1 · Gönderilen sipariş kasaya anlık bildirilir (ReceiveNewOrder)")]
    [Trait("Hikaye", "H2"), Trait("AC", "AC1"), Trait("Tur", "Entegrasyon")]
    public async Task SubmittedOrder_IsSentToStaff()
    {
        // Verilen: bildirimleri kaydeden sahte bir notifier
        var notifier = new RecordingNotifier();
        await using var app = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IRestaurantNotifier>(notifier)));
        var table = await ArrangeAsync(factory);
        var client = Client(app, table.Token);

        // Ne zaman
        var response = await SubmitAsync(client, SampleOrder(table));

        // O zaman
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(notifier.NewOrders);
    }

    [Fact(DisplayName = "H2 AC2 · Boş sepetle sipariş gönderilemez (400 EMPTY_CART)")]
    [Trait("Hikaye", "H2"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task EmptyCart_Returns400()
    {
        // Verilen
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);

        // Ne zaman
        var response = await SubmitAsync(client, new { items = Array.Empty<object>() });

        // O zaman
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.EmptyCart, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M12 · Aynı Idempotency-Key ile ikinci istek yeni sipariş oluşturmaz, ilk siparişi döner")]
    [Trait("Kural", "B4-M12"), Trait("Tur", "Entegrasyon")]
    public async Task SameIdempotencyKey_ReturnsFirstOrder()
    {
        // Verilen
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);
        var key = Guid.NewGuid().ToString();
        var first = await ReadJsonAsync(await SubmitAsync(client, SampleOrder(table), key));

        // Ne zaman
        var second = await SubmitAsync(client, SampleOrder(table), key);

        // O zaman
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(first.GetProperty("id").GetInt32(), (await ReadJsonAsync(second)).GetProperty("id").GetInt32());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Orders.CountAsync(o => o.IdempotencyKey == key));
    }

    [Fact(DisplayName = "B4-M12 · Idempotency-Key başlığı olmadan sipariş gönderilemez (400)")]
    [Trait("Kural", "B4-M12"), Trait("Tur", "Entegrasyon")]
    public async Task MissingIdempotencyKey_Returns400()
    {
        // Verilen
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);

        // Ne zaman
        var response = await SubmitAsync(client, SampleOrder(table), key: "");

        // O zaman
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M1 · Masanın ikinci siparişi aynı açık adisyona yazılır")]
    [Trait("Kural", "B4-M1"), Trait("Tur", "Entegrasyon")]
    public async Task SecondOrder_UsesSameOpenBill()
    {
        // Verilen
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);
        var first = await ReadJsonAsync(await SubmitAsync(client, SampleOrder(table)));

        // Ne zaman
        var second = await ReadJsonAsync(await SubmitAsync(client, SampleOrder(table)));

        // O zaman
        Assert.Equal(first.GetProperty("billId").GetInt32(), second.GetProperty("billId").GetInt32());
    }

    [Fact(DisplayName = "B4-M8 · Tükenmiş ürün sipariş edilemez (409 PRODUCT_UNAVAILABLE)")]
    [Trait("Hikaye", "H9"), Trait("Kural", "B4-M8"), Trait("Tur", "Entegrasyon")]
    public async Task SoldOutProduct_Returns409()
    {
        // Verilen
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);

        // Ne zaman
        var response = await SubmitAsync(client, new { items = new[] { new { productId = table.SoldOutId, quantity = 1 } } });

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(ErrorCodes.ProductUnavailable, body.GetProperty("code").GetString());
        Assert.Equal(table.SoldOutId, body.GetProperty("details")[0].GetProperty("productId").GetInt32());
    }

    [Fact(DisplayName = "B4-M30 · Çıkarılamaz malzeme (Hamur) çıkarılamaz (409 INGREDIENT_NOT_REMOVABLE)")]
    [Trait("Kural", "B4-M30"), Trait("Tur", "Entegrasyon")]
    public async Task NonRemovableIngredient_Returns409()
    {
        // Verilen
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);

        // Ne zaman
        var response = await SubmitAsync(client, new
        {
            items = new[] { new { productId = table.SoupId, quantity = 1, removedIngredientIds = new[] { table.DoughId } } },
        });

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.IngredientNotRemovable, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M19 · İptal edilmiş masa oturumuyla sipariş gönderilemez (401 TABLE_SESSION_REQUIRED)")]
    [Trait("Kural", "B4-M19"), Trait("Tur", "Entegrasyon")]
    public async Task RevokedSession_Returns401()
    {
        // Verilen
        var table = await ArrangeAsync(factory, revokedSession: true);
        var client = Client(factory, table.Token);

        // Ne zaman
        var response = await SubmitAsync(client, SampleOrder(table));

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(ErrorCodes.TableSessionRequired, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M12 · Aynı Idempotency-Key ile aynı anda gelen iki istek tek sipariş oluşturur")]
    [Trait("Kural", "B4-M12"), Trait("Tur", "Entegrasyon")]
    public async Task ConcurrentSameKey_CreatesSingleOrder()
    {
        // Verilen
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);
        var key = Guid.NewGuid().ToString();

        // Ne zaman: aynı anahtarla iki istek aynı anda
        var responses = await Task.WhenAll(
            SubmitAsync(client, SampleOrder(table), key),
            SubmitAsync(client, SampleOrder(table), key));

        // O zaman: ikisi de aynı siparişi döner, veritabanında tek sipariş vardır
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var ids = await Task.WhenAll(responses.Select(async r => (await ReadJsonAsync(r)).GetProperty("id").GetInt32()));
        Assert.Equal(ids[0], ids[1]);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Orders.CountAsync(o => o.IdempotencyKey == key));
    }

    [Fact(DisplayName = "B4-M1 · Adisyonu olmayan masaya aynı anda gelen iki sipariş aynı adisyona yazılır")]
    [Trait("Kural", "B4-M1"), Trait("Tur", "Entegrasyon")]
    public async Task ConcurrentFirstOrders_ShareOneBill()
    {
        // Verilen: masanın açık adisyonu yok
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);

        // Ne zaman: farklı anahtarlarla iki sipariş aynı anda (ikisi de adisyon açmaya çalışır)
        var responses = await Task.WhenAll(
            SubmitAsync(client, SampleOrder(table)),
            SubmitAsync(client, SampleOrder(table)));

        // O zaman: ikisi de kaydedilir; ux_bills_table_open'a takılan istek yeniden dener ve aynı adisyonu kullanır
        Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var billIds = await Task.WhenAll(responses.Select(async r => (await ReadJsonAsync(r)).GetProperty("billId").GetInt32()));
        Assert.Equal(billIds[0], billIds[1]);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Bills.CountAsync(b => b.TableId == table.TableId));
    }

    [Fact(DisplayName = "B4-M7 · İçindeki ürün tükenmiş paket menü sipariş edilemez (409 PRODUCT_UNAVAILABLE)")]
    [Trait("Hikaye", "H9"), Trait("Kural", "B4-M7"), Trait("Tur", "Entegrasyon")]
    public async Task BundleWithSoldOutContent_Returns409()
    {
        // Verilen: Çorba + Ayran paketinde Ayran tükendi
        var table = await ArrangeAsync(factory);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Products.Where(p => p.Id == table.AyranId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsSoldOut, true));
        }
        var client = Client(factory, table.Token);

        // Ne zaman
        var response = await SubmitAsync(client, new { items = new[] { new { productId = table.BundleId, quantity = 1 } } });

        // O zaman: paketin kendisi satılamaz olarak döner
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(ErrorCodes.ProductUnavailable, body.GetProperty("code").GetString());
        Assert.Equal(table.BundleId, body.GetProperty("details")[0].GetProperty("productId").GetInt32());
    }

    [Fact(DisplayName = "B4-M19 · Masa oturumu olmadan sipariş gönderilemez (401 TABLE_SESSION_REQUIRED)")]
    [Trait("Kural", "B4-M19"), Trait("Tur", "Entegrasyon")]
    public async Task WithoutToken_Returns401()
    {
        // Verilen
        var table = await ArrangeAsync(factory);

        // Ne zaman: token olmadan
        var response = await SubmitAsync(factory.CreateClient(), SampleOrder(table));

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(ErrorCodes.TableSessionRequired, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    /// <summary>Hangi olayın gönderildiğini kaydeden sahte bildirim servisi (CONTRACT Bölüm 7.1).</summary>
    private sealed class RecordingNotifier : IRestaurantNotifier
    {
        public List<object> NewOrders { get; } = [];

        public Task NewOrderAsync(object order, CancellationToken ct = default)
        {
            NewOrders.Add(order);
            return Task.CompletedTask;
        }

        public Task OrderStatusChangedAsync(int tableId, OrderStatusChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PaymentRecordedAsync(PaymentRecordedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task TableStatusChangedAsync(object table, CancellationToken ct = default) => Task.CompletedTask;
        public Task ProductAvailabilityChangedAsync(ProductAvailabilityChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task WaiterCalledAsync(WaiterCalledPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PrintJobCreatedAsync(object printJob, CancellationToken ct = default) => Task.CompletedTask;
        public Task PrintJobStatusChangedAsync(PrintJobStatusChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task SessionEndedAsync(int tableId, SessionEndedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PaymentCancelledAsync(PaymentCancelledPayload payload, CancellationToken ct = default) => Task.CompletedTask;
    }
}
