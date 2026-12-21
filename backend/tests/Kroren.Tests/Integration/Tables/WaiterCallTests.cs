using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Features.Tables;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Tables;

/// <summary>
/// Garson çağırma uç noktaları (CONTRACT Bölüm 5.3 ve 5.4, B5).
/// Her test kendi masasını ve kendi personelini oluşturur; deneme verisine (garson1, yazici...) bağlı değildir.
/// </summary>
public sealed class WaiterCallTests : IClassFixture<KrorenApiFactory>
{
    // API enum'ları metin olarak gönderir ("Open", "Closed"); okurken de aynı ayar gerekir.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly KrorenApiFactory _factory;

    public WaiterCallTests(KrorenApiFactory factory)
    {
        _factory = factory;
    }

    /// <summary>Veritabanına verilen rolde yeni bir personel ekler ve onun adına giriş yapmış bir istemci döner.</summary>
    private async Task<HttpClient> CreateStaffClientAsync(StaffRole role, WebApplicationFactory<Program>? app = null)
    {
        using var scope = _factory.Services.CreateScope();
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

        var token = scope.ServiceProvider.GetRequiredService<TokenService>()
            .CreateStaffToken(staff.Id, staff.Username, role).Token;

        var client = (app ?? _factory).CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Her çağrı yeni bir masa ve açık masa oturumu açar; testler birbirinin çağrısını görmez.</summary>
    private async Task<HttpClient> CreateTableSessionClientAsync()
    {
        var table = await ArrangeAsync(_factory);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", table.Token);
        return client;
    }

    /// <summary>Olayları kaydeden sahte bildirimciyle çalışan uygulama (TableStatusChangedTests ile aynı yöntem).</summary>
    private (WebApplicationFactory<Program> App, RecordingNotifier Notifier) AppWithNotifier()
    {
        var notifier = new RecordingNotifier();
        var app = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IRestaurantNotifier>(notifier)));
        return (app, notifier);
    }

    /// <summary>Masa oturumuyla çağrı gönderir, beklenen durum kodunu doğrular ve yanıtı döner.</summary>
    private static async Task<WaiterCallDto> CreateCallAsync(HttpClient tableClient, HttpStatusCode expected)
    {
        var response = await tableClient.PostAsync("/api/public/waiter-calls", null);
        Assert.Equal(expected, response.StatusCode);
        var call = await response.Content.ReadFromJsonAsync<WaiterCallDto>(JsonOptions);
        Assert.NotNull(call);
        return call;
    }

    [Fact(DisplayName = "B5.1 · Oturumsuz garson çağırma 401 döner")]
    [Trait("Kural", "B5-1"), Trait("Tur", "Entegrasyon")]
    public async Task CreateWaiterCall_WithoutSession_Returns401()
    {
        // Verilen
        var client = _factory.CreateClient();

        // Ne zaman
        var response = await client.PostAsync("/api/public/waiter-calls", null);

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "B5.1 · Açık çağrı yokken 201, varken 200 döner ve aynı çağrıyı verir")]
    [Trait("Kural", "B5-1"), Trait("Tur", "Entegrasyon")]
    public async Task CreateWaiterCall_FirstReturns201_SecondReturns200()
    {
        // Verilen
        var tableClient = await CreateTableSessionClientAsync();

        // Ne zaman (ilk çağrı)
        var firstResponse = await tableClient.PostAsync("/api/public/waiter-calls", null);

        // O zaman
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var firstCall = await firstResponse.Content.ReadFromJsonAsync<WaiterCallDto>(JsonOptions);
        Assert.NotNull(firstCall);
        Assert.Equal(WaiterCallStatus.Open, firstCall.Status);

        // Ne zaman (ikinci çağrı)
        var secondResponse = await tableClient.PostAsync("/api/public/waiter-calls", null);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        var secondCall = await secondResponse.Content.ReadFromJsonAsync<WaiterCallDto>(JsonOptions);
        Assert.NotNull(secondCall);
        Assert.Equal(firstCall.CallId, secondCall.CallId);
    }

    [Fact(DisplayName = "B5.3 · Giriş yapmadan garson çağrıları listelenemez (401)")]
    [Trait("Kural", "B5-3"), Trait("Tur", "Entegrasyon")]
    public async Task ListWaiterCalls_WithoutAuth_Returns401()
    {
        // Verilen
        var client = _factory.CreateClient();

        // Ne zaman
        var response = await client.GetAsync("/api/waiter-calls?status=Open");

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "B5.3 · Printer rolü garson çağrılarını listeleyemez (403)")]
    [Trait("Kural", "B5-3"), Trait("Tur", "Entegrasyon")]
    public async Task ListWaiterCalls_PrinterRole_Returns403()
    {
        // Verilen
        var printerClient = await CreateStaffClientAsync(StaffRole.Printer);

        // Ne zaman
        var response = await printerClient.GetAsync("/api/waiter-calls?status=Open");

        // O zaman
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact(DisplayName = "B5.3 · Garson açık çağrıları listeler ve kapatır (200)")]
    [Trait("Kural", "B5-3"), Trait("Tur", "Entegrasyon")]
    public async Task ListAndCloseWaiterCall_AsWaiter_Returns200()
    {
        // Verilen
        var tableClient = await CreateTableSessionClientAsync();
        var createResponse = await tableClient.PostAsync("/api/public/waiter-calls", null);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var created = await createResponse.Content.ReadFromJsonAsync<WaiterCallDto>(JsonOptions);
        Assert.NotNull(created);

        var waiterClient = await CreateStaffClientAsync(StaffRole.Waiter);

        // Ne zaman (listele)
        var listResponse = await waiterClient.GetAsync("/api/waiter-calls?status=Open");

        // O zaman
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var list = await listResponse.Content.ReadFromJsonAsync<List<WaiterCallDto>>(JsonOptions);
        Assert.NotNull(list);
        Assert.Contains(list, c => c.CallId == created.CallId);

        // Ne zaman (kapat)
        var closeResponse = await waiterClient.PostAsync($"/api/waiter-calls/{created.CallId}/close", null);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, closeResponse.StatusCode);
        var closed = await closeResponse.Content.ReadFromJsonAsync<WaiterCallDto>(JsonOptions);
        Assert.NotNull(closed);
        Assert.Equal(WaiterCallStatus.Closed, closed.Status);
        Assert.NotNull(closed.ClosedAt);
    }

    [Fact(DisplayName = "B5.3 · Olmayan garson çağrısını kapatma 404 döner")]
    [Trait("Kural", "B5-3"), Trait("Tur", "Entegrasyon")]
    public async Task CloseWaiterCall_NotFound_Returns404()
    {
        // Verilen
        var waiterClient = await CreateStaffClientAsync(StaffRole.Waiter);

        // Ne zaman
        var response = await waiterClient.PostAsync("/api/waiter-calls/999999/close", null);

        // O zaman
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact(DisplayName = "B5.1 · Yanıtta çağrı numarası callId alanıyla gelir (WaiterCalled olayıyla aynı ad)")]
    [Trait("Kural", "B5-1"), Trait("Tur", "Entegrasyon")]
    public async Task CreateWaiterCall_Response_UsesCallIdField()
    {
        // Verilen
        var tableClient = await CreateTableSessionClientAsync();

        // Ne zaman
        var response = await tableClient.PostAsync("/api/public/waiter-calls", null);

        // O zaman
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.True(body.TryGetProperty("callId", out var callId));
        Assert.True(callId.GetInt32() > 0);
        Assert.False(body.TryGetProperty("id", out _));
    }

    [Fact(DisplayName = "B5.1 · Aynı masadan aynı anda gelen iki çağrı tek açık çağrı oluşturur; WaiterCalled bir kez gider")]
    [Trait("Kural", "B5-1"), Trait("Tur", "Entegrasyon")]
    public async Task ConcurrentCalls_CreateSingleOpenCall()
    {
        // Verilen: masanın açık çağrısı yok
        var (app, notifier) = AppWithNotifier();
        await using var _ = app;
        var table = await ArrangeAsync(_factory);
        var tableClient = Client(app, table.Token);

        // Ne zaman: iki istek aynı anda
        var responses = await Task.WhenAll(
            tableClient.PostAsync("/api/public/waiter-calls", null),
            tableClient.PostAsync("/api/public/waiter-calls", null));

        // O zaman: biri 201, diğeri 200 döner (ux_waiter_calls_table_open'a takılan istek açık olanı verir)
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var first = await responses[0].Content.ReadFromJsonAsync<WaiterCallDto>(JsonOptions);
        var second = await responses[1].Content.ReadFromJsonAsync<WaiterCallDto>(JsonOptions);
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(first.CallId, second.CallId);
        Assert.Equal(WaiterCallStatus.Open, first.Status);

        // Veritabanında tek açık çağrı vardır
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(1, await db.WaiterCalls.CountAsync(w => w.TableId == table.TableId));
            Assert.Equal(1, await db.WaiterCalls.CountAsync(w => w.TableId == table.TableId && w.Status == WaiterCallStatus.Open));
        }

        // WaiterCalled tek kayıt için bir kez gider
        var called = Assert.Single(notifier.WaiterCalls, e => e.TableNo == table.TableNo);
        Assert.Equal(first.CallId, called.CallId);
    }

    [Fact(DisplayName = "B7.1 · Yeni çağrıda WaiterCalled { callId, tableNo, createdAt } bir kez gider; açık çağrı varken tekrar gitmez")]
    [Trait("Kural", "B7.1"), Trait("Kural", "B5-1"), Trait("Tur", "Entegrasyon")]
    public async Task CreateWaiterCall_PublishesWaiterCalledOnce()
    {
        // Verilen
        var (app, notifier) = AppWithNotifier();
        await using var _ = app;
        var table = await ArrangeAsync(_factory);
        var tableClient = Client(app, table.Token);

        // Ne zaman: yeni çağrı
        var created = await CreateCallAsync(tableClient, HttpStatusCode.Created);

        // O zaman: olay doğru alanlarla bir kez gider
        var called = Assert.Single(notifier.WaiterCalls, e => e.TableNo == table.TableNo);
        Assert.Equal(created.CallId, called.CallId);
        Assert.Equal(table.TableNo, called.TableNo);
        Assert.Equal(created.CreatedAt, called.CreatedAt);

        // Ne zaman: çağrı açıkken tekrar çağrı
        var repeated = await CreateCallAsync(tableClient, HttpStatusCode.OK);

        // O zaman: aynı çağrı döner, olay tekrar gitmez
        Assert.Equal(created.CallId, repeated.CallId);
        Assert.Single(notifier.WaiterCalls, e => e.TableNo == table.TableNo);
    }

    [Fact(DisplayName = "B7.1 · Çağrı açılınca ve kapanınca TableStatusChanged gider (hasOpenWaiterCall true, sonra false)")]
    [Trait("Kural", "B7.1"), Trait("Kural", "B5-3"), Trait("Tur", "Entegrasyon")]
    public async Task OpenAndCloseWaiterCall_PublishesTableStatusChanged()
    {
        // Verilen
        var (app, notifier) = AppWithNotifier();
        await using var _ = app;
        var table = await ArrangeAsync(_factory);
        var tableClient = Client(app, table.Token);
        var waiterClient = await CreateStaffClientAsync(StaffRole.Waiter, app);

        // Ne zaman: çağrı açılır
        var created = await CreateCallAsync(tableClient, HttpStatusCode.Created);

        // O zaman: masa güncel haliyle yayınlanır
        Assert.True(notifier.LastTable(table.TableId).HasOpenWaiterCall);

        // Ne zaman: garson çağrıyı kapatır
        var closeResponse = await waiterClient.PostAsync($"/api/waiter-calls/{created.CallId}/close", null);

        // O zaman: masa yeniden yayınlanır; WaiterCalled kapanışta tekrar gitmez
        Assert.Equal(HttpStatusCode.OK, closeResponse.StatusCode);
        Assert.False(notifier.LastTable(table.TableId).HasOpenWaiterCall);
        Assert.Single(notifier.WaiterCalls, e => e.TableNo == table.TableNo);
    }

    /// <summary>Gönderilen olayları kaydeder; ilgilenilmeyen olaylar yok sayılır.</summary>
    private sealed class RecordingNotifier : IRestaurantNotifier
    {
        private readonly List<WaiterCalledPayload> _waiterCalls = [];
        private readonly List<TableDto> _tables = [];

        public List<WaiterCalledPayload> WaiterCalls
        {
            get { lock (_waiterCalls) return [.. _waiterCalls]; }
        }

        public TableDto LastTable(int tableId)
        {
            lock (_tables)
                return _tables.Last(t => t.Id == tableId);
        }

        public Task WaiterCalledAsync(WaiterCalledPayload payload, CancellationToken ct = default)
        {
            lock (_waiterCalls) _waiterCalls.Add(payload);
            return Task.CompletedTask;
        }

        public Task TableStatusChangedAsync(object table, CancellationToken ct = default)
        {
            lock (_tables) _tables.Add((TableDto)table);
            return Task.CompletedTask;
        }

        public Task NewOrderAsync(object order, CancellationToken ct = default) => Task.CompletedTask;
        public Task OrderStatusChangedAsync(int tableId, OrderStatusChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PaymentRecordedAsync(PaymentRecordedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task ProductAvailabilityChangedAsync(ProductAvailabilityChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PrintJobCreatedAsync(object printJob, CancellationToken ct = default) => Task.CompletedTask;
        public Task PrintJobStatusChangedAsync(PrintJobStatusChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task SessionEndedAsync(int tableId, SessionEndedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PaymentCancelledAsync(PaymentCancelledPayload payload, CancellationToken ct = default) => Task.CompletedTask;
    }
}
