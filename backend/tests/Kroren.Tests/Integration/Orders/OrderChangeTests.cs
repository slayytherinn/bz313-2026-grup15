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

namespace Kroren.Tests.Integration.Orders;

/// <summary>
/// PUT /api/orders/{id}/items ve POST /api/orders/{id}/cancel (CONTRACT Bölüm 4, madde 10, 33–35; Bölüm 8.1).
/// </summary>
public class OrderChangeTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _lastTableNo = 950;

    private static LocalizedText Tr(string text) => new() { Tr = text };

    /// <summary>Sipariş: 2 Mercimek (90, Limonsuz) + 1 Ayran (35) = 215 TL.</summary>
    private sealed record Arranged(int OrderId, int BillId, int SoupItemId, int AyranItemId, int? OtherBillId);

    private async Task<Arranged> ArrangeAsync(
        bool approved = true, decimal paid = 0m, bool ayranTransferred = false)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;

        var table = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N") };
        var category = new Category { Name = Tr("Test kategorisi"), SortOrder = 1 };
        var soup = new Product { Category = category, Name = Tr("Mercimek Çorbası"), Price = 90.00m };
        var lemon = new Ingredient { Name = Tr("Limon") };
        soup.Ingredients.Add(lemon);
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
        var soupItem = new OrderItem { Bill = bill, Product = soup, ProductNameTr = "Mercimek Çorbası", UnitPrice = 90.00m, Quantity = 2 };
        soupItem.RemovedIngredients.Add(new OrderItemRemovedIngredient { Ingredient = lemon });
        var ayranItem = new OrderItem { Bill = bill, Product = ayran, ProductNameTr = "Ayran", UnitPrice = 35.00m, Quantity = 1 };
        order.Items.Add(soupItem);
        order.Items.Add(ayranItem);
        db.Orders.Add(order);

        Bill? otherBill = null;
        if (ayranTransferred)
        {
            var other = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N") };
            otherBill = new Bill { Table = other, OpenedAt = now };
            ayranItem.Bill = otherBill;
        }

        if (paid > 0)
        {
            db.Payments.Add(new Payment
            {
                Bill = bill, Method = PaymentMethod.Cash, Amount = paid, RecordedAt = now, RecordedBy = cashier,
                IdempotencyKey = Guid.NewGuid().ToString(),
            });
        }

        await db.SaveChangesAsync();
        return new Arranged(order.Id, bill.Id, soupItem.Id, ayranItem.Id, otherBill?.Id);
    }

    private async Task<HttpClient> StaffClientAsync(StaffRole role = StaffRole.Cashier)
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

    private static Task<HttpResponseMessage> EditAsync(HttpClient client, int orderId, string reason, params (int OrderItemId, int Quantity)[] lines) =>
        client.PutAsJsonAsync($"/api/orders/{orderId}/items", new
        {
            items = lines.Select(l => new { orderItemId = l.OrderItemId, quantity = l.Quantity }).ToArray(),
            reason,
        });

    private static Task<HttpResponseMessage> CancelAsync(HttpClient client, int orderId, string reason) =>
        client.PostAsJsonAsync($"/api/orders/{orderId}/cancel", new { reason });

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static string? Code(JsonElement body) => body.GetProperty("code").GetString();

    /// <summary>
    /// Veritabanında bir sorgunun kilit beklemeye başlamasını bekler (en fazla 5 sn). Sabit bir bekleme değildir:
    /// koşul sağlanınca hemen döner. Kilit hiç beklenmezse false döner.
    /// </summary>
    private async Task<bool> WaitUntilBlockedAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        for (var attempt = 0; attempt < 100; attempt++)
        {
            var waiting = await db.Database
                .SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'")
                .SingleAsync();
            if (waiting > 0)
                return true;
            await Task.Delay(50);
        }
        return false;
    }

    [Fact(DisplayName = "H10 AC1 · Onaylı siparişten 1 Ayran çıkarılır: satır iptal işaretlenir, adet değişmez, kayıt ve DÜZELTME fişi oluşur")]
    [Trait("Hikaye", "H10"), Trait("AC", "AC1"), Trait("Kural", "B4-M10"), Trait("Tur", "Entegrasyon")]
    public async Task RemoveAyran_CancelsLineAndCreatesUpdateJob()
    {
        // Verilen
        var a = await ArrangeAsync();
        var cashier = await StaffClientAsync();

        // Ne zaman
        var response = await EditAsync(cashier, a.OrderId, "Müşteri ayranı istemedi.", (a.AyranItemId, 0));

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(180.00m, (await ReadJsonAsync(response)).GetProperty("total").GetDecimal());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ayran = await db.OrderItems.SingleAsync(i => i.Id == a.AyranItemId);
        Assert.True(ayran.IsCancelled);
        Assert.Equal(1, ayran.Quantity);

        var log = await db.AuditLogs.SingleAsync(l => l.EntityId == a.OrderId && l.Action == AuditAction.OrderItemsChanged);
        Assert.Equal("Müşteri ayranı istemedi.", log.Note);
        Assert.Equal(-35.00m, log.NewValue!.RootElement.GetProperty("amountChange").GetDecimal());

        var job = await db.PrintJobs.SingleAsync(p => p.OrderId == a.OrderId && p.Type == PrintJobType.Update);
        var line = job.Payload.RootElement.GetProperty("lines")[0];
        Assert.Equal(0, line.GetProperty("quantity").GetInt32());
        Assert.Equal(1, line.GetProperty("previousQuantity").GetInt32());
        Assert.Equal("Müşteri ayranı istemedi.", job.Payload.RootElement.GetProperty("note").GetString());
    }

    [Fact(DisplayName = "B4-M10 · Adet düzeltilir (Mercimek 2 → 1): toplam 125 TL olur, fişte eski ve yeni adet yazar")]
    [Trait("Kural", "B4-M10"), Trait("Tur", "Entegrasyon")]
    public async Task ChangeQuantity_UpdatesTotalAndJob()
    {
        var a = await ArrangeAsync();
        var cashier = await StaffClientAsync();

        var response = await EditAsync(cashier, a.OrderId, "Bir çorba fazla girilmiş.", (a.SoupItemId, 1));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(125.00m, (await ReadJsonAsync(response)).GetProperty("total").GetDecimal());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var line = (await db.PrintJobs.SingleAsync(p => p.OrderId == a.OrderId)).Payload.RootElement.GetProperty("lines")[0];
        Assert.Equal(1, line.GetProperty("quantity").GetInt32());
        Assert.Equal(2, line.GetProperty("previousQuantity").GetInt32());
        Assert.Equal("Limon", line.GetProperty("removedIngredients")[0].GetString());
    }

    [Fact(DisplayName = "B4-M10 · Onay bekleyen siparişte düzeltme kayıt ve fiş üretmez")]
    [Trait("Kural", "B4-M10"), Trait("Tur", "Entegrasyon")]
    public async Task EditPendingOrder_NoAuditNoJob()
    {
        var a = await ArrangeAsync(approved: false);
        var cashier = await StaffClientAsync();

        var response = await EditAsync(cashier, a.OrderId, "Müşteri vazgeçti.", (a.AyranItemId, 0));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.PrintJobs.AnyAsync(p => p.OrderId == a.OrderId));
        Assert.False(await db.AuditLogs.AnyAsync(l => l.EntityId == a.OrderId && l.EntityType == "Order"));
    }

    [Fact(DisplayName = "B4-M34 · Toplamı ödenenin altına düşüren düzeltme yapılamaz (409 TOTAL_BELOW_PAID); hiçbir şey değişmez")]
    [Trait("Kural", "B4-M34"), Trait("Tur", "Entegrasyon")]
    public async Task EditBelowPaid_Returns409()
    {
        // Verilen: 215 TL'nin tamamı ödendi
        var a = await ArrangeAsync(paid: 215.00m);
        var cashier = await StaffClientAsync();

        // Ne zaman
        var response = await EditAsync(cashier, a.OrderId, "Müşteri ayranı istemedi.", (a.AyranItemId, 0));

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.TotalBelowPaid, Code(await ReadJsonAsync(response)));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False((await db.OrderItems.SingleAsync(i => i.Id == a.AyranItemId)).IsCancelled);
    }

    [Fact(DisplayName = "B4-M10 · Bütün satırlar düzeltmeyle iptal edilemez; sipariş iptali kullanılır (400)")]
    [Trait("Kural", "B4-M10"), Trait("Tur", "Entegrasyon")]
    public async Task EditAllLinesToZero_Returns400()
    {
        var a = await ArrangeAsync();
        var cashier = await StaffClientAsync();

        var response = await EditAsync(cashier, a.OrderId, "Hepsi iptal.", (a.SoupItemId, 0), (a.AyranItemId, 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact(DisplayName = "B1.3 · Düzeltme nedeni 3 karakterden kısa olamaz (400 VALIDATION_FAILED)")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task EditWithShortReason_Returns400()
    {
        var a = await ArrangeAsync();
        var cashier = await StaffClientAsync();

        var response = await EditAsync(cashier, a.OrderId, "ok", (a.AyranItemId, 0));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, Code(await ReadJsonAsync(response)));
    }

    [Fact(DisplayName = "B4-M10 · Garson siparişi düzeltemez (403 FORBIDDEN_ROLE)")]
    [Trait("Kural", "B4-M10"), Trait("Tur", "Entegrasyon")]
    public async Task EditAsWaiter_Returns403()
    {
        var a = await ArrangeAsync();
        var waiter = await StaffClientAsync(StaffRole.Waiter);

        var response = await EditAsync(waiter, a.OrderId, "Müşteri ayranı istemedi.", (a.AyranItemId, 0));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact(DisplayName = "B4-M35 · Onaylı sipariş iptal edilir: bütün satırlar iptal, sipariş Cancelled, İPTAL fişi, boş adisyon kapanır")]
    [Trait("Kural", "B4-M35"), Trait("Tur", "Entegrasyon")]
    public async Task CancelApprovedOrder_CancelsAndClosesBill()
    {
        // Verilen
        var a = await ArrangeAsync();
        var cashier = await StaffClientAsync();

        // Ne zaman
        var response = await CancelAsync(cashier, a.OrderId, "Müşteri masadan kalktı.");

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = await ReadJsonAsync(response);
        Assert.Equal("Cancelled", order.GetProperty("status").GetString());
        Assert.Equal(0.00m, order.GetProperty("total").GetDecimal());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(BillStatus.Closed, (await db.Bills.SingleAsync(b => b.Id == a.BillId)).Status);
        var job = await db.PrintJobs.SingleAsync(p => p.OrderId == a.OrderId && p.Type == PrintJobType.Cancel);
        Assert.Equal(2, job.Payload.RootElement.GetProperty("lines").GetArrayLength());
        Assert.True(await db.AuditLogs.AnyAsync(l => l.EntityId == a.OrderId && l.Action == AuditAction.OrderCancelled));
    }

    [Fact(DisplayName = "B4-M35 · Başka masaya aktarılmış satır iptal edilmez; sipariş Approved kalır")]
    [Trait("Kural", "B4-M35"), Trait("Tur", "Entegrasyon")]
    public async Task CancelWithTransferredLine_KeepsTransferredLine()
    {
        // Verilen: Ayran başka masaya aktarılmış
        var a = await ArrangeAsync(ayranTransferred: true);
        var cashier = await StaffClientAsync();

        // Ne zaman
        var response = await CancelAsync(cashier, a.OrderId, "Müşteri masadan kalktı.");

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Approved", (await ReadJsonAsync(response)).GetProperty("status").GetString());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True((await db.OrderItems.SingleAsync(i => i.Id == a.SoupItemId)).IsCancelled);
        Assert.False((await db.OrderItems.SingleAsync(i => i.Id == a.AyranItemId)).IsCancelled);
        Assert.Equal(BillStatus.Open, (await db.Bills.SingleAsync(b => b.Id == a.OtherBillId)).Status);
    }

    [Fact(DisplayName = "B4-M34 · Ödeme alınmış siparişin iptali toplamı ödenenin altına düşürürse yapılmaz (409 TOTAL_BELOW_PAID)")]
    [Trait("Kural", "B4-M34"), Trait("Tur", "Entegrasyon")]
    public async Task CancelBelowPaid_Returns409()
    {
        var a = await ArrangeAsync(paid: 100.00m);
        var cashier = await StaffClientAsync();

        var response = await CancelAsync(cashier, a.OrderId, "Müşteri masadan kalktı.");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.TotalBelowPaid, Code(await ReadJsonAsync(response)));
    }

    [Fact(DisplayName = "B2.2 · Onay bekleyen sipariş iptal edilemez, reddedilir (409 ORDER_NOT_EDITABLE)")]
    [Trait("Kural", "B2.2"), Trait("Tur", "Entegrasyon")]
    public async Task CancelPendingOrder_Returns409()
    {
        var a = await ArrangeAsync(approved: false);
        var cashier = await StaffClientAsync();

        var response = await CancelAsync(cashier, a.OrderId, "Müşteri masadan kalktı.");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.OrderNotEditable, Code(await ReadJsonAsync(response)));
    }

    [Fact(DisplayName = "B2.2 · İptal edilmiş sipariş düzeltilemez (409 ORDER_NOT_EDITABLE)")]
    [Trait("Kural", "B2.2"), Trait("Tur", "Entegrasyon")]
    public async Task EditCancelledOrder_Returns409()
    {
        var a = await ArrangeAsync();
        var cashier = await StaffClientAsync();
        await CancelAsync(cashier, a.OrderId, "Müşteri masadan kalktı.");

        var response = await EditAsync(cashier, a.OrderId, "Geri ekle.", (a.SoupItemId, 1));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.OrderNotEditable, Code(await ReadJsonAsync(response)));
    }

    [Fact(DisplayName = "B4-M10 · Düzeltme sürerken gelen onay düzeltmenin bitmesini bekler; mutfak fişine iptal edilen satır girmez")]
    [Trait("Hikaye", "H10"), Trait("Kural", "B4-M10"), Trait("Tur", "Entegrasyon")]
    public async Task ApproveDuringEdit_PrintsEditedOrder()
    {
        // Verilen: onay bekleyen sipariş; bir düzeltme siparişi kilitlemiş, Ayran'ı iptal etmiş ama henüz bitmemiş
        var a = await ArrangeAsync(approved: false);
        var cashier = await StaffClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var transaction = await db.Database.BeginTransactionAsync();
        await db.Orders.FromSql($"SELECT * FROM orders WHERE id = {a.OrderId} FOR UPDATE").AsNoTracking().ToListAsync();
        var ayran = await db.OrderItems.SingleAsync(i => i.Id == a.AyranItemId);
        ayran.IsCancelled = true;
        await db.SaveChangesAsync();

        // Ne zaman: kasiyer onaylar, sonra düzeltme biter
        var approve = cashier.PostAsync($"/api/orders/{a.OrderId}/approve", null);
        var blocked = await WaitUntilBlockedAsync();
        await transaction.CommitAsync();
        await transaction.DisposeAsync();
        var response = await approve;

        // O zaman: onay beklemiştir; mutfak fişinde yalnızca Mercimek vardır
        Assert.True(blocked, "Onay, düzeltmenin kilidini beklemedi.");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var check = factory.Services.CreateScope();
        var checkDb = check.ServiceProvider.GetRequiredService<AppDbContext>();
        var job = await checkDb.PrintJobs.SingleAsync(p => p.OrderId == a.OrderId && p.Type == PrintJobType.New);
        var names = job.Payload.RootElement.GetProperty("lines").EnumerateArray().Select(l => l.GetProperty("name").GetString()).ToList();
        Assert.Equal(["Mercimek Çorbası"], names);
    }

    [Fact(DisplayName = "B4-M10 · Onay sürerken gelen düzeltme onayın bitmesini bekler; onaylı siparişe kayıt ve DÜZELTME fişi yazar")]
    [Trait("Hikaye", "H10"), Trait("Kural", "B4-M10"), Trait("Tur", "Entegrasyon")]
    public async Task EditDuringApprove_WritesAuditAndUpdateJob()
    {
        // Verilen: onay bekleyen sipariş; bir onay durumu Approved yapmış (satır kilitli) ama henüz bitmemiş
        var a = await ArrangeAsync(approved: false);
        var cashier = await StaffClientAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staffId = await db.Staff.Select(s => s.Id).FirstAsync();
        var transaction = await db.Database.BeginTransactionAsync();
        await db.Orders
            .Where(o => o.Id == a.OrderId && o.Status == OrderStatus.PendingApproval)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Approved)
                .SetProperty(o => o.DecidedAt, DateTimeOffset.UtcNow)
                .SetProperty(o => o.DecidedByStaffId, staffId));

        // Ne zaman: kasiyer Ayran'ı çıkarır, sonra onay biter
        var edit = EditAsync(cashier, a.OrderId, "Müşteri ayranı istemedi.", (a.AyranItemId, 0));
        var blocked = await WaitUntilBlockedAsync();
        await transaction.CommitAsync();
        await transaction.DisposeAsync();
        var response = await edit;

        // O zaman: düzeltme beklemiştir ve siparişi onaylı görüp kayıt ile DÜZELTME fişi üretmiştir
        Assert.True(blocked, "Düzeltme, onayın kilidini beklemedi.");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var check = factory.Services.CreateScope();
        var checkDb = check.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await checkDb.AuditLogs.AnyAsync(l => l.EntityId == a.OrderId && l.Action == AuditAction.OrderItemsChanged));
        Assert.True(await checkDb.PrintJobs.AnyAsync(p => p.OrderId == a.OrderId && p.Type == PrintJobType.Update));
    }

    [Fact(DisplayName = "H10 AC3 · Oturum açmadan sipariş düzeltilemez (401)")]
    [Trait("Hikaye", "H10"), Trait("AC", "AC3"), Trait("Kural", "B4-M10"), Trait("Tur", "Entegrasyon")]
    public async Task EditWithoutToken_Returns401()
    {
        var a = await ArrangeAsync();

        var response = await EditAsync(factory.CreateClient(), a.OrderId, "Müşteri ayranı istemedi.", (a.AyranItemId, 0));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H10 AC3 · Oturum açmadan sipariş iptal edilemez (401)")]
    [Trait("Hikaye", "H10"), Trait("AC", "AC3"), Trait("Kural", "B4-M35"), Trait("Tur", "Entegrasyon")]
    public async Task CancelWithoutToken_Returns401()
    {
        var a = await ArrangeAsync();

        var response = await CancelAsync(factory.CreateClient(), a.OrderId, "Müşteri masadan kalktı.");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "B4-M35 · Garson siparişi iptal edemez (403 FORBIDDEN_ROLE)")]
    [Trait("Kural", "B4-M35"), Trait("Tur", "Entegrasyon")]
    public async Task CancelAsWaiter_Returns403()
    {
        var a = await ArrangeAsync();
        var waiter = await StaffClientAsync(StaffRole.Waiter);

        var response = await CancelAsync(waiter, a.OrderId, "Müşteri masadan kalktı.");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ErrorCodes.ForbiddenRole, Code(await ReadJsonAsync(response)));
    }

    [Fact(DisplayName = "B1.3 · İptal nedeni 3 karakterden kısa olamaz (400 VALIDATION_FAILED); sipariş değişmez")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task CancelWithShortReason_Returns400()
    {
        var a = await ArrangeAsync();
        var cashier = await StaffClientAsync();

        var response = await CancelAsync(cashier, a.OrderId, "ok");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, Code(await ReadJsonAsync(response)));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(OrderStatus.Approved, (await db.Orders.SingleAsync(o => o.Id == a.OrderId)).Status);
    }

    [Fact(DisplayName = "B4-M10 · Olmayan sipariş düzeltilemez (404 NOT_FOUND)")]
    [Trait("Kural", "B4-M10"), Trait("Tur", "Entegrasyon")]
    public async Task EditMissingOrder_Returns404()
    {
        var cashier = await StaffClientAsync();

        var response = await EditAsync(cashier, 999_999, "Müşteri ayranı istemedi.", (1, 0));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, Code(await ReadJsonAsync(response)));
    }

    [Fact(DisplayName = "B4-M35 · Olmayan sipariş iptal edilemez (404 NOT_FOUND)")]
    [Trait("Kural", "B4-M35"), Trait("Tur", "Entegrasyon")]
    public async Task CancelMissingOrder_Returns404()
    {
        var cashier = await StaffClientAsync();

        var response = await CancelAsync(cashier, 999_999, "Müşteri masadan kalktı.");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, Code(await ReadJsonAsync(response)));
    }
}
