using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Orders;

/// <summary>GET /api/orders/{id}/history (H10; CONTRACT Bölüm 5.4).</summary>
public class OrderHistoryTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _lastTableNo = 980;

    private static LocalizedText Tr(string text) => new() { Tr = text };

    private static JsonDocument Json(object value) => JsonSerializer.SerializeToDocument(value, JsonSerializerOptions.Web);

    /// <summary>Onaylı sipariş (2 Mercimek + 1 Ayran) ve onay kaydı; isteğe bağlı olarak verilen değişiklik kayıtları.</summary>
    private async Task<int> ArrangeAsync(params Func<int, int, int, AuditLog>[] changes)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;

        var table = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N") };
        var category = new Category { Name = Tr("Test kategorisi"), SortOrder = 1 };
        var soup = new Product { Category = category, Name = Tr("Mercimek Çorbası"), Price = 90.00m };
        var ayran = new Product { Category = category, Name = Tr("Ayran"), Price = 35.00m };
        var cashier = new Staff { Username = $"kasa.{Guid.NewGuid():N}"[..20], FullName = "Ayşe Kaya", Role = StaffRole.Cashier, PasswordHash = "test-ozet" };
        var bill = new Bill { Table = table, OpenedAt = now };
        var order = new Order
        {
            Bill = bill, Status = OrderStatus.Approved, CreatedAt = now, DecidedAt = now, DecidedBy = cashier,
            IdempotencyKey = Guid.NewGuid().ToString(),
        };
        var soupItem = new OrderItem { Bill = bill, Product = soup, ProductNameTr = "Mercimek Çorbası", UnitPrice = 90.00m, Quantity = 2 };
        var ayranItem = new OrderItem { Bill = bill, Product = ayran, ProductNameTr = "Ayran", UnitPrice = 35.00m, Quantity = 1 };
        order.Items.Add(soupItem);
        order.Items.Add(ayranItem);
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        // Onay kaydı her onaylı siparişte vardır ama geçmişe girmez.
        db.AuditLogs.Add(new AuditLog
        {
            At = now, StaffId = cashier.Id, EntityType = nameof(Order), EntityId = order.Id, Action = AuditAction.OrderApproved,
            NewValue = Json(new { status = "Approved" }),
        });
        foreach (var change in changes)
            db.AuditLogs.Add(change(order.Id, cashier.Id, ayranItem.Id));
        await db.SaveChangesAsync();
        return order.Id;
    }

    private static AuditLog RemoveAyran(int orderId, int staffId, int ayranItemId) => new()
    {
        At = DateTimeOffset.UtcNow.AddMinutes(1), StaffId = staffId, EntityType = nameof(Order), EntityId = orderId,
        Action = AuditAction.OrderItemsChanged,
        OldValue = Json(new { items = new[] { new { orderItemId = ayranItemId, name = "Ayran", quantity = 1 } } }),
        NewValue = Json(new { items = new[] { new { orderItemId = ayranItemId, name = "Ayran", quantity = 0 } }, amountChange = -35.00m }),
        Note = "Müşteri ayranı istemedi.",
    };

    private static AuditLog CancelRest(int orderId, int staffId, int ayranItemId) => new()
    {
        At = DateTimeOffset.UtcNow.AddMinutes(2), StaffId = staffId, EntityType = nameof(Order), EntityId = orderId,
        Action = AuditAction.OrderCancelled,
        OldValue = Json(new { status = "Approved" }),
        NewValue = Json(new
        {
            status = "Cancelled",
            items = new[] { new { orderItemId = ayranItemId + 100, name = "Mercimek Çorbası", quantity = 2 } },
            amountChange = -180.00m,
        }),
        Note = "Müşteri masadan kalktı.",
    };

    private async Task<HttpClient> StaffClientAsync(StaffRole role)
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

        var client = factory.CreateClient();
        var token = factory.Services.GetRequiredService<TokenService>().CreateStaffToken(staff.Id, staff.Username, role).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact(DisplayName = "H10 AC1 · Yönetici geçmişte \"1 × Ayran çıkarıldı\", −35 TL, neden ve kasiyeri görür; onay kaydı listede yoktur")]
    [Trait("Hikaye", "H10"), Trait("AC", "AC1"), Trait("Kural", "B4-M13"), Trait("Tur", "Entegrasyon")]
    public async Task History_ShowsItemChange()
    {
        // Verilen
        var orderId = await ArrangeAsync(RemoveAyran);
        var manager = await StaffClientAsync(StaffRole.Manager);

        // Ne zaman
        var response = await manager.GetAsync($"/api/orders/{orderId}/history");

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(orderId, body.GetProperty("orderId").GetInt32());
        var entry = Assert.Single(body.GetProperty("entries").EnumerateArray());
        Assert.Equal("OrderItemsChanged", entry.GetProperty("action").GetString());
        Assert.Equal("1 × Ayran çıkarıldı", entry.GetProperty("description").GetString());
        Assert.Equal(-35.00m, entry.GetProperty("amountChange").GetDecimal());
        Assert.Equal("Müşteri ayranı istemedi.", entry.GetProperty("reason").GetString());
        Assert.Equal("Ayşe Kaya", entry.GetProperty("staff").GetProperty("fullName").GetString());
        Assert.StartsWith("kasa.", entry.GetProperty("staff").GetProperty("username").GetString());
    }

    [Fact(DisplayName = "H10 AC2 · Değişiklik yapılmamış siparişte geçmiş boş listedir")]
    [Trait("Hikaye", "H10"), Trait("AC", "AC2"), Trait("Kural", "B4-M13"), Trait("Tur", "Entegrasyon")]
    public async Task History_NoChanges_ReturnsEmptyList()
    {
        var orderId = await ArrangeAsync();
        var manager = await StaffClientAsync(StaffRole.Manager);

        var response = await manager.GetAsync($"/api/orders/{orderId}/history");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty((await ReadJsonAsync(response)).GetProperty("entries").EnumerateArray());
    }

    [Fact(DisplayName = "B4-M13 · Geçmiş zaman sırasıyla döner: önce düzeltme, sonra iptal")]
    [Trait("Hikaye", "H10"), Trait("Kural", "B4-M13"), Trait("Tur", "Entegrasyon")]
    public async Task History_IsOrderedByTime()
    {
        // Verilen: kayıtlar ters sırayla eklenir
        var orderId = await ArrangeAsync(CancelRest, RemoveAyran);
        var manager = await StaffClientAsync(StaffRole.Manager);

        // Ne zaman
        var response = await manager.GetAsync($"/api/orders/{orderId}/history");

        // O zaman
        var entries = (await ReadJsonAsync(response)).GetProperty("entries").EnumerateArray().ToList();
        Assert.Equal(2, entries.Count);
        Assert.Equal("OrderItemsChanged", entries[0].GetProperty("action").GetString());
        Assert.Equal("OrderCancelled", entries[1].GetProperty("action").GetString());
        Assert.Equal("Sipariş iptal edildi: 2 × Mercimek Çorbası", entries[1].GetProperty("description").GetString());
        Assert.Equal(-180.00m, entries[1].GetProperty("amountChange").GetDecimal());
    }

    [Fact(DisplayName = "H10 AC3 · Kasiyer sipariş geçmişini göremez (403 FORBIDDEN_ROLE)")]
    [Trait("Hikaye", "H10"), Trait("AC", "AC3"), Trait("Kural", "B4-M13"), Trait("Tur", "Entegrasyon")]
    public async Task History_AsCashier_Returns403()
    {
        var orderId = await ArrangeAsync(RemoveAyran);
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        var response = await cashier.GetAsync($"/api/orders/{orderId}/history");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ErrorCodes.ForbiddenRole, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H10 AC3 · Oturum açmadan sipariş geçmişi görülemez (401)")]
    [Trait("Hikaye", "H10"), Trait("AC", "AC3"), Trait("Kural", "B4-M13"), Trait("Tur", "Entegrasyon")]
    public async Task History_WithoutToken_Returns401()
    {
        // Verilen
        var orderId = await ArrangeAsync(RemoveAyran);
        var anonymous = factory.CreateClient();

        // Ne zaman
        var response = await anonymous.GetAsync($"/api/orders/{orderId}/history");

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "B4-M13 · Olmayan siparişin geçmişi istenirse 404 NOT_FOUND")]
    [Trait("Hikaye", "H10"), Trait("Kural", "B4-M13"), Trait("Tur", "Entegrasyon")]
    public async Task History_MissingOrder_Returns404()
    {
        var manager = await StaffClientAsync(StaffRole.Manager);

        var response = await manager.GetAsync("/api/orders/999999/history");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }
}
