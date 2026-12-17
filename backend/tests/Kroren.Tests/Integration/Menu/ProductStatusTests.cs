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

namespace Kroren.Tests.Integration.Menu;

/// <summary>
/// PATCH /api/products/{id}/menu ve /sold-out (CONTRACT Bölüm 5.4, madde 7–8; H9).
/// Düzen: Mercimek ve Ayran menüde, Çorba + Ayran paketi ikisini içerir.
/// </summary>
public class ProductStatusTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private (WebApplicationFactory<Program> App, RecordingNotifier Notifier) App()
    {
        var notifier = new RecordingNotifier();
        var app = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IRestaurantNotifier>(notifier)));
        return (app, notifier);
    }

    private async Task<HttpClient> StaffAsync(WebApplicationFactory<Program> app, StaffRole role)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff { Username = $"{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}"[..24], FullName = $"Deneme {role}", Role = role, PasswordHash = "test-ozet" };
        db.Staff.Add(staff);
        await db.SaveChangesAsync();

        var client = app.CreateClient();
        var token = factory.Services.GetRequiredService<TokenService>().CreateStaffToken(staff.Id, staff.Username, role).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static Task<HttpResponseMessage> PatchAsync(HttpClient client, string url, object body) =>
        client.PatchAsJsonAsync(url, body);

    /// <summary>Müşteri menüsündeki ürün; menüde yoksa null.</summary>
    private static async Task<JsonElement?> CustomerProductAsync(WebApplicationFactory<Program> app, OrderTestTable t, int productId)
    {
        var response = await Client(app, t.Token).GetAsync("/api/public/menu");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var products = (await ReadJsonAsync(response)).GetProperty("categories").EnumerateArray()
            .SelectMany(c => c.GetProperty("products").EnumerateArray());
        foreach (var p in products)
            if (p.GetProperty("id").GetInt32() == productId)
                return p;
        return null;
    }

    private async Task<List<AuditLog>> AuditAsync(int productId, AuditAction action)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.AuditLogs.AsNoTracking().Where(l => l.EntityType == nameof(Product) && l.EntityId == productId && l.Action == action).ToListAsync();
    }

    [Fact(DisplayName = "H9 · Yönetici ürünü \"tükendi\" işaretler; ürün ve onu içeren paket satılamaz olur, olay gider")]
    [Trait("Hikaye", "H9"), Trait("Kural", "B4-M7"), Trait("Tur", "Entegrasyon")]
    public async Task SoldOut_ProductAndBundleBecomeUnavailable()
    {
        // Verilen
        var (app, notifier) = App();
        var t = await ArrangeAsync(factory);
        var manager = await StaffAsync(app, StaffRole.Manager);

        // Ne zaman
        var response = await PatchAsync(manager, $"/api/products/{t.AyranId}/sold-out", new { isSoldOut = true });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await ReadJsonAsync(response)).GetProperty("isSoldOut").GetBoolean());

        var log = Assert.Single(await AuditAsync(t.AyranId, AuditAction.SoldOutChanged));
        Assert.False(log.OldValue!.RootElement.GetProperty("isSoldOut").GetBoolean());
        Assert.True(log.NewValue!.RootElement.GetProperty("isSoldOut").GetBoolean());

        Assert.Equal(
            [new ProductAvailabilityChangedPayload(t.AyranId, false), new ProductAvailabilityChangedPayload(t.BundleId, false)],
            notifier.Events.OrderBy(e => e.ProductId == t.BundleId));

        Assert.False((await CustomerProductAsync(app, t, t.AyranId))!.Value.GetProperty("isAvailable").GetBoolean());
        Assert.False((await CustomerProductAsync(app, t, t.BundleId))!.Value.GetProperty("isAvailable").GetBoolean());
    }

    [Fact(DisplayName = "H9 · \"Tükendi\" işareti kaldırılınca ürün ve paket yeniden satılabilir")]
    [Trait("Hikaye", "H9"), Trait("Kural", "B4-M7"), Trait("Tur", "Entegrasyon")]
    public async Task SoldOut_Unmark_ProductAndBundleAvailableAgain()
    {
        // Verilen: Ayran tükendi olarak işaretli
        var (app, notifier) = App();
        var t = await ArrangeAsync(factory);
        var manager = await StaffAsync(app, StaffRole.Manager);
        Assert.Equal(HttpStatusCode.OK, (await PatchAsync(manager, $"/api/products/{t.AyranId}/sold-out", new { isSoldOut = true })).StatusCode);
        notifier.Clear();

        // Ne zaman
        var response = await PatchAsync(manager, $"/api/products/{t.AyranId}/sold-out", new { isSoldOut = false });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await ReadJsonAsync(response)).GetProperty("isSoldOut").GetBoolean());
        Assert.Equal(2, (await AuditAsync(t.AyranId, AuditAction.SoldOutChanged)).Count);
        Assert.Equal(
            [new ProductAvailabilityChangedPayload(t.AyranId, true), new ProductAvailabilityChangedPayload(t.BundleId, true)],
            notifier.Events.OrderBy(e => e.ProductId == t.BundleId));
        Assert.True((await CustomerProductAsync(app, t, t.BundleId))!.Value.GetProperty("isAvailable").GetBoolean());
    }

    [Fact(DisplayName = "B4-M8 · Menüden kaldırılan ürün müşteri menüsünde görünmez, paketi satılamaz, sipariş edilemez")]
    [Trait("Hikaye", "H9"), Trait("Kural", "B4-M8"), Trait("Tur", "Entegrasyon")]
    public async Task Menu_Remove_HidesProductAndBlocksBundle()
    {
        // Verilen
        var (app, notifier) = App();
        var t = await ArrangeAsync(factory);
        var manager = await StaffAsync(app, StaffRole.Manager);

        // Ne zaman
        var response = await PatchAsync(manager, $"/api/products/{t.SoupId}/menu", new { isOnMenu = false });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await ReadJsonAsync(response)).GetProperty("isOnMenu").GetBoolean());

        var log = Assert.Single(await AuditAsync(t.SoupId, AuditAction.ProductMenuChanged));
        Assert.True(log.OldValue!.RootElement.GetProperty("isOnMenu").GetBoolean());
        Assert.False(log.NewValue!.RootElement.GetProperty("isOnMenu").GetBoolean());

        Assert.Equal(
            [new ProductAvailabilityChangedPayload(t.SoupId, false), new ProductAvailabilityChangedPayload(t.BundleId, false)],
            notifier.Events.OrderBy(e => e.ProductId == t.BundleId));

        Assert.Null(await CustomerProductAsync(app, t, t.SoupId));
        Assert.False((await CustomerProductAsync(app, t, t.BundleId))!.Value.GetProperty("isAvailable").GetBoolean());

        var order = await SubmitAsync(Client(app, t.Token), SampleOrder(t));
        Assert.Equal(HttpStatusCode.Conflict, order.StatusCode);
        Assert.Equal(ErrorCodes.ProductUnavailable, (await ReadJsonAsync(order)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B5.4 · Menüye geri eklenen ürün yeniden görünür ve paketi satılabilir olur")]
    [Trait("Hikaye", "H9"), Trait("Kural", "B4-M8"), Trait("Tur", "Entegrasyon")]
    public async Task Menu_AddBack_ProductVisibleAgain()
    {
        // Verilen: Mercimek menüden kaldırılmış
        var (app, notifier) = App();
        var t = await ArrangeAsync(factory);
        var manager = await StaffAsync(app, StaffRole.Manager);
        Assert.Equal(HttpStatusCode.OK, (await PatchAsync(manager, $"/api/products/{t.SoupId}/menu", new { isOnMenu = false })).StatusCode);
        notifier.Clear();

        // Ne zaman
        var response = await PatchAsync(manager, $"/api/products/{t.SoupId}/menu", new { isOnMenu = true });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await ReadJsonAsync(response)).GetProperty("isOnMenu").GetBoolean());
        Assert.Equal(
            [new ProductAvailabilityChangedPayload(t.SoupId, true), new ProductAvailabilityChangedPayload(t.BundleId, true)],
            notifier.Events.OrderBy(e => e.ProductId == t.BundleId));
        Assert.True((await CustomerProductAsync(app, t, t.SoupId))!.Value.GetProperty("isAvailable").GetBoolean());
        Assert.True((await CustomerProductAsync(app, t, t.BundleId))!.Value.GetProperty("isAvailable").GetBoolean());
    }

    [Theory(DisplayName = "B5.4 · Değer zaten istenen durumdaysa 200 döner; kayıt ve olay oluşmaz")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    [InlineData("menu", "isOnMenu", true)]
    [InlineData("sold-out", "isSoldOut", false)]
    public async Task SameValue_NoAuditNoEvent(string path, string field, bool current)
    {
        // Verilen: Ayran menüde ve tükenmemiş
        var (app, notifier) = App();
        var t = await ArrangeAsync(factory);
        var manager = await StaffAsync(app, StaffRole.Manager);

        // Ne zaman
        var response = await PatchAsync(manager, $"/api/products/{t.AyranId}/{path}", new Dictionary<string, bool> { [field] = current });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(current, (await ReadJsonAsync(response)).GetProperty(field).GetBoolean());
        Assert.Empty(await AuditAsync(t.AyranId, AuditAction.ProductMenuChanged));
        Assert.Empty(await AuditAsync(t.AyranId, AuditAction.SoldOutChanged));
        Assert.Empty(notifier.Events);
    }

    [Theory(DisplayName = "B5.4 · Alan eksikse 400 VALIDATION_FAILED")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    [InlineData("menu")]
    [InlineData("sold-out")]
    public async Task MissingField_Returns400(string path)
    {
        var (app, _) = App();
        var t = await ArrangeAsync(factory);
        var manager = await StaffAsync(app, StaffRole.Manager);

        var response = await PatchAsync(manager, $"/api/products/{t.AyranId}/{path}", new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Theory(DisplayName = "B5.4 · Olmayan ürün 404")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    [InlineData("menu", "isOnMenu")]
    [InlineData("sold-out", "isSoldOut")]
    public async Task UnknownProduct_Returns404(string path, string field)
    {
        var (app, _) = App();
        var manager = await StaffAsync(app, StaffRole.Manager);

        var response = await PatchAsync(manager, $"/api/products/999999/{path}", new Dictionary<string, bool> { [field] = true });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory(DisplayName = "B5.4 · Kasiyer ve garson değiştiremez (403); oturumsuz istek 401")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    [InlineData("menu", "isOnMenu")]
    [InlineData("sold-out", "isSoldOut")]
    public async Task NonManager_Forbidden(string path, string field)
    {
        var (app, notifier) = App();
        var t = await ArrangeAsync(factory);
        var cashier = await StaffAsync(app, StaffRole.Cashier);
        var waiter = await StaffAsync(app, StaffRole.Waiter);
        var body = new Dictionary<string, bool> { [field] = field == "isSoldOut" };
        var url = $"/api/products/{t.AyranId}/{path}";

        Assert.Equal(HttpStatusCode.Forbidden, (await PatchAsync(cashier, url, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await PatchAsync(waiter, url, body)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PatchAsync(app.CreateClient(), url, body)).StatusCode);
        Assert.Empty(notifier.Events);
    }

    /// <summary>ProductAvailabilityChanged olaylarını kaydeden sahte bildirim servisi.</summary>
    private sealed class RecordingNotifier : IRestaurantNotifier
    {
        private readonly List<ProductAvailabilityChangedPayload> _events = [];

        public List<ProductAvailabilityChangedPayload> Events
        {
            get { lock (_events) return [.. _events]; }
        }

        public void Clear()
        {
            lock (_events) _events.Clear();
        }

        public Task ProductAvailabilityChangedAsync(ProductAvailabilityChangedPayload payload, CancellationToken ct = default)
        {
            lock (_events) _events.Add(payload);
            return Task.CompletedTask;
        }

        public Task NewOrderAsync(object order, CancellationToken ct = default) => Task.CompletedTask;
        public Task OrderStatusChangedAsync(int tableId, OrderStatusChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PaymentRecordedAsync(PaymentRecordedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task TableStatusChangedAsync(object table, CancellationToken ct = default) => Task.CompletedTask;
        public Task WaiterCalledAsync(WaiterCalledPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PrintJobCreatedAsync(object printJob, CancellationToken ct = default) => Task.CompletedTask;
        public Task PrintJobStatusChangedAsync(PrintJobStatusChangedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task SessionEndedAsync(int tableId, SessionEndedPayload payload, CancellationToken ct = default) => Task.CompletedTask;
        public Task PaymentCancelledAsync(PaymentCancelledPayload payload, CancellationToken ct = default) => Task.CompletedTask;
    }
}
