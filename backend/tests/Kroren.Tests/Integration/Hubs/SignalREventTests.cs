using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Hubs;

/// <summary>
/// Ö5: SignalR olaylarının doğru metodla, doğru veriyle çağrıldığını doğrular.
/// Her notifier metodu doğru olay adına karşılık gelir (CONTRACT.md Bölüm 7.1).
/// Grup → olay eşleşmesi RestaurantNotifier'da sabitlenmiş; burada metodun çağrılıp
/// çağrılmadığı ve verinin doğruluğu test edilir.
/// CONTRACT.md Bölüm 10.1 (SignalR satırı).
/// Sahibi: D · Haberleşme ve donanım.
/// </summary>
public class SignalREventTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    // ─── Yardımcılar ─────────────────────────────────────────────────────────

    private async Task<string> StaffTokenAsync(StaffRole role)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff
        {
            Username = $"{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}"[..24],
            FullName = $"Deneme {role}",
            Role = role,
            PasswordHash = "test-ozet",
        };
        db.Staff.Add(staff);
        await db.SaveChangesAsync();
        return factory.Services.GetRequiredService<TokenService>()
            .CreateStaffToken(staff.Id, staff.Username, role).Token;
    }

    private (WebApplicationFactory<Program> App, EventRecorder Recorder) AppWithRecorder()
    {
        var recorder = new EventRecorder();
        var app = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IRestaurantNotifier>(recorder)));
        return (app, recorder);
    }

    private static HttpClient Client(WebApplicationFactory<Program> app, string token)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage r) =>
        JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;

    // ─── PrintJobCreated → sipariş onaylanınca çağrılır ─────────────────────

    [Fact(DisplayName = "Ö5 · Sipariş onaylanınca PrintJobCreatedAsync çağrılır, doğru veri gelir")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC1"), Trait("Tur", "Entegrasyon")]
    public async Task Approve_CallsPrintJobCreated_WithCorrectData()
    {
        // Verilen
        var (app, recorder) = AppWithRecorder();
        var cashierToken = await StaffTokenAsync(StaffRole.Cashier);
        var table = await ArrangeAsync(factory);
        var order = await ReadJsonAsync(await SubmitAsync(Client(factory, table.Token), SampleOrder(table)));
        var orderId = order.GetProperty("id").GetInt32();

        // Ne zaman
        await Client(app, cashierToken).PostAsync($"/api/orders/{orderId}/approve", null);

        // O zaman — PrintJobCreated çağrıldı mı?
        Assert.Single(recorder.PrintJobCreatedCalls);
        var payload = recorder.PrintJobCreatedCalls[0];
        Assert.Equal(orderId, payload.GetProperty("orderId").GetInt32());
        Assert.Equal(table.TableNo, payload.GetProperty("tableNo").GetInt32());
        // type metin olarak gelmeli ("New"), sayı değil
        Assert.Equal("New", payload.GetProperty("type").GetString());
    }

    // ─── PrintJobStatusChanged → result bildirilince çağrılır ────────────────

    [Fact(DisplayName = "Ö5 · Fiş sonucu bildirilince PrintJobStatusChangedAsync çağrılır")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task ReportResult_CallsPrintJobStatusChanged()
    {
        // Verilen
        var (app, recorder) = AppWithRecorder();
        var cashierToken = await StaffTokenAsync(StaffRole.Cashier);
        var printerToken = await StaffTokenAsync(StaffRole.Printer);
        var table = await ArrangeAsync(factory);
        var order = await ReadJsonAsync(await SubmitAsync(Client(factory, table.Token), SampleOrder(table)));
        var orderId = order.GetProperty("id").GetInt32();

        await Client(app, cashierToken).PostAsync($"/api/orders/{orderId}/approve", null);
        recorder.Clear();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.PrintJobs.SingleAsync(j => j.OrderId == orderId);

        // Ne zaman
        await Client(app, printerToken)
            .PostAsJsonAsync($"/api/print-jobs/{job.Id}/result", new { success = true });

        // O zaman
        Assert.Single(recorder.StatusChangedCalls);
        Assert.Equal(PrintJobStatus.Printed, recorder.StatusChangedCalls[0].Status);
        Assert.Equal(orderId, recorder.StatusChangedCalls[0].OrderId);
        Assert.Equal(table.TableNo, recorder.StatusChangedCalls[0].TableNo);
    }

    // ─── PrintJobStatusChanged → Failed durumunda çağrılır ───────────────────

    [Fact(DisplayName = "Ö5 · Fiş başarısız olunca PrintJobStatusChanged Failed ile çağrılır")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task ReportResult_Failure_CallsStatusChangedWithFailed()
    {
        // Verilen
        var (app, recorder) = AppWithRecorder();
        var cashierToken = await StaffTokenAsync(StaffRole.Cashier);
        var printerToken = await StaffTokenAsync(StaffRole.Printer);
        var table = await ArrangeAsync(factory);
        var order = await ReadJsonAsync(await SubmitAsync(Client(factory, table.Token), SampleOrder(table)));
        var orderId = order.GetProperty("id").GetInt32();
        await Client(app, cashierToken).PostAsync($"/api/orders/{orderId}/approve", null);
        recorder.Clear();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.PrintJobs.SingleAsync(j => j.OrderId == orderId);

        // Ne zaman
        await Client(app, printerToken)
            .PostAsJsonAsync($"/api/print-jobs/{job.Id}/result",
                new { success = false, error = "Kağıt bitti" });

        // O zaman
        Assert.Single(recorder.StatusChangedCalls);
        Assert.Equal(PrintJobStatus.Failed, recorder.StatusChangedCalls[0].Status);
        Assert.Equal("Kağıt bitti", recorder.StatusChangedCalls[0].LastError);
    }

    // ─── Idempotent: ikinci sonuç bildirimi olay üretmez ─────────────────────

    [Fact(DisplayName = "Ö5 · Aynı sonuç iki kez bildirilince olay yayınlanmaz (idempotent)")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task ReportResult_SecondTime_NoEvent()
    {
        // Verilen
        var (app, recorder) = AppWithRecorder();
        var cashierToken = await StaffTokenAsync(StaffRole.Cashier);
        var printerToken = await StaffTokenAsync(StaffRole.Printer);
        var table = await ArrangeAsync(factory);
        var order = await ReadJsonAsync(await SubmitAsync(Client(factory, table.Token), SampleOrder(table)));
        var orderId = order.GetProperty("id").GetInt32();
        await Client(app, cashierToken).PostAsync($"/api/orders/{orderId}/approve", null);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.PrintJobs.SingleAsync(j => j.OrderId == orderId);

        await Client(app, printerToken)
            .PostAsJsonAsync($"/api/print-jobs/{job.Id}/result", new { success = true });
        recorder.Clear();

        // Ne zaman — aynı sonucu tekrar bildir
        await Client(app, printerToken)
            .PostAsJsonAsync($"/api/print-jobs/{job.Id}/result", new { success = true });

        // O zaman — olay yayınlanmamalı
        Assert.Empty(recorder.StatusChangedCalls);
    }

    // ─── Retry → iki olay yayınlanır ─────────────────────────────────────────

    [Fact(DisplayName = "Ö5 · Retry yapılınca StatusChanged ve PrintJobCreated çağrılır")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC3"), Trait("Tur", "Entegrasyon")]
    public async Task Retry_CallsBothEvents()
    {
        // Verilen
        var (app, recorder) = AppWithRecorder();
        var cashierToken = await StaffTokenAsync(StaffRole.Cashier);
        var printerToken = await StaffTokenAsync(StaffRole.Printer);
        var table = await ArrangeAsync(factory);
        var order = await ReadJsonAsync(await SubmitAsync(Client(factory, table.Token), SampleOrder(table)));
        var orderId = order.GetProperty("id").GetInt32();
        await Client(app, cashierToken).PostAsync($"/api/orders/{orderId}/approve", null);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.PrintJobs.SingleAsync(j => j.OrderId == orderId);

        await Client(app, printerToken)
            .PostAsJsonAsync($"/api/print-jobs/{job.Id}/result",
                new { success = false, error = "Kağıt bitti" });
        recorder.Clear();

        // Ne zaman
        await Client(app, cashierToken)
            .PostAsync($"/api/print-jobs/{job.Id}/retry", null);

        // O zaman — iki olay
        Assert.Single(recorder.StatusChangedCalls);
        Assert.Equal(PrintJobStatus.Pending, recorder.StatusChangedCalls[0].Status);
        Assert.Single(recorder.PrintJobCreatedCalls);
    }

    // ─── ReceiveNewOrder → yeni sipariş gelince çağrılır ─────────────────────

    [Fact(DisplayName = "Ö5 · Müşteri sipariş gönderince NewOrderAsync çağrılır")]
    [Trait("Hikaye", "H5"), Trait("Tur", "Entegrasyon")]
    public async Task SubmitOrder_CallsNewOrderAsync()
    {
        // Verilen
        var (app, recorder) = AppWithRecorder();
        var table = await ArrangeAsync(factory);

        // Ne zaman
        await SubmitAsync(Client(app, table.Token), SampleOrder(table));

        // O zaman
        Assert.Single(recorder.NewOrderCalls);
    }

    // ─── Enum'lar metin olarak gider ─────────────────────────────────────────

    [Fact(DisplayName = "Ö5 · PrintJobCreated payload'unda type ve status metin olarak gelir")]
    [Trait("Hikaye", "H6"), Trait("Tur", "Entegrasyon")]
    public async Task PrintJobCreated_EnumsAreStrings()
    {
        // Verilen
        var (app, recorder) = AppWithRecorder();
        var cashierToken = await StaffTokenAsync(StaffRole.Cashier);
        var table = await ArrangeAsync(factory);
        var order = await ReadJsonAsync(await SubmitAsync(Client(factory, table.Token), SampleOrder(table)));
        var orderId = order.GetProperty("id").GetInt32();

        // Ne zaman
        await Client(app, cashierToken).PostAsync($"/api/orders/{orderId}/approve", null);

        // O zaman
        Assert.Single(recorder.PrintJobCreatedCalls);
        var payload = recorder.PrintJobCreatedCalls[0];
        // type metin ("New") olmalı, sayı (0) değil — CONTRACT Bölüm 1
        Assert.Equal(JsonValueKind.String, payload.GetProperty("type").ValueKind);
        Assert.Equal("New", payload.GetProperty("type").GetString());
    }

    // ─── OrderStatusChanged → onay/ret sonrası çağrılır ─────────────────────

    [Fact(DisplayName = "Ö5 · Sipariş onaylanınca OrderStatusChangedAsync çağrılır")]
    [Trait("Hikaye", "H3"), Trait("Tur", "Entegrasyon")]
    public async Task Approve_CallsOrderStatusChanged()
    {
        // Verilen
        var (app, recorder) = AppWithRecorder();
        var cashierToken = await StaffTokenAsync(StaffRole.Cashier);
        var table = await ArrangeAsync(factory);
        var order = await ReadJsonAsync(await SubmitAsync(Client(factory, table.Token), SampleOrder(table)));
        var orderId = order.GetProperty("id").GetInt32();

        // Ne zaman
        await Client(app, cashierToken).PostAsync($"/api/orders/{orderId}/approve", null);

        // O zaman
        Assert.True(recorder.OrderStatusChangedCalls.Any(p =>
            p.OrderId == orderId && p.Status == OrderStatus.Approved));
    }

    // ─── Olay kaydedici ───────────────────────────────────────────────────────

    private sealed class EventRecorder : IRestaurantNotifier
    {
        private readonly List<JsonElement> _printJobCreated = [];
        private readonly List<PrintJobStatusChangedPayload> _statusChanged = [];
        private readonly List<object> _newOrder = [];
        private readonly List<OrderStatusChangedPayload> _orderStatusChanged = [];

        public List<JsonElement> PrintJobCreatedCalls
        {
            get { lock (_printJobCreated) return [.. _printJobCreated]; }
        }

        public List<PrintJobStatusChangedPayload> StatusChangedCalls
        {
            get { lock (_statusChanged) return [.. _statusChanged]; }
        }

        public List<object> NewOrderCalls
        {
            get { lock (_newOrder) return [.. _newOrder]; }
        }

        public List<OrderStatusChangedPayload> OrderStatusChangedCalls
        {
            get { lock (_orderStatusChanged) return [.. _orderStatusChanged]; }
        }

        public void Clear()
        {
            lock (_printJobCreated) _printJobCreated.Clear();
            lock (_statusChanged) _statusChanged.Clear();
            lock (_newOrder) _newOrder.Clear();
            lock (_orderStatusChanged) _orderStatusChanged.Clear();
        }

        public Task PrintJobCreatedAsync(object printJob, CancellationToken ct = default)
        {
            var json = JsonSerializer.SerializeToElement(printJob);
            lock (_printJobCreated) _printJobCreated.Add(json);
            return Task.CompletedTask;
        }

        public Task PrintJobStatusChangedAsync(PrintJobStatusChangedPayload payload, CancellationToken ct = default)
        {
            lock (_statusChanged) _statusChanged.Add(payload);
            return Task.CompletedTask;
        }

        public Task NewOrderAsync(object order, CancellationToken ct = default)
        {
            lock (_newOrder) _newOrder.Add(order);
            return Task.CompletedTask;
        }

        public Task OrderStatusChangedAsync(int tableId, OrderStatusChangedPayload payload, CancellationToken ct = default)
        {
            lock (_orderStatusChanged) _orderStatusChanged.Add(payload);
            return Task.CompletedTask;
        }

        public Task PaymentRecordedAsync(PaymentRecordedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task TableStatusChangedAsync(object table, CancellationToken ct = default) => Task.CompletedTask;
        public Task ProductAvailabilityChangedAsync(ProductAvailabilityChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task WaiterCalledAsync(WaiterCalledPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task SessionEndedAsync(int tableId, SessionEndedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PaymentCancelledAsync(PaymentCancelledPayload payload, CancellationToken ct = default) => Task.CompletedTask;
    }
}
