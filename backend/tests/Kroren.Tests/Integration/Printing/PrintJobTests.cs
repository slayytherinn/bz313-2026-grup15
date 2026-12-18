using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Kroren.Tests.Integration.Orders;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Printing;

/// <summary>
/// GET /api/print-jobs, POST /api/print-jobs/{id}/result, POST /api/print-jobs/{id}/retry
/// CONTRACT.md Bölüm 8, Bölüm 8.2.
/// Sahibi: D · Haberleşme ve donanım.
/// </summary>
public class PrintJobTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    // ─── Yardımcılar ─────────────────────────────────────────────────────────

    private (WebApplicationFactory<Program> App, PrintingNotifier Notifier) AppWithNotifier()
    {
        var notifier = new PrintingNotifier();
        var app = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.AddSingleton<IRestaurantNotifier>(notifier)));
        return (app, notifier);
    }

    private async Task<HttpClient> PrinterClientAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff
        {
            Username = $"yazici.{Guid.NewGuid():N}"[..24],
            FullName = "Yazıcı",
            Role = StaffRole.Printer,
            PasswordHash = "test-ozet",
        };
        db.Staff.Add(staff);
        await db.SaveChangesAsync();
        var token = factory.Services.GetRequiredService<TokenService>()
            .CreateStaffToken(staff.Id, staff.Username, StaffRole.Printer).Token;
        return Client(factory, token);
    }

    private async Task<HttpClient> CashierClientAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff
        {
            Username = $"kasa.{Guid.NewGuid():N}"[..24],
            FullName = "Kasiyer",
            Role = StaffRole.Cashier,
            PasswordHash = "test-ozet",
        };
        db.Staff.Add(staff);
        await db.SaveChangesAsync();
        var token = factory.Services.GetRequiredService<TokenService>()
            .CreateStaffToken(staff.Id, staff.Username, StaffRole.Cashier).Token;
        return Client(factory, token);
    }

    private async Task<HttpClient> WaiterClientAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff
        {
            Username = $"garson.{Guid.NewGuid():N}"[..24],
            FullName = "Garson",
            Role = StaffRole.Waiter,
            PasswordHash = "test-ozet",
        };
        db.Staff.Add(staff);
        await db.SaveChangesAsync();
        var token = factory.Services.GetRequiredService<TokenService>()
            .CreateStaffToken(staff.Id, staff.Username, StaffRole.Waiter).Token;
        return Client(factory, token);
    }

    /// <summary>Onaylanmış bir sipariş oluşturur → PrintJob.Pending durumunda.</summary>
    private async Task<int> PendingJobAsync()
    {
        var table = await ArrangeAsync(factory);
        var order = await ReadJsonAsync(await SubmitAsync(Client(factory, table.Token), SampleOrder(table)));
        var orderId = order.GetProperty("id").GetInt32();

        var cashier = await CashierClientAsync();
        var approve = await cashier.PostAsync($"/api/orders/{orderId}/approve", null);
        approve.EnsureSuccessStatusCode();

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.PrintJobs.SingleAsync(j => j.OrderId == orderId);
        return job.Id;
    }

    // ─── GET /api/print-jobs ──────────────────────────────────────────────────

    [Fact(DisplayName = "H6 · GET /api/print-jobs → 200, Pending işler listelenir")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC1"), Trait("Tur", "Entegrasyon")]
    public async Task GetJobs_ReturnsPendingList()
    {
        // Verilen
        var jobId = await PendingJobAsync();
        var printer = await PrinterClientAsync();

        // Ne zaman
        var response = await printer.GetAsync("/api/print-jobs?status=Pending");

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var jobs = await ReadJsonAsync(response);
        Assert.True(jobs.GetArrayLength() >= 1);
        // Payload doğrudan dönüyor; yazıcı tableNo ve lines'ı en üst düzeyde görür.
        Assert.Contains(jobs.EnumerateArray(), j => j.GetProperty("id").GetInt32() == jobId);
    }

    [Fact(DisplayName = "H6 · GET /api/print-jobs → 401 token yok")]
    [Trait("Hikaye", "H6"), Trait("Tur", "Entegrasyon")]
    public async Task GetJobs_WithoutToken_Returns401()
    {
        var client = factory.CreateClient();
        var response = await client.GetAsync("/api/print-jobs?status=Pending");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H6 · GET /api/print-jobs → 403 Printer değil")]
    [Trait("Hikaye", "H6"), Trait("Tur", "Entegrasyon")]
    public async Task GetJobs_WithCashier_Returns403()
    {
        var cashier = await CashierClientAsync();
        var response = await cashier.GetAsync("/api/print-jobs?status=Pending");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ─── POST /api/print-jobs/{id}/result ────────────────────────────────────

    [Fact(DisplayName = "H6 AC2 · Pending + success:true → 200, Printed, olay yayınlanır")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task ReportResult_SuccessOnPending_ReturnsPrinted()
    {
        // Verilen
        var (app, notifier) = AppWithNotifier();
        var jobId = await PendingJobAsync();
        var printer = await PrinterClientAsync();
        printer = Client(app, printer.DefaultRequestHeaders.Authorization!.Parameter!);

        // Ne zaman
        var response = await printer.PostAsJsonAsync($"/api/print-jobs/{jobId}/result",
            new { success = true });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.PrintJobs.FindAsync(jobId);
        Assert.Equal(PrintJobStatus.Printed, job!.Status);
        Assert.NotNull(job.PrintedAt);
        Assert.Equal(1, job.Attempts);

        Assert.Single(notifier.StatusChangedEvents);
        Assert.Equal(PrintJobStatus.Printed, notifier.StatusChangedEvents[0].Status);
    }

    [Fact(DisplayName = "H6 AC2 · Pending + success:false → 200, Failed, olay yayınlanır")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task ReportResult_FailureOnPending_ReturnsFailed()
    {
        // Verilen
        var (app, notifier) = AppWithNotifier();
        var jobId = await PendingJobAsync();
        var printer = await PrinterClientAsync();
        printer = Client(app, printer.DefaultRequestHeaders.Authorization!.Parameter!);

        // Ne zaman
        var response = await printer.PostAsJsonAsync($"/api/print-jobs/{jobId}/result",
            new { success = false, error = "Kağıt bitti" });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.PrintJobs.FindAsync(jobId);
        Assert.Equal(PrintJobStatus.Failed, job!.Status);
        Assert.Equal("Kağıt bitti", job.LastError);
        Assert.Equal(1, job.Attempts);

        Assert.Single(notifier.StatusChangedEvents);
        Assert.Equal(PrintJobStatus.Failed, notifier.StatusChangedEvents[0].Status);
    }

    [Fact(DisplayName = "H6 AC2 · Printed + success:true (idempotent) → 200, olay yayınlanmaz")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task ReportResult_SuccessAgainOnPrinted_Returns200NoEvent()
    {
        // Verilen — önce başarılı bildir
        var (app, notifier) = AppWithNotifier();
        var jobId = await PendingJobAsync();
        var token = (await PrinterClientAsync()).DefaultRequestHeaders.Authorization!.Parameter!;
        var printer = Client(app, token);
        await printer.PostAsJsonAsync($"/api/print-jobs/{jobId}/result", new { success = true });
        notifier.Clear();

        // Ne zaman — aynı sonucu tekrar bildir
        var response = await printer.PostAsJsonAsync($"/api/print-jobs/{jobId}/result",
            new { success = true });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(notifier.StatusChangedEvents);
    }

    [Fact(DisplayName = "H6 AC2 · Printed + success:false → 409 PRINT_JOB_NOT_PENDING")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task ReportResult_FailureOnPrinted_Returns409()
    {
        // Verilen — önce başarılı bildir
        var jobId = await PendingJobAsync();
        var printer = await PrinterClientAsync();
        await printer.PostAsJsonAsync($"/api/print-jobs/{jobId}/result", new { success = true });

        // Ne zaman — çelişen sonuç
        var response = await printer.PostAsJsonAsync($"/api/print-jobs/{jobId}/result",
            new { success = false, error = "hata" });

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("PRINT_JOB_NOT_PENDING", body.GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H6 · POST /api/print-jobs/{id}/result → 404 iş yok")]
    [Trait("Hikaye", "H6"), Trait("Tur", "Entegrasyon")]
    public async Task ReportResult_JobNotFound_Returns404()
    {
        var printer = await PrinterClientAsync();
        var response = await printer.PostAsJsonAsync("/api/print-jobs/99999/result",
            new { success = true });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact(DisplayName = "H6 · POST /api/print-jobs/{id}/result → 401 token yok")]
    [Trait("Hikaye", "H6"), Trait("Tur", "Entegrasyon")]
    public async Task ReportResult_WithoutToken_Returns401()
    {
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/print-jobs/1/result",
            new { success = true });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H6 · POST /api/print-jobs/{id}/result → 403 Cashier değil Printer")]
    [Trait("Hikaye", "H6"), Trait("Tur", "Entegrasyon")]
    public async Task ReportResult_WithCashier_Returns403()
    {
        var cashier = await CashierClientAsync();
        var response = await cashier.PostAsJsonAsync("/api/print-jobs/1/result",
            new { success = true });
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ─── POST /api/print-jobs/{id}/retry ─────────────────────────────────────

    [Fact(DisplayName = "H6 AC3 · Failed + retry → 200, Pending, iki olay yayınlanır")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC3"), Trait("Tur", "Entegrasyon")]
    public async Task Retry_OnFailed_ReturnsPending()
    {
        // Verilen — önce Failed yap
        var (app, notifier) = AppWithNotifier();
        var jobId = await PendingJobAsync();
        var printerToken = (await PrinterClientAsync()).DefaultRequestHeaders.Authorization!.Parameter!;
        var cashierToken = (await CashierClientAsync()).DefaultRequestHeaders.Authorization!.Parameter!;

        var printer = Client(app, printerToken);
        var cashier = Client(app, cashierToken);

        await printer.PostAsJsonAsync($"/api/print-jobs/{jobId}/result",
            new { success = false, error = "Kağıt bitti" });
        notifier.Clear();

        // Ne zaman
        var response = await cashier.PostAsync($"/api/print-jobs/{jobId}/retry", null);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.PrintJobs.FindAsync(jobId);
        Assert.Equal(PrintJobStatus.Pending, job!.Status);
        Assert.Equal("Kağıt bitti", job.LastError);  // LastError korunur
        Assert.Equal(1, job.Attempts);                // Attempts değişmez

        Assert.Single(notifier.StatusChangedEvents);
        Assert.Single(notifier.JobCreatedEvents);
    }

    [Fact(DisplayName = "H6 AC3 · Pending + retry → 409 PRINT_JOB_NOT_FAILED")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC3"), Trait("Tur", "Entegrasyon")]
    public async Task Retry_OnPending_Returns409()
    {
        var jobId = await PendingJobAsync();
        var cashier = await CashierClientAsync();
        var response = await cashier.PostAsync($"/api/print-jobs/{jobId}/retry", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("PRINT_JOB_NOT_FAILED", body.GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H6 · POST /api/print-jobs/{id}/retry → 404 iş yok")]
    [Trait("Hikaye", "H6"), Trait("Tur", "Entegrasyon")]
    public async Task Retry_JobNotFound_Returns404()
    {
        var cashier = await CashierClientAsync();
        var response = await cashier.PostAsync("/api/print-jobs/99999/retry", null);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact(DisplayName = "H6 · POST /api/print-jobs/{id}/retry → 401 token yok")]
    [Trait("Hikaye", "H6"), Trait("Tur", "Entegrasyon")]
    public async Task Retry_WithoutToken_Returns401()
    {
        var client = factory.CreateClient();
        var response = await client.PostAsync("/api/print-jobs/1/retry", null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H6 · POST /api/print-jobs/{id}/retry → 403 Waiter değil Cashier/Manager")]
    [Trait("Hikaye", "H6"), Trait("Tur", "Entegrasyon")]
    public async Task Retry_WithWaiter_Returns403()
    {
        var waiter = await WaiterClientAsync();
        var response = await waiter.PostAsync("/api/print-jobs/1/retry", null);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ─── Olay kaydedici ───────────────────────────────────────────────────────

    private sealed class PrintingNotifier : IRestaurantNotifier
    {
        private readonly List<PrintJobStatusChangedPayload> _statusChanged = [];
        private readonly List<object> _jobCreated = [];

        public List<PrintJobStatusChangedPayload> StatusChangedEvents
        {
            get { lock (_statusChanged) return [.. _statusChanged]; }
        }

        public List<object> JobCreatedEvents
        {
            get { lock (_jobCreated) return [.. _jobCreated]; }
        }

        public void Clear()
        {
            lock (_statusChanged) _statusChanged.Clear();
            lock (_jobCreated) _jobCreated.Clear();
        }

        public Task PrintJobStatusChangedAsync(PrintJobStatusChangedPayload payload, CancellationToken ct = default)
        {
            lock (_statusChanged) _statusChanged.Add(payload);
            return Task.CompletedTask;
        }

        public Task PrintJobCreatedAsync(object printJob, CancellationToken ct = default)
        {
            lock (_jobCreated) _jobCreated.Add(printJob);
            return Task.CompletedTask;
        }

        public Task NewOrderAsync(object order, CancellationToken ct = default) => Task.CompletedTask;
        public Task OrderStatusChangedAsync(int tableId, OrderStatusChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PaymentRecordedAsync(PaymentRecordedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task TableStatusChangedAsync(object table, CancellationToken ct = default) => Task.CompletedTask;
        public Task ProductAvailabilityChangedAsync(ProductAvailabilityChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task WaiterCalledAsync(WaiterCalledPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task SessionEndedAsync(int tableId, SessionEndedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PaymentCancelledAsync(PaymentCancelledPayload payload, CancellationToken ct = default) => Task.CompletedTask;
    }

    // ─── GET /api/print-jobs/failed ──────────────────────────────────────────

    [Fact(DisplayName = "H6 · GET /api/print-jobs/failed → 200, Failed işler listelenir")]
    [Trait("Hikaye", "H6"), Trait("Tur", "Entegrasyon")]
    public async Task GetFailedJobs_ReturnsList()
    {
        // Verilen — Failed bir iş oluştur
        var jobId = await PendingJobAsync();
        var printer = await PrinterClientAsync();
        await printer.PostAsJsonAsync($"/api/print-jobs/{jobId}/result",
            new { success = false, error = "Kağıt bitti" });

        var cashier = await CashierClientAsync();

        // Ne zaman
        var response = await cashier.GetAsync("/api/print-jobs/failed");

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var jobs = await ReadJsonAsync(response);
        Assert.True(jobs.GetArrayLength() >= 1);
        Assert.Contains(jobs.EnumerateArray(), j => j.GetProperty("printJobId").GetInt32() == jobId);
        Assert.Contains(jobs.EnumerateArray(), j => j.GetProperty("lastError").GetString() == "Kağıt bitti");
    }

    [Fact(DisplayName = "H6 · GET /api/print-jobs/failed → 401 token yok")]
    [Trait("Hikaye", "H6"), Trait("Tur", "Entegrasyon")]
    public async Task GetFailedJobs_WithoutToken_Returns401()
    {
        var client = factory.CreateClient();
        var response = await client.GetAsync("/api/print-jobs/failed");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H6 · GET /api/print-jobs/failed → 403 Printer erişemez")]
    [Trait("Hikaye", "H6"), Trait("Tur", "Entegrasyon")]
    public async Task GetFailedJobs_WithPrinter_Returns403()
    {
        var printer = await PrinterClientAsync();
        var response = await printer.GetAsync("/api/print-jobs/failed");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static HttpClient Client(WebApplicationFactory<Program> app, string token)
    {
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
