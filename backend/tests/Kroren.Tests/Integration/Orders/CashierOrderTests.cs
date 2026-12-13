using System.Net;
using System.Net.Http.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Orders;

/// <summary>
/// Kasa: GET /api/orders, GET /api/orders/{id}, onay ve ret (H3; CONTRACT Bölüm 5.3).
/// Her test kendi masasını ve personelini oluşturur.
/// </summary>
public class CashierOrderTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    /// <summary>Verilen rolde personel ve onun token'ı.</summary>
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

        var token = factory.Services.GetRequiredService<TokenService>().CreateStaffToken(staff.Id, staff.Username, role).Token;
        return Client(factory, token);
    }

    /// <summary>Masa açar ve Masa 7 örneğini (215 TL) müşteri olarak gönderir.</summary>
    private async Task<(OrderTestTable Table, int OrderId)> SubmittedOrderAsync()
    {
        var table = await ArrangeAsync(factory);
        var order = await ReadJsonAsync(await SubmitAsync(Client(factory, table.Token), SampleOrder(table)));
        return (table, order.GetProperty("id").GetInt32());
    }

    private static Task<HttpResponseMessage> ApproveAsync(HttpClient client, int orderId) =>
        client.PostAsync($"/api/orders/{orderId}/approve", null);

    private static Task<HttpResponseMessage> RejectAsync(HttpClient client, int orderId, string reason) =>
        client.PostAsJsonAsync($"/api/orders/{orderId}/reject", new { reason });

    [Fact(DisplayName = "H3 AC1 · Onaylanan sipariş mutfağa gönderilir: New fiş işi ve değişiklik kaydı oluşur")]
    [Trait("Hikaye", "H3"), Trait("AC", "AC1"), Trait("Kural", "B4-M11"), Trait("Tur", "Entegrasyon")]
    public async Task Approve_CreatesPrintJobAndAuditLog()
    {
        // Verilen
        var (table, orderId) = await SubmittedOrderAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        // Ne zaman
        var response = await ApproveAsync(cashier, orderId);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = await ReadJsonAsync(response);
        Assert.Equal("Approved", order.GetProperty("status").GetString());
        Assert.Equal("Pending", order.GetProperty("printStatus").GetString());
        Assert.Equal("Deneme Cashier", order.GetProperty("decidedBy").GetProperty("fullName").GetString());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await db.PrintJobs.SingleAsync(p => p.OrderId == orderId);
        Assert.Equal(PrintJobType.New, job.Type);
        var payload = job.Payload.RootElement;
        Assert.Equal(job.Id, payload.GetProperty("id").GetInt32());
        Assert.Equal(table.TableNo, payload.GetProperty("tableNo").GetInt32());
        Assert.Equal(2, payload.GetProperty("lines").GetArrayLength());
        Assert.Equal("Limon", payload.GetProperty("lines")[0].GetProperty("removedIngredients")[0].GetString());
        Assert.True(await db.AuditLogs.AnyAsync(a => a.EntityId == orderId && a.Action == AuditAction.OrderApproved));
    }

    [Fact(DisplayName = "H3 AC2 · Reddedilen sipariş mutfağa gitmez; tek siparişli adisyon kapanır")]
    [Trait("Hikaye", "H3"), Trait("AC", "AC2"), Trait("Kural", "B4-M33"), Trait("Tur", "Entegrasyon")]
    public async Task Reject_SetsReasonAndClosesEmptyBill()
    {
        // Verilen
        var (_, orderId) = await SubmittedOrderAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        // Ne zaman
        var response = await RejectAsync(cashier, orderId, "Künefe kalmadı.");

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = await ReadJsonAsync(response);
        Assert.Equal("Rejected", order.GetProperty("status").GetString());
        Assert.Equal("Künefe kalmadı.", order.GetProperty("rejectReason").GetString());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.PrintJobs.AnyAsync(p => p.OrderId == orderId));
        var bill = await db.Bills.SingleAsync(b => b.Id == order.GetProperty("billId").GetInt32());
        Assert.Equal(BillStatus.Closed, bill.Status);
    }

    [Fact(DisplayName = "H3 AC2 · Onaylanmış sipariş yeniden onaylanamaz (409 ORDER_NOT_PENDING)")]
    [Trait("Hikaye", "H3"), Trait("AC", "AC2"), Trait("Kural", "B2.2"), Trait("Tur", "Entegrasyon")]
    public async Task ApproveTwice_Returns409()
    {
        // Verilen
        var (_, orderId) = await SubmittedOrderAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);
        await ApproveAsync(cashier, orderId);

        // Ne zaman
        var response = await ApproveAsync(cashier, orderId);

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.OrderNotPending, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M11 · İki kasiyer aynı anda onaylarsa yalnızca biri geçer, tek fiş oluşur")]
    [Trait("Hikaye", "H3"), Trait("Kural", "B4-M11"), Trait("Tur", "Entegrasyon")]
    public async Task ConcurrentApprove_CreatesSinglePrintJob()
    {
        // Verilen
        var (_, orderId) = await SubmittedOrderAsync();
        var first = await StaffClientAsync(StaffRole.Cashier);
        var second = await StaffClientAsync(StaffRole.Manager);

        // Ne zaman
        var responses = await Task.WhenAll(ApproveAsync(first, orderId), ApproveAsync(second, orderId));

        // O zaman
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.PrintJobs.CountAsync(p => p.OrderId == orderId));
    }

    [Fact(DisplayName = "B4-M8 · Gönderildikten sonra tükenen ürünü içeren sipariş onaylanamaz (409 PRODUCT_UNAVAILABLE)")]
    [Trait("Hikaye", "H9"), Trait("Kural", "B4-M8"), Trait("Tur", "Entegrasyon")]
    public async Task ApproveWithSoldOutProduct_Returns409()
    {
        // Verilen: sipariş gönderildi, ardından Ayran tükendi
        var (table, orderId) = await SubmittedOrderAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Products.Where(p => p.Id == table.AyranId).ExecuteUpdateAsync(s => s.SetProperty(p => p.IsSoldOut, true));
        }
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        // Ne zaman
        var response = await ApproveAsync(cashier, orderId);

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(ErrorCodes.ProductUnavailable, body.GetProperty("code").GetString());
        Assert.Equal(table.AyranId, body.GetProperty("details")[0].GetProperty("productId").GetInt32());
    }

    [Fact(DisplayName = "H3 AC3 · Giriş yapmamış kullanıcı siparişi onaylayamaz (401)")]
    [Trait("Hikaye", "H3"), Trait("AC", "AC3"), Trait("Tur", "Entegrasyon")]
    public async Task ApproveWithoutLogin_Returns401()
    {
        // Verilen
        var (_, orderId) = await SubmittedOrderAsync();

        // Ne zaman
        var response = await ApproveAsync(factory.CreateClient(), orderId);

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H3 AC3 · Garson siparişi onaylayamaz (403 FORBIDDEN_ROLE)")]
    [Trait("Hikaye", "H3"), Trait("AC", "AC3"), Trait("Tur", "Entegrasyon")]
    public async Task ApproveAsWaiter_Returns403()
    {
        // Verilen
        var (_, orderId) = await SubmittedOrderAsync();
        var waiter = await StaffClientAsync(StaffRole.Waiter);

        // Ne zaman
        var response = await ApproveAsync(waiter, orderId);

        // O zaman
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ErrorCodes.ForbiddenRole, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M33 · Adisyonda onaylı başka sipariş varken ret yapılırsa adisyon açık kalır")]
    [Trait("Hikaye", "H3"), Trait("AC", "AC2"), Trait("Kural", "B4-M33"), Trait("Tur", "Entegrasyon")]
    public async Task RejectWithOtherApprovedOrder_KeepsBillOpen()
    {
        // Verilen: aynı masadan iki sipariş; ilki onaylandı
        var (table, firstId) = await SubmittedOrderAsync();
        var second = await ReadJsonAsync(await SubmitAsync(Client(factory, table.Token), SampleOrder(table)));
        var cashier = await StaffClientAsync(StaffRole.Cashier);
        await ApproveAsync(cashier, firstId);

        // Ne zaman: ikinci sipariş reddedilir
        var response = await RejectAsync(cashier, second.GetProperty("id").GetInt32(), "Müşteri vazgeçti.");

        // O zaman: adisyonda onaylı satır kaldığı için adisyon açık kalır
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var bill = await db.Bills.SingleAsync(b => b.Id == second.GetProperty("billId").GetInt32());
        Assert.Equal(BillStatus.Open, bill.Status);
    }

    [Fact(DisplayName = "H3 AC2 · Onaylanmış sipariş reddedilemez (409 ORDER_NOT_PENDING)")]
    [Trait("Hikaye", "H3"), Trait("AC", "AC2"), Trait("Kural", "B2.2"), Trait("Tur", "Entegrasyon")]
    public async Task RejectApprovedOrder_Returns409()
    {
        // Verilen
        var (_, orderId) = await SubmittedOrderAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);
        await ApproveAsync(cashier, orderId);

        // Ne zaman
        var response = await RejectAsync(cashier, orderId, "Geç kaldı.");

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.OrderNotPending, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H3 AC3 · Giriş yapmamış kullanıcı siparişi reddedemez (401)")]
    [Trait("Hikaye", "H3"), Trait("AC", "AC3"), Trait("Tur", "Entegrasyon")]
    public async Task RejectWithoutLogin_Returns401()
    {
        // Verilen
        var (_, orderId) = await SubmittedOrderAsync();

        // Ne zaman
        var response = await RejectAsync(factory.CreateClient(), orderId, "Ürün kalmadı.");

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H3 AC3 · Garson siparişi reddedemez (403 FORBIDDEN_ROLE)")]
    [Trait("Hikaye", "H3"), Trait("AC", "AC3"), Trait("Tur", "Entegrasyon")]
    public async Task RejectAsWaiter_Returns403()
    {
        // Verilen
        var (_, orderId) = await SubmittedOrderAsync();
        var waiter = await StaffClientAsync(StaffRole.Waiter);

        // Ne zaman
        var response = await RejectAsync(waiter, orderId, "Ürün kalmadı.");

        // O zaman
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ErrorCodes.ForbiddenRole, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B1.3 · Ret nedeni 3 karakterden kısa olamaz (400 VALIDATION_FAILED)")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task RejectWithShortReason_Returns400()
    {
        // Verilen
        var (_, orderId) = await SubmittedOrderAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        // Ne zaman
        var response = await RejectAsync(cashier, orderId, "ok");

        // O zaman
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H5 · Garson bugünün onay bekleyen siparişlerini masaya göre listeleyebilir")]
    [Trait("Hikaye", "H5"), Trait("Tur", "Entegrasyon")]
    public async Task ListPendingByTable_ReturnsOrder()
    {
        // Verilen
        var (table, orderId) = await SubmittedOrderAsync();
        var waiter = await StaffClientAsync(StaffRole.Waiter);

        // Ne zaman
        var response = await waiter.GetAsync($"/api/orders?status=PendingApproval&tableNo={table.TableNo}");

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var orders = await ReadJsonAsync(response);
        Assert.Equal(1, orders.GetArrayLength());
        Assert.Equal(orderId, orders[0].GetProperty("id").GetInt32());
    }

    [Fact(DisplayName = "Olmayan sipariş 404 NOT_FOUND döner")]
    [Trait("Tur", "Entegrasyon")]
    public async Task GetMissingOrder_Returns404()
    {
        // Verilen
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        // Ne zaman
        var response = await cashier.GetAsync("/api/orders/999999");

        // O zaman
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }
}
