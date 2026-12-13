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
/// GET /api/bills/{id} ve POST /api/bills/{id}/payments (H4; CONTRACT Bölüm 5.3, Bölüm 4).
/// Her test kendi masasını, adisyonunu ve personelini oluşturur.
/// </summary>
public class BillPaymentTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _lastTableNo = 700;

    private static LocalizedText Tr(string text) => new() { Tr = text };

    private sealed record ArrangedBill(int BillId, int TableId, Guid SessionId);

    /// <summary>
    /// Açık adisyon: onaylanmış 2 × 425 TL = 850 TL (H4 örneği) ve isteğe bağlı onay bekleyen bir sipariş (90 TL).
    /// Masanın açık bir müşteri oturumu da vardır.
    /// </summary>
    private async Task<ArrangedBill> ArrangeBillAsync(bool withPendingOrder = false, bool withApprovedOrder = true)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;

        var table = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N") };
        var category = new Category { Name = Tr("Test kategorisi"), SortOrder = 1 };
        var meal = new Product { Category = category, Name = Tr("Karışık Izgara"), Price = 425.00m };
        var soup = new Product { Category = category, Name = Tr("Mercimek Çorbası"), Price = 90.00m };
        var cashier = new Staff { Username = $"kasa.{Guid.NewGuid():N}"[..20], FullName = "Ayşe Kaya", Role = StaffRole.Cashier, PasswordHash = "test-ozet" };
        var bill = new Bill { Table = table, OpenedAt = now };

        var approved = new Order
        {
            Bill = bill, Status = OrderStatus.Approved, CreatedAt = now, DecidedAt = now, DecidedBy = cashier,
            IdempotencyKey = Guid.NewGuid().ToString(),
        };
        approved.Items.Add(new OrderItem { Bill = bill, Product = meal, ProductNameTr = "Karışık Izgara", UnitPrice = 425.00m, Quantity = 2 });
        if (withApprovedOrder)
            db.Orders.Add(approved);
        else
            db.Bills.Add(bill);

        if (withPendingOrder)
        {
            var pending = new Order { Bill = bill, CreatedAt = now, IdempotencyKey = Guid.NewGuid().ToString() };
            pending.Items.Add(new OrderItem { Bill = bill, Product = soup, ProductNameTr = "Mercimek Çorbası", UnitPrice = 90.00m, Quantity = 1 });
            db.Orders.Add(pending);
        }

        var session = new TableSession { Id = Guid.NewGuid(), Table = table, CreatedAt = now, ExpiresAt = now.AddHours(3) };
        db.TableSessions.Add(session);
        await db.SaveChangesAsync();
        return new ArrangedBill(bill.Id, table.Id, session.Id);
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

    private static Task<HttpResponseMessage> PayAsync(HttpClient client, int billId, string method, decimal amount, string? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/bills/{billId}/payments")
        {
            Content = JsonContent.Create(new { method, amount }),
        };
        key ??= Guid.NewGuid().ToString();
        if (key.Length > 0)
            request.Headers.Add("Idempotency-Key", key);
        return client.SendAsync(request);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact(DisplayName = "H4 AC1 · 850 TL'lik hesaba 500 TL nakit ve 350 TL kart: kalan 0 olur, adisyon kapanır, masa oturumu biter")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC1"), Trait("Kural", "B4-M5"), Trait("Tur", "Entegrasyon")]
    public async Task SplitPayment_ClosesBillAndEndsSessions()
    {
        // Verilen
        var arranged = await ArrangeBillAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        // Ne zaman
        var cash = await ReadJsonAsync(await PayAsync(cashier, arranged.BillId, "Cash", 500.00m));
        var cardResponse = await PayAsync(cashier, arranged.BillId, "Card", 350.00m);

        // O zaman
        Assert.Equal(350.00m, cash.GetProperty("bill").GetProperty("remaining").GetDecimal());
        Assert.Equal(HttpStatusCode.Created, cardResponse.StatusCode);
        var bill = (await ReadJsonAsync(cardResponse)).GetProperty("bill");
        Assert.Equal(0.00m, bill.GetProperty("remaining").GetDecimal());
        Assert.Equal(850.00m, bill.GetProperty("paid").GetDecimal());
        Assert.Equal("Closed", bill.GetProperty("status").GetString());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = await db.TableSessions.SingleAsync(s => s.Id == arranged.SessionId);
        Assert.NotNull(session.RevokedAt);
        Assert.Equal(SessionEndReason.BillClosed, session.RevokeReason);
        Assert.Equal(2, await db.AuditLogs.CountAsync(a => a.Action == AuditAction.PaymentRecorded && a.EntityType == "Payment"
            && db.Payments.Any(p => p.Id == a.EntityId && p.BillId == arranged.BillId)));
    }

    [Fact(DisplayName = "H4 AC2 · Kalan 350 TL iken 400 TL ödeme reddedilir (409 AMOUNT_EXCEEDS_REMAINING)")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task PaymentAboveRemaining_Returns409()
    {
        // Verilen: 850 TL'nin 500 TL'si ödendi, kalan 350 TL
        var arranged = await ArrangeBillAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);
        await PayAsync(cashier, arranged.BillId, "Cash", 500.00m);

        // Ne zaman
        var response = await PayAsync(cashier, arranged.BillId, "Card", 400.00m);

        // O zaman: ödeme kaydedilmez
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.AmountExceedsRemaining, (await ReadJsonAsync(response)).GetProperty("code").GetString());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Payments.CountAsync(p => p.BillId == arranged.BillId));
    }

    [Fact(DisplayName = "H4 AC2 · Sınır dışı: kalan 350,00 iken 350,01 TL ödeme reddedilir (409 AMOUNT_EXCEEDS_REMAINING)")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC2"), Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task PaymentOneCentAboveRemaining_Returns409()
    {
        // Verilen: 850 TL'nin 500 TL'si ödendi, kalan 350,00 TL
        var arranged = await ArrangeBillAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);
        await PayAsync(cashier, arranged.BillId, "Cash", 500.00m);

        // Ne zaman
        var response = await PayAsync(cashier, arranged.BillId, "Card", 350.01m);

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.AmountExceedsRemaining, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H4 AC2 · Sınır dışı: yalnızca onay bekleyen siparişi olan (kalan 0) açık adisyona 0,01 TL ödeme reddedilir")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC2"), Trait("Kural", "B4-M2"), Trait("Tur", "Entegrasyon")]
    public async Task PaymentToBillWithOnlyPendingOrder_Returns409()
    {
        // Verilen: adisyon açık ama onaylı satırı yok, kalan 0
        var arranged = await ArrangeBillAsync(withPendingOrder: true, withApprovedOrder: false);
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        // Ne zaman
        var response = await PayAsync(cashier, arranged.BillId, "Cash", 0.01m);

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.AmountExceedsRemaining, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "Olmayan adisyon 404 NOT_FOUND döner")]
    [Trait("Tur", "Entegrasyon")]
    public async Task GetMissingBill_Returns404()
    {
        // Verilen
        var waiter = await StaffClientAsync(StaffRole.Waiter);

        // Ne zaman
        var response = await waiter.GetAsync("/api/bills/999999");

        // O zaman
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H4 AC3 · Giriş yapmamış kullanıcı ödeme kaydedemez (401)")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC3"), Trait("Tur", "Entegrasyon")]
    public async Task PaymentWithoutLogin_Returns401()
    {
        // Verilen
        var arranged = await ArrangeBillAsync();

        // Ne zaman
        var response = await PayAsync(factory.CreateClient(), arranged.BillId, "Cash", 100.00m);

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H4 AC3 · Garson ödeme kaydedemez (403 FORBIDDEN_ROLE)")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC3"), Trait("Tur", "Entegrasyon")]
    public async Task PaymentAsWaiter_Returns403()
    {
        // Verilen
        var arranged = await ArrangeBillAsync();
        var waiter = await StaffClientAsync(StaffRole.Waiter);

        // Ne zaman
        var response = await PayAsync(waiter, arranged.BillId, "Cash", 100.00m);

        // O zaman
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact(DisplayName = "B4-M2 · Adisyon toplamına yalnızca onaylı satırlar girer; onay bekleyen sipariş ayrı listelenir")]
    [Trait("Kural", "B4-M2"), Trait("Tur", "Entegrasyon")]
    public async Task GetBill_ExcludesPendingOrdersFromTotal()
    {
        // Verilen: 850 TL onaylı + 90 TL onay bekleyen
        var arranged = await ArrangeBillAsync(withPendingOrder: true);
        var waiter = await StaffClientAsync(StaffRole.Waiter);

        // Ne zaman
        var response = await waiter.GetAsync($"/api/bills/{arranged.BillId}");

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bill = await ReadJsonAsync(response);
        Assert.Equal(850.00m, bill.GetProperty("total").GetDecimal());
        Assert.Equal(850.00m, bill.GetProperty("remaining").GetDecimal());
        Assert.Equal(1, bill.GetProperty("items").GetArrayLength());
        Assert.Equal(1, bill.GetProperty("pendingOrders").GetArrayLength());
    }

    [Fact(DisplayName = "B4-M12 · Aynı Idempotency-Key ile ikinci ödeme isteği yeni kayıt oluşturmaz")]
    [Trait("Kural", "B4-M12"), Trait("Tur", "Entegrasyon")]
    public async Task SameIdempotencyKey_RecordsOnce()
    {
        // Verilen
        var arranged = await ArrangeBillAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);
        var key = Guid.NewGuid().ToString();
        var first = await ReadJsonAsync(await PayAsync(cashier, arranged.BillId, "Cash", 100.00m, key));

        // Ne zaman
        var second = await PayAsync(cashier, arranged.BillId, "Cash", 100.00m, key);

        // O zaman
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(
            first.GetProperty("payment").GetProperty("id").GetInt32(),
            (await ReadJsonAsync(second)).GetProperty("payment").GetProperty("id").GetInt32());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Payments.CountAsync(p => p.BillId == arranged.BillId));
    }

    [Fact(DisplayName = "B4-M4 · Aynı anda iki kasiyer kalan tutarın tamamını öderse yalnızca biri kaydedilir")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M4"), Trait("Tur", "Entegrasyon")]
    public async Task ConcurrentPayments_CannotExceedRemaining()
    {
        // Verilen: kalan 850 TL
        var arranged = await ArrangeBillAsync();
        var first = await StaffClientAsync(StaffRole.Cashier);
        var second = await StaffClientAsync(StaffRole.Manager);

        // Ne zaman: ikisi aynı anda 850 TL girer
        var responses = await Task.WhenAll(
            PayAsync(first, arranged.BillId, "Cash", 850.00m),
            PayAsync(second, arranged.BillId, "Card", 850.00m));

        // O zaman: biri kaydedilir, diğeri kapanmış adisyona ya da kalanı aşan tutara takılır
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(850.00m, await db.Payments.Where(p => p.BillId == arranged.BillId).SumAsync(p => p.Amount));
    }

    [Fact(DisplayName = "B4-M5 · Kapanmış adisyona ödeme eklenemez (409 BILL_CLOSED)")]
    [Trait("Kural", "B4-M5"), Trait("Tur", "Entegrasyon")]
    public async Task PaymentToClosedBill_Returns409()
    {
        // Verilen: hesap tamamen ödendi
        var arranged = await ArrangeBillAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);
        await PayAsync(cashier, arranged.BillId, "Cash", 850.00m);

        // Ne zaman
        var response = await PayAsync(cashier, arranged.BillId, "Cash", 10.00m);

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.BillClosed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Theory(DisplayName = "B1.3 · Tutar 0'dan büyük olmalı ve en fazla 2 ondalık basamak içermeli (400)")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    [InlineData("0")]
    [InlineData("100.555")]
    public async Task InvalidAmount_Returns400(string amount)
    {
        // Verilen
        var arranged = await ArrangeBillAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        // Ne zaman
        var response = await PayAsync(cashier, arranged.BillId, "Cash", decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture));

        // O zaman
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M12 · Idempotency-Key olmadan ödeme kaydedilemez (400)")]
    [Trait("Kural", "B4-M12"), Trait("Tur", "Entegrasyon")]
    public async Task MissingIdempotencyKey_Returns400()
    {
        // Verilen
        var arranged = await ArrangeBillAsync();
        var cashier = await StaffClientAsync(StaffRole.Cashier);

        // Ne zaman
        var response = await PayAsync(cashier, arranged.BillId, "Cash", 100.00m, key: "");

        // O zaman
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
