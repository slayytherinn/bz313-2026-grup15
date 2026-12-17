using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Features.Tables;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Kroren.Tests.Integration.Orders;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Tables;

/// <summary>
/// TableStatusChanged olayı (CONTRACT Bölüm 7.1; madde 26): masanın durumu, toplamı ya da kalanı değişince
/// güncel Table nesnesi yayınlanır. Masa 7 örneği: 2 Mercimek + 1 Ayran = 215 TL.
/// </summary>
public class TableStatusChangedTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _lastTableNo = 1700;

    private (WebApplicationFactory<Program> App, RecordingNotifier Notifier) App()
    {
        var notifier = new RecordingNotifier();
        var app = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IRestaurantNotifier>(notifier)));
        return (app, notifier);
    }

    private async Task<HttpClient> ManagerAsync(WebApplicationFactory<Program> app)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff { Username = $"yonetici.{Guid.NewGuid():N}"[..24], FullName = "Deneme Yönetici", Role = StaffRole.Manager, PasswordHash = "test-ozet" };
        db.Staff.Add(staff);
        await db.SaveChangesAsync();

        var client = app.CreateClient();
        var token = factory.Services.GetRequiredService<TokenService>().CreateStaffToken(staff.Id, staff.Username, StaffRole.Manager).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Masadan 215 TL'lik sipariş gönderilir; istenirse yönetici onaylar.</summary>
    private async Task<(OrderTestTable Table, JsonElement Order, HttpClient Manager)> SubmitAsync(
        WebApplicationFactory<Program> app, bool approve)
    {
        var table = await ArrangeAsync(factory);
        var response = await OrderApiTestData.SubmitAsync(Client(app, table.Token), SampleOrder(table));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = await ReadJsonAsync(response);
        var manager = await ManagerAsync(app);
        if (approve)
            Assert.Equal(HttpStatusCode.OK, (await manager.PostAsync($"/api/orders/{order.GetProperty("id").GetInt32()}/approve", null)).StatusCode);
        return (table, order, manager);
    }

    private static Task<HttpResponseMessage> PayAsync(HttpClient client, int billId, decimal amount)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/bills/{billId}/payments")
        {
            Content = JsonContent.Create(new { method = "Cash", amount }),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return client.SendAsync(request);
    }

    [Fact(DisplayName = "B7.1 · Sipariş gönderilince masa HasPendingOrder olur; bekleyen sipariş toplama girmez")]
    [Trait("Kural", "B7.1"), Trait("Tur", "Entegrasyon")]
    public async Task SubmitOrder_PublishesHasPendingOrder()
    {
        var (app, notifier) = App();
        await using var _ = app;

        var (table, _, _) = await SubmitAsync(app, approve: false);

        var last = notifier.Last(table.TableId);
        Assert.Equal(TableStatus.HasPendingOrder, last.Status);
        Assert.Equal(0.00m, last.Total);
        Assert.NotNull(last.OpenBillId);
    }

    [Fact(DisplayName = "B7.1 · Sipariş onaylanınca masa Occupied olur; toplam ve kalan 215 TL")]
    [Trait("Kural", "B7.1"), Trait("Tur", "Entegrasyon")]
    public async Task Approve_PublishesOccupied()
    {
        var (app, notifier) = App();
        await using var _ = app;

        var (table, _, _) = await SubmitAsync(app, approve: true);

        var last = notifier.Last(table.TableId);
        Assert.Equal(new TableDto(table.TableId, table.TableNo, TableStatus.Occupied, last.OpenBillId, 215.00m, 215.00m, false, true), last);
    }

    [Fact(DisplayName = "B7.1 · Tek sipariş reddedilince adisyon kapanır, masa Empty olur")]
    [Trait("Kural", "B7.1"), Trait("Kural", "B4-M33"), Trait("Tur", "Entegrasyon")]
    public async Task Reject_PublishesEmpty()
    {
        var (app, notifier) = App();
        await using var _ = app;
        var (table, order, manager) = await SubmitAsync(app, approve: false);

        var response = await manager.PostAsJsonAsync($"/api/orders/{order.GetProperty("id").GetInt32()}/reject", new { reason = "Ürün kalmadı." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(TableStatus.Empty, notifier.Last(table.TableId).Status);
    }

    [Fact(DisplayName = "B7.1 · Ödeme alınınca kalan güncellenir; tamamı ödenince masa Empty olur")]
    [Trait("Kural", "B7.1"), Trait("Tur", "Entegrasyon")]
    public async Task Payment_PublishesRemainingThenEmpty()
    {
        // Verilen
        var (app, notifier) = App();
        await using var _ = app;
        var (table, order, manager) = await SubmitAsync(app, approve: true);
        var billId = order.GetProperty("billId").GetInt32();

        // Ne zaman / O zaman: 100 TL → kalan 115
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(manager, billId, 100.00m)).StatusCode);
        Assert.Equal(115.00m, notifier.Last(table.TableId).Remaining);

        // Ne zaman / O zaman: kalan 115 TL → adisyon kapanır
        Assert.Equal(HttpStatusCode.Created, (await PayAsync(manager, billId, 115.00m)).StatusCode);
        var last = notifier.Last(table.TableId);
        Assert.Equal(TableStatus.Empty, last.Status);
        Assert.Null(last.OpenBillId);
    }

    [Fact(DisplayName = "B4-M26 · Aktarmada iki masa için de olay yayınlanır: kaynak Empty, hedef Occupied 215 TL")]
    [Trait("Kural", "B4-M26"), Trait("Tur", "Entegrasyon")]
    public async Task Transfer_PublishesBothTables()
    {
        // Verilen: onaylı sipariş ve boş bir hedef masa
        var (app, notifier) = App();
        await using var _ = app;
        var (table, order, manager) = await SubmitAsync(app, approve: true);
        int targetId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var target = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N") };
            db.DiningTables.Add(target);
            await db.SaveChangesAsync();
            targetId = target.Id;
        }

        // Ne zaman
        var response = await manager.PostAsJsonAsync($"/api/bills/{order.GetProperty("billId").GetInt32()}/transfer",
            new { targetTableId = targetId, allItems = true });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(TableStatus.Empty, notifier.Last(table.TableId).Status);
        var targetEvent = notifier.Last(targetId);
        Assert.Equal(TableStatus.Occupied, targetEvent.Status);
        Assert.Equal(215.00m, targetEvent.Total);
    }

    [Fact(DisplayName = "B7.1 · Sipariş düzeltilince yeni toplam yayınlanır (1 Ayran çıkarılınca 180 TL)")]
    [Trait("Kural", "B7.1"), Trait("Tur", "Entegrasyon")]
    public async Task Edit_PublishesNewTotal()
    {
        var (app, notifier) = App();
        await using var _ = app;
        var (table, order, manager) = await SubmitAsync(app, approve: true);
        var ayranItemId = order.GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("productId").GetInt32() == table.AyranId).GetProperty("id").GetInt32();

        var response = await manager.PutAsJsonAsync($"/api/orders/{order.GetProperty("id").GetInt32()}/items",
            new { items = new[] { new { orderItemId = ayranItemId, quantity = 0 } }, reason = "Müşteri ayranı istemedi." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(180.00m, notifier.Last(table.TableId).Total);
    }

    [Fact(DisplayName = "B4-M39 · Kapalı adisyonun ödemesi iptal edilince masa yeniden Occupied olur")]
    [Trait("Kural", "B4-M39"), Trait("Tur", "Entegrasyon")]
    public async Task PaymentCancel_ReopensTable()
    {
        // Verilen: 215 TL ödendi, masa boşaldı
        var (app, notifier) = App();
        await using var _ = app;
        var (table, order, manager) = await SubmitAsync(app, approve: true);
        var payment = await ReadJsonAsync(await PayAsync(manager, order.GetProperty("billId").GetInt32(), 215.00m));
        Assert.Equal(TableStatus.Empty, notifier.Last(table.TableId).Status);

        // Ne zaman
        var response = await manager.PostAsJsonAsync(
            $"/api/payments/{payment.GetProperty("payment").GetProperty("id").GetInt32()}/cancel", new { reason = "Yanlış masaya girildi." });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var last = notifier.Last(table.TableId);
        Assert.Equal(TableStatus.Occupied, last.Status);
        Assert.Equal(215.00m, last.Remaining);
    }

    /// <summary>TableStatusChanged olaylarını kaydeden sahte bildirim servisi.</summary>
    private sealed class RecordingNotifier : IRestaurantNotifier
    {
        private readonly List<TableDto> _tables = [];

        public TableDto Last(int tableId)
        {
            lock (_tables)
                return _tables.Last(t => t.Id == tableId);
        }

        public Task TableStatusChangedAsync(object table, CancellationToken ct = default)
        {
            lock (_tables)
                _tables.Add((TableDto)table);
            return Task.CompletedTask;
        }

        public Task NewOrderAsync(object order, CancellationToken ct = default) => Task.CompletedTask;
        public Task OrderStatusChangedAsync(int tableId, OrderStatusChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PaymentRecordedAsync(PaymentRecordedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task ProductAvailabilityChangedAsync(ProductAvailabilityChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task WaiterCalledAsync(WaiterCalledPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PrintJobCreatedAsync(object printJob, CancellationToken ct = default) => Task.CompletedTask;
        public Task PrintJobStatusChangedAsync(PrintJobStatusChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task SessionEndedAsync(int tableId, SessionEndedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PaymentCancelledAsync(PaymentCancelledPayload payload, CancellationToken ct = default) => Task.CompletedTask;
    }
}
