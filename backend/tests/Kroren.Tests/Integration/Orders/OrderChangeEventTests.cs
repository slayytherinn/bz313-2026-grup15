using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Orders;

/// <summary>
/// Sipariş düzeltmesi ve iptalinde OrderStatusChanged olayı (CONTRACT Bölüm 7.1: onay, ret, iptal, düzeltme).
/// Olay gönderilmezse öbür kasanın ekranında siparişin eski hâli kalır.
/// </summary>
public class OrderChangeEventTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _lastTableNo = 1300;

    private static LocalizedText Tr(string text) => new() { Tr = text };

    /// <summary>Sipariş: 2 Mercimek (90) + 1 Ayran (35) = 215 TL.</summary>
    private sealed record Arranged(int OrderId, int TableId, int TableNo, int AyranItemId);

    private static async Task<Arranged> ArrangeAsync(WebApplicationFactory<Program> app, bool approved = true, bool ayranTransferred = false)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;

        var table = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N") };
        var category = new Category { Name = Tr("Test kategorisi"), SortOrder = 1 };
        var soup = new Product { Category = category, Name = Tr("Mercimek Çorbası"), Price = 90.00m };
        var ayran = new Product { Category = category, Name = Tr("Ayran"), Price = 35.00m };
        var cashier = new Staff { Username = $"kasa.{Guid.NewGuid():N}"[..20], FullName = "Ayşe Kaya", Role = StaffRole.Cashier, PasswordHash = "test-ozet" };
        var bill = new Bill { Table = table, OpenedAt = now };
        var order = new Order { Bill = bill, CreatedAt = now, IdempotencyKey = Guid.NewGuid().ToString() };
        if (approved)
        {
            order.Status = OrderStatus.Approved;
            order.DecidedAt = now;
            order.DecidedBy = cashier;
        }
        var ayranItem = new OrderItem { Bill = bill, Product = ayran, ProductNameTr = "Ayran", UnitPrice = 35.00m, Quantity = 1 };
        order.Items.Add(new OrderItem { Bill = bill, Product = soup, ProductNameTr = "Mercimek Çorbası", UnitPrice = 90.00m, Quantity = 2 });
        order.Items.Add(ayranItem);
        db.Orders.Add(order);

        if (ayranTransferred)
        {
            var other = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N") };
            ayranItem.Bill = new Bill { Table = other, OpenedAt = now };
        }

        await db.SaveChangesAsync();
        return new Arranged(order.Id, table.Id, table.No, ayranItem.Id);
    }

    private static async Task<HttpClient> CashierAsync(WebApplicationFactory<Program> app)
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff { Username = $"kasiyer.{Guid.NewGuid():N}"[..24], FullName = "Deneme Kasiyer", Role = StaffRole.Cashier, PasswordHash = "test-ozet" };
        db.Staff.Add(staff);
        await db.SaveChangesAsync();

        var client = app.CreateClient();
        var token = app.Services.GetRequiredService<TokenService>().CreateStaffToken(staff.Id, staff.Username, StaffRole.Cashier).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private (WebApplicationFactory<Program> App, RecordingNotifier Notifier) AppWithRecordingNotifier()
    {
        var notifier = new RecordingNotifier();
        var app = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IRestaurantNotifier>(notifier)));
        return (app, notifier);
    }

    private static Task<HttpResponseMessage> RemoveAyranAsync(HttpClient client, Arranged a) =>
        client.PutAsJsonAsync($"/api/orders/{a.OrderId}/items", new
        {
            items = new[] { new { orderItemId = a.AyranItemId, quantity = 0 } },
            reason = "Müşteri ayranı istemedi.",
        });

    [Fact(DisplayName = "H10 AC1 · Onaylı sipariş düzeltilince OrderStatusChanged gönderilir (Approved, fiş Pending)")]
    [Trait("Hikaye", "H10"), Trait("AC", "AC1"), Trait("Kural", "B7.1"), Trait("Tur", "Entegrasyon")]
    public async Task EditApprovedOrder_SendsOrderStatusChanged()
    {
        // Verilen
        var (app, notifier) = AppWithRecordingNotifier();
        await using var _ = app;
        var a = await ArrangeAsync(app);
        var cashier = await CashierAsync(app);

        // Ne zaman
        var response = await RemoveAyranAsync(cashier, a);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (tableId, payload) = Assert.Single(notifier.StatusChanges);
        Assert.Equal(a.TableId, tableId);
        Assert.Equal(new OrderStatusChangedPayload(a.OrderId, a.TableNo, OrderStatus.Approved, PrintJobStatus.Pending), payload);
    }

    [Fact(DisplayName = "H10 · Onay bekleyen sipariş düzeltilince de OrderStatusChanged gönderilir (fiş yok)")]
    [Trait("Hikaye", "H10"), Trait("Kural", "B7.1"), Trait("Tur", "Entegrasyon")]
    public async Task EditPendingOrder_SendsOrderStatusChanged()
    {
        // Verilen
        var (app, notifier) = AppWithRecordingNotifier();
        await using var _ = app;
        var a = await ArrangeAsync(app, approved: false);
        var cashier = await CashierAsync(app);

        // Ne zaman
        var response = await RemoveAyranAsync(cashier, a);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (_, payload) = Assert.Single(notifier.StatusChanges);
        Assert.Equal(new OrderStatusChangedPayload(a.OrderId, a.TableNo, OrderStatus.PendingApproval, null), payload);
    }

    [Fact(DisplayName = "B4-M35 · Aktarılmış satır yüzünden Approved kalan kısmi iptalde de OrderStatusChanged gönderilir")]
    [Trait("Kural", "B4-M35"), Trait("Tur", "Entegrasyon")]
    public async Task PartialCancel_SendsOrderStatusChanged()
    {
        // Verilen: Ayran başka masaya aktarılmış
        var (app, notifier) = AppWithRecordingNotifier();
        await using var _ = app;
        var a = await ArrangeAsync(app, ayranTransferred: true);
        var cashier = await CashierAsync(app);

        // Ne zaman
        var response = await cashier.PostAsJsonAsync($"/api/orders/{a.OrderId}/cancel", new { reason = "Müşteri masadan kalktı." });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (_, payload) = Assert.Single(notifier.StatusChanges);
        Assert.Equal(new OrderStatusChangedPayload(a.OrderId, a.TableNo, OrderStatus.Approved, PrintJobStatus.Pending), payload);
    }

    [Fact(DisplayName = "B4-M35 · Tümden iptalde OrderStatusChanged Cancelled olarak gönderilir")]
    [Trait("Kural", "B4-M35"), Trait("Tur", "Entegrasyon")]
    public async Task FullCancel_SendsCancelled()
    {
        var (app, notifier) = AppWithRecordingNotifier();
        await using var _ = app;
        var a = await ArrangeAsync(app);
        var cashier = await CashierAsync(app);

        var response = await cashier.PostAsJsonAsync($"/api/orders/{a.OrderId}/cancel", new { reason = "Müşteri masadan kalktı." });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var (_, payload) = Assert.Single(notifier.StatusChanges);
        Assert.Equal(new OrderStatusChangedPayload(a.OrderId, a.TableNo, OrderStatus.Cancelled, PrintJobStatus.Pending), payload);
    }

    /// <summary>Gönderilen OrderStatusChanged olaylarını kaydeden sahte bildirim servisi.</summary>
    private sealed class RecordingNotifier : IRestaurantNotifier
    {
        public List<(int TableId, OrderStatusChangedPayload Payload)> StatusChanges { get; } = [];

        public Task OrderStatusChangedAsync(int tableId, OrderStatusChangedPayload payload, CancellationToken ct = default)
        {
            lock (StatusChanges)
                StatusChanges.Add((tableId, payload));
            return Task.CompletedTask;
        }

        public Task NewOrderAsync(object order, CancellationToken ct = default) => Task.CompletedTask;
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
