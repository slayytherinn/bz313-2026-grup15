using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Payments;

/// <summary>
/// POST /api/bills/{id}/transfer (H17; CONTRACT Bölüm 4, madde 20–27). Her test kendi masalarını oluşturur.
/// </summary>
public class TransferTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _lastTableNo = 800;

    private static LocalizedText Tr(string text) => new() { Tr = text };

    /// <summary>Kaynak masada onaylı 2 Mercimek (90, Limonsuz) + 1 Ayran (35) = 215 TL; açık oturum; boş aktif hedef masa.</summary>
    private sealed record Arranged(
        int SourceBillId, int SourceTableId, int SourceTableNo, Guid SourceSessionId,
        int TargetTableId, int TargetTableNo, int SoupItemId, int AyranItemId);

    private async Task<Arranged> ArrangeAsync(bool targetActive = true, bool withPayment = false, bool withPendingOrder = false)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;

        var source = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N") };
        var target = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N"), IsActive = targetActive };
        var category = new Category { Name = Tr("Test kategorisi"), SortOrder = 1 };
        var soup = new Product { Category = category, Name = Tr("Mercimek Çorbası"), Price = 90.00m };
        var lemon = new Ingredient { Name = Tr("Limon") };
        soup.Ingredients.Add(lemon);
        var ayran = new Product { Category = category, Name = Tr("Ayran"), Price = 35.00m };
        var cashier = new Staff { Username = $"kasa.{Guid.NewGuid():N}"[..20], FullName = "Ayşe Kaya", Role = StaffRole.Cashier, PasswordHash = "test-ozet" };
        var bill = new Bill { Table = source, OpenedAt = now };

        var order = new Order
        {
            Bill = bill, Status = OrderStatus.Approved, CreatedAt = now, DecidedAt = now, DecidedBy = cashier,
            IdempotencyKey = Guid.NewGuid().ToString(),
        };
        var soupItem = new OrderItem { Bill = bill, Product = soup, ProductNameTr = "Mercimek Çorbası", UnitPrice = 90.00m, Quantity = 2 };
        soupItem.RemovedIngredients.Add(new OrderItemRemovedIngredient { Ingredient = lemon });
        var ayranItem = new OrderItem { Bill = bill, Product = ayran, ProductNameTr = "Ayran", UnitPrice = 35.00m, Quantity = 1 };
        order.Items.Add(soupItem);
        order.Items.Add(ayranItem);
        db.Orders.Add(order);
        db.DiningTables.Add(target);

        if (withPendingOrder)
        {
            var pending = new Order { Bill = bill, CreatedAt = now, IdempotencyKey = Guid.NewGuid().ToString() };
            pending.Items.Add(new OrderItem { Bill = bill, Product = ayran, ProductNameTr = "Ayran", UnitPrice = 35.00m, Quantity = 1 });
            db.Orders.Add(pending);
        }
        if (withPayment)
        {
            db.Payments.Add(new Payment
            {
                Bill = bill, Method = PaymentMethod.Cash, Amount = 50.00m, RecordedAt = now, RecordedBy = cashier,
                IdempotencyKey = Guid.NewGuid().ToString(),
            });
        }

        var session = new TableSession { Id = Guid.NewGuid(), Table = source, CreatedAt = now, ExpiresAt = now.AddHours(3) };
        db.TableSessions.Add(session);
        await db.SaveChangesAsync();

        return new Arranged(bill.Id, source.Id, source.No, session.Id, target.Id, target.No, soupItem.Id, ayranItem.Id);
    }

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

    private static Task<HttpResponseMessage> TransferAsync(HttpClient client, int billId, object body) =>
        client.PostAsJsonAsync($"/api/bills/{billId}/transfer", body);

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static string? Code(JsonElement body) => body.GetProperty("code").GetString();

    [Fact(DisplayName = "H17 AC1 · Bütün ürünler aktarılınca kaynak adisyon kapanır, oturumu biter, hedefte 215 TL olur")]
    [Trait("Hikaye", "H17"), Trait("AC", "AC1"), Trait("Kural", "B4-M24"), Trait("Tur", "Entegrasyon")]
    public async Task AllItems_ClosesSourceAndMovesTotal()
    {
        // Verilen
        var a = await ArrangeAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        // Ne zaman
        var response = await TransferAsync(cashier, a.SourceBillId, new { targetTableId = a.TargetTableId, allItems = true });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal("Closed", body.GetProperty("sourceBill").GetProperty("status").GetString());
        Assert.Equal(215.00m, body.GetProperty("targetBill").GetProperty("total").GetDecimal());
        Assert.Equal(a.SourceTableNo, body.GetProperty("targetBill").GetProperty("items")[0].GetProperty("transferredFromTableNo").GetInt32());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.TableSessions.SingleAsync(s => s.Id == a.SourceSessionId);
        Assert.Equal(SessionEndReason.ItemsTransferred, session.RevokeReason);
        Assert.True(await db.AuditLogs.AnyAsync(l => l.Action == AuditAction.ItemsTransferred && l.EntityId == a.SourceBillId));

        var job = await db.PrintJobs.Where(p => p.Type == PrintJobType.Transfer).OrderByDescending(p => p.Id).FirstAsync();
        Assert.Null(job.OrderId);
        var payload = job.Payload.RootElement;
        Assert.Equal(a.TargetTableNo, payload.GetProperty("tableNo").GetInt32());
        Assert.Equal(a.SourceTableNo, payload.GetProperty("previousTableNo").GetInt32());
        Assert.Equal(2, payload.GetProperty("lines").GetArrayLength());
    }

    [Fact(DisplayName = "H17 AC1 · 2 Mercimekten 1'i aktarılınca satır bölünür; çıkarılan malzeme ve kaynak bilgisi korunur")]
    [Trait("Hikaye", "H17"), Trait("AC", "AC1"), Trait("Kural", "B4-M22"), Trait("Tur", "Entegrasyon")]
    public async Task PartialLine_SplitsItem()
    {
        // Verilen
        var a = await ArrangeAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        // Ne zaman
        var response = await TransferAsync(cashier, a.SourceBillId,
            new { targetTableId = a.TargetTableId, items = new[] { new { orderItemId = a.SoupItemId, quantity = 1 } } });

        // O zaman: kaynakta 1 Mercimek + 1 Ayran (125 TL) kalır, adisyon açık; hedefte 1 Mercimek (90 TL)
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var source = body.GetProperty("sourceBill");
        var target = body.GetProperty("targetBill");
        Assert.Equal("Open", source.GetProperty("status").GetString());
        Assert.Equal(125.00m, source.GetProperty("total").GetDecimal());
        Assert.Equal(90.00m, target.GetProperty("total").GetDecimal());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var split = await db.OrderItems.Include(i => i.RemovedIngredients).SingleAsync(i => i.TransferredFromItemId == a.SoupItemId);
        Assert.Equal(1, split.Quantity);
        Assert.Single(split.RemovedIngredients);
        Assert.Equal(1, (await db.OrderItems.SingleAsync(i => i.Id == a.SoupItemId)).Quantity);
    }

    [Fact(DisplayName = "B4-M23 · Hedef masanın açık adisyonu varsa ürünler o adisyona eklenir")]
    [Trait("Hikaye", "H17"), Trait("Kural", "B4-M23"), Trait("Tur", "Entegrasyon")]
    public async Task TargetWithOpenBill_UsesThatBill()
    {
        // Verilen: hedef masanın açık adisyonu var
        var a = await ArrangeAsync();
        int targetBillId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var bill = new Bill { TableId = a.TargetTableId, OpenedAt = DateTimeOffset.UtcNow };
            db.Bills.Add(bill);
            await db.SaveChangesAsync();
            targetBillId = bill.Id;
        }
        var cashier = await StaffClientAsync(StaffRole.Manager);

        // Ne zaman
        var response = await TransferAsync(cashier, a.SourceBillId,
            new { targetTableId = a.TargetTableId, items = new[] { new { orderItemId = a.AyranItemId, quantity = 1 } } });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(targetBillId, (await ReadJsonAsync(response)).GetProperty("targetBill").GetProperty("id").GetInt32());
    }

    [Fact(DisplayName = "B4-M21 · Ödeme alınmış adisyonun ürünleri aktarılamaz (409 BILL_HAS_PAYMENTS)")]
    [Trait("Hikaye", "H17"), Trait("Kural", "B4-M21"), Trait("Tur", "Entegrasyon")]
    public async Task BillWithPayment_Returns409()
    {
        var a = await ArrangeAsync(withPayment: true);
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        var response = await TransferAsync(cashier, a.SourceBillId, new { targetTableId = a.TargetTableId, allItems = true });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.BillHasPayments, Code(await ReadJsonAsync(response)));
    }

    [Fact(DisplayName = "B4-M20 · Onay bekleyen siparişi olan adisyondan aktarma yapılamaz (409 BILL_HAS_PENDING_ORDERS)")]
    [Trait("Hikaye", "H17"), Trait("Kural", "B4-M20"), Trait("Tur", "Entegrasyon")]
    public async Task BillWithPendingOrder_Returns409()
    {
        var a = await ArrangeAsync(withPendingOrder: true);
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        var response = await TransferAsync(cashier, a.SourceBillId, new { targetTableId = a.TargetTableId, allItems = true });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.BillHasPendingOrders, Code(await ReadJsonAsync(response)));
    }

    [Fact(DisplayName = "B4-M23 · Pasif masaya aktarma yapılamaz (409 TABLE_INACTIVE)")]
    [Trait("Hikaye", "H17"), Trait("Kural", "B4-M23"), Trait("Tur", "Entegrasyon")]
    public async Task InactiveTarget_Returns409()
    {
        var a = await ArrangeAsync(targetActive: false);
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        var response = await TransferAsync(cashier, a.SourceBillId, new { targetTableId = a.TargetTableId, allItems = true });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.TableInactive, Code(await ReadJsonAsync(response)));
    }

    [Fact(DisplayName = "B4-M23 · Kaynak ve hedef aynı masa olamaz (400 VALIDATION_FAILED)")]
    [Trait("Hikaye", "H17"), Trait("Kural", "B4-M23"), Trait("Tur", "Entegrasyon")]
    public async Task SameTable_Returns400()
    {
        var a = await ArrangeAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        var response = await TransferAsync(cashier, a.SourceBillId, new { targetTableId = a.SourceTableId, allItems = true });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, Code(await ReadJsonAsync(response)));
    }

    [Fact(DisplayName = "B4-M22 · Satırın adedinden fazlası aktarılamaz; hiçbir satır taşınmaz (409 ORDER_ITEM_NOT_TRANSFERABLE)")]
    [Trait("Hikaye", "H17"), Trait("Kural", "B4-M25"), Trait("Tur", "Entegrasyon")]
    public async Task QuantityTooLarge_Returns409AndMovesNothing()
    {
        // Verilen
        var a = await ArrangeAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        // Ne zaman: Ayran (1 adet) doğru, Mercimek 3 adet (satırda 2 var)
        var response = await TransferAsync(cashier, a.SourceBillId, new
        {
            targetTableId = a.TargetTableId,
            items = new[] { new { orderItemId = a.AyranItemId, quantity = 1 }, new { orderItemId = a.SoupItemId, quantity = 3 } },
        });

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(ErrorCodes.OrderItemNotTransferable, Code(body));
        Assert.Equal("QuantityTooLarge", body.GetProperty("details")[0].GetProperty("reason").GetString());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(2, await db.OrderItems.CountAsync(i => i.BillId == a.SourceBillId));
    }

    [Fact(DisplayName = "H17 AC3 · Garson aktarma yapamaz (403 FORBIDDEN_ROLE)")]
    [Trait("Hikaye", "H17"), Trait("AC", "AC3"), Trait("Kural", "B4-M27"), Trait("Tur", "Entegrasyon")]
    public async Task Waiter_Returns403()
    {
        var a = await ArrangeAsync();
        var waiter = await StaffClientAsync(StaffRole.Waiter);

        var response = await TransferAsync(waiter, a.SourceBillId, new { targetTableId = a.TargetTableId, allItems = true });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ErrorCodes.ForbiddenRole, Code(await ReadJsonAsync(response)));
    }

    [Fact(DisplayName = "items ve allItems birlikte gönderilemez (400 VALIDATION_FAILED)")]
    [Trait("Hikaye", "H17"), Trait("Tur", "Entegrasyon")]
    public async Task ItemsAndAllItems_Returns400()
    {
        var a = await ArrangeAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        var response = await TransferAsync(cashier, a.SourceBillId, new
        {
            targetTableId = a.TargetTableId,
            allItems = true,
            items = new[] { new { orderItemId = a.AyranItemId, quantity = 1 } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, Code(await ReadJsonAsync(response)));
    }
}
