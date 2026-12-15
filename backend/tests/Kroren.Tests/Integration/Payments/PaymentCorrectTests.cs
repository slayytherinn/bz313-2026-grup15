using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Payments;

/// <summary>POST /api/payments/{id}/correct (CONTRACT Bölüm 4, madde 36–38, 43; Bölüm 5.3).</summary>
public class PaymentCorrectTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _lastTableNo = 1200;
    private static int _lastPin = 2000;

    private static LocalizedText Tr(string text) => new() { Tr = text };

    /// <summary>Masa 7 örneği: 2 Mercimek (90) + 1 Ayran (35) = 215 TL ve tek bir nakit ödeme.</summary>
    private sealed record Arranged(int BillId, int PaymentId, int SoupItemId);

    /// <param name="amount">Tutar bazlı ödemenin tutarı; 215 ise adisyon kapalıdır.</param>
    /// <param name="paySoupItems">true ise ödeme ürün bazlıdır: 2 Mercimek = 180 TL.</param>
    private async Task<Arranged> ArrangeAsync(decimal amount = 215.00m, bool paySoupItems = false, TimeSpan? recordedAgo = null)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var recordedAt = now - (recordedAgo ?? TimeSpan.Zero);

        var table = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N") };
        var category = new Category { Name = Tr("Test kategorisi"), SortOrder = 1 };
        var soup = new Product { Category = category, Name = Tr("Mercimek Çorbası"), Price = 90.00m };
        var ayran = new Product { Category = category, Name = Tr("Ayran"), Price = 35.00m };
        var cashier = new Staff { Username = $"kasa.{Guid.NewGuid():N}"[..20], FullName = "Ayşe Kaya", Role = StaffRole.Cashier, PasswordHash = "test-ozet" };
        var bill = new Bill { Table = table, OpenedAt = recordedAt };
        var order = new Order
        {
            Bill = bill, Status = OrderStatus.Approved, CreatedAt = recordedAt, DecidedAt = recordedAt, DecidedBy = cashier,
            IdempotencyKey = Guid.NewGuid().ToString(),
        };
        var soupItem = new OrderItem { Bill = bill, Product = soup, ProductNameTr = "Mercimek Çorbası", UnitPrice = 90.00m, Quantity = 2 };
        order.Items.Add(soupItem);
        order.Items.Add(new OrderItem { Bill = bill, Product = ayran, ProductNameTr = "Ayran", UnitPrice = 35.00m, Quantity = 1 });
        db.Orders.Add(order);

        var payment = new Payment
        {
            Bill = bill, Method = PaymentMethod.Cash, Amount = paySoupItems ? 180.00m : amount, RecordedAt = recordedAt,
            RecordedBy = cashier, IdempotencyKey = Guid.NewGuid().ToString(),
        };
        if (paySoupItems)
            payment.Items.Add(new PaymentItem { OrderItem = soupItem, Quantity = 2 });
        db.Payments.Add(payment);

        if (payment.Amount == 215.00m)
        {
            bill.Status = BillStatus.Closed;
            bill.ClosedAt = recordedAt;
        }
        await db.SaveChangesAsync();
        return new Arranged(bill.Id, payment.Id, soupItem.Id);
    }

    private async Task<(HttpClient Client, Staff Staff, string? Pin)> StaffAsync(StaffRole role)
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
        string? pin = null;
        if (role == StaffRole.Manager)
        {
            pin = Interlocked.Increment(ref _lastPin).ToString();
            staff.ApprovalPinHash = factory.Services.GetRequiredService<IPasswordHasher<Staff>>().HashPassword(staff, pin);
        }
        db.Staff.Add(staff);
        await db.SaveChangesAsync();

        var client = factory.CreateClient();
        var token = factory.Services.GetRequiredService<TokenService>().CreateStaffToken(staff.Id, staff.Username, role).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (client, staff, pin);
    }

    private static Task<HttpResponseMessage> CorrectAsync(
        HttpClient client, int paymentId, string reason, string? pin, string? idempotencyKey, params (string Method, decimal Amount)[] payments)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/payments/{paymentId}/correct")
        {
            Content = JsonContent.Create(new
            {
                reason,
                approvalPin = pin,
                payments = payments.Select(p => new { method = p.Method, amount = p.Amount }).ToArray(),
            }),
        };
        if (idempotencyKey is not null)
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        return client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> CorrectAsync(HttpClient client, int paymentId, string? pin, params (string Method, decimal Amount)[] payments) =>
        CorrectAsync(client, paymentId, "Müşteri bölerek ödedi.", pin, Guid.NewGuid().ToString(), payments);

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await ReadJsonAsync(response)).GetProperty("code").GetString();

    [Fact(DisplayName = "B4-M37 · Kasiyer PIN'le 215 TL nakdi 115 kart + 100 nakit olarak böler: eski ödeme iptal, adisyon kapalı kalır, kayıt oluşur")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M37"), Trait("Tur", "Entegrasyon")]
    public async Task CashierWithPin_SplitsPayment()
    {
        // Verilen: 215 TL'nin tamamı nakit ödendi, adisyon kapandı
        var a = await ArrangeAsync();
        var (cashier, _, _) = await StaffAsync(StaffRole.Cashier);
        var (_, manager, pin) = await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var response = await CorrectAsync(cashier, a.PaymentId, pin, ("Card", 115.00m), ("Cash", 100.00m));

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var cancelled = body.GetProperty("cancelledPayment");
        Assert.Equal(a.PaymentId, cancelled.GetProperty("id").GetInt32());
        Assert.NotEqual(JsonValueKind.Null, cancelled.GetProperty("cancelledAt").ValueKind);
        Assert.Equal(manager.Id, cancelled.GetProperty("cancelApprovedBy").GetProperty("id").GetInt32());

        var added = body.GetProperty("newPayments").EnumerateArray().ToList();
        Assert.Equal(2, added.Count);
        Assert.All(added, p => Assert.Equal(a.PaymentId, p.GetProperty("correctedFromPaymentId").GetInt32()));
        Assert.Equal(["Card", "Cash"], added.Select(p => p.GetProperty("method").GetString()));
        Assert.Equal([115.00m, 100.00m], added.Select(p => p.GetProperty("amount").GetDecimal()));

        var bill = body.GetProperty("bill");
        Assert.Equal("Closed", bill.GetProperty("status").GetString());
        Assert.Equal(0.00m, bill.GetProperty("remaining").GetDecimal());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var log = await db.AuditLogs.SingleAsync(l => l.EntityId == a.PaymentId && l.Action == AuditAction.PaymentCorrected);
        Assert.Equal("Müşteri bölerek ödedi.", log.Note);
        var keys = await db.Payments.Where(p => p.CorrectedFromPaymentId == a.PaymentId).OrderBy(p => p.Id).Select(p => p.IdempotencyKey).ToListAsync();
        Assert.NotNull(keys[0]);
        Assert.Null(keys[1]);
    }

    [Fact(DisplayName = "B4-M38 · Yönetici PIN girmeden yöntemi değiştirir (100 nakit → 100 kart); açık adisyonun kalanı değişmez")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M38"), Trait("Tur", "Entegrasyon")]
    public async Task ManagerWithoutPin_ChangesMethod()
    {
        var a = await ArrangeAsync(amount: 100.00m);
        var (manager, managerStaff, _) = await StaffAsync(StaffRole.Manager);

        var response = await CorrectAsync(manager, a.PaymentId, pin: null, ("Card", 100.00m));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(managerStaff.Id, body.GetProperty("cancelledPayment").GetProperty("cancelApprovedBy").GetProperty("id").GetInt32());
        Assert.Equal("Open", body.GetProperty("bill").GetProperty("status").GetString());
        Assert.Equal(115.00m, body.GetProperty("bill").GetProperty("remaining").GetDecimal());
    }

    [Fact(DisplayName = "B4-M43 · Ürün bazlı ödeme düzeltilince ürünleri ilk yeni ödemeye taşınır; ödenmiş adet değişmez")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M43"), Trait("Tur", "Entegrasyon")]
    public async Task ItemPayment_ItemsMoveToFirstNewPayment()
    {
        // Verilen: 2 Mercimek ürün bazlı olarak 180 TL nakit ödendi
        var a = await ArrangeAsync(paySoupItems: true);
        var (manager, _, _) = await StaffAsync(StaffRole.Manager);

        // Ne zaman: 100 kart + 80 nakit olarak düzeltilir
        var response = await CorrectAsync(manager, a.PaymentId, pin: null, ("Card", 100.00m), ("Cash", 80.00m));

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var added = body.GetProperty("newPayments").EnumerateArray().ToList();
        var item = Assert.Single(added[0].GetProperty("items").EnumerateArray());
        Assert.Equal(a.SoupItemId, item.GetProperty("orderItemId").GetInt32());
        Assert.Equal(2, item.GetProperty("quantity").GetInt32());
        Assert.Empty(added[1].GetProperty("items").EnumerateArray());
        var soupLine = body.GetProperty("bill").GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("orderItemId").GetInt32() == a.SoupItemId);
        Assert.Equal(2, soupLine.GetProperty("paidQuantity").GetInt32());
    }

    [Fact(DisplayName = "B4-M37 · Yeni ödemelerin toplamı eski tutara eşit değilse düzeltme yapılmaz (400 VALIDATION_FAILED); hiçbir şey değişmez")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M37"), Trait("Tur", "Entegrasyon")]
    public async Task TotalNotEqual_Returns400()
    {
        var a = await ArrangeAsync();
        var (manager, _, _) = await StaffAsync(StaffRole.Manager);

        var response = await CorrectAsync(manager, a.PaymentId, pin: null, ("Card", 115.00m), ("Cash", 99.99m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, await CodeAsync(response));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Null((await db.Payments.SingleAsync(p => p.Id == a.PaymentId)).CancelledAt);
        Assert.False(await db.Payments.AnyAsync(p => p.CorrectedFromPaymentId == a.PaymentId));
    }

    [Fact(DisplayName = "B4-M12 · Aynı Idempotency-Key ile gelen ikinci düzeltme ilk yanıtı döner; yeni ödemeler bir kez yazılır")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M12"), Trait("Tur", "Entegrasyon")]
    public async Task SameKeyTwice_ReturnsFirstResponse()
    {
        // Verilen
        var a = await ArrangeAsync();
        var (manager, _, _) = await StaffAsync(StaffRole.Manager);
        var key = Guid.NewGuid().ToString();

        // Ne zaman: aynı istek aynı anahtarla iki kez gönderilir
        var first = await CorrectAsync(manager, a.PaymentId, "Müşteri bölerek ödedi.", null, key, ("Card", 115.00m), ("Cash", 100.00m));
        var second = await CorrectAsync(manager, a.PaymentId, "Müşteri bölerek ödedi.", null, key, ("Card", 115.00m), ("Cash", 100.00m));

        // O zaman
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        static List<int> Ids(JsonElement body) =>
            body.GetProperty("newPayments").EnumerateArray().Select(p => p.GetProperty("id").GetInt32()).ToList();
        Assert.Equal(Ids(await ReadJsonAsync(first)), Ids(await ReadJsonAsync(second)));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(2, await db.Payments.CountAsync(p => p.CorrectedFromPaymentId == a.PaymentId));
        Assert.Equal(1, await db.AuditLogs.CountAsync(l => l.EntityId == a.PaymentId && l.Action == AuditAction.PaymentCorrected));
    }

    [Fact(DisplayName = "B4-M12 · Idempotency-Key başlığı olmadan düzeltme yapılmaz (400 VALIDATION_FAILED)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M12"), Trait("Tur", "Entegrasyon")]
    public async Task WithoutKey_Returns400()
    {
        var a = await ArrangeAsync();
        var (manager, _, _) = await StaffAsync(StaffRole.Manager);

        var response = await CorrectAsync(manager, a.PaymentId, "Müşteri bölerek ödedi.", null, idempotencyKey: null, ("Card", 215.00m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, await CodeAsync(response));
    }

    [Fact(DisplayName = "B4-M36 · Aynı ödemeye aynı anda iki düzeltme gelirse biri kabul edilir, diğeri 409 alır")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task ConcurrentCorrections_OnlyOneSucceeds()
    {
        // Verilen
        var a = await ArrangeAsync();
        var (first, _, _) = await StaffAsync(StaffRole.Manager);
        var (second, _, _) = await StaffAsync(StaffRole.Manager);

        // Ne zaman: farklı anahtarlarla aynı anda
        var responses = await Task.WhenAll(
            CorrectAsync(first, a.PaymentId, pin: null, ("Card", 215.00m)),
            CorrectAsync(second, a.PaymentId, pin: null, ("Card", 115.00m), ("Cash", 100.00m)));

        // O zaman
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        var conflict = Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(ErrorCodes.PaymentAlreadyCancelled, await CodeAsync(conflict));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.AuditLogs.CountAsync(l => l.EntityId == a.PaymentId && l.Action == AuditAction.PaymentCorrected));
    }

    [Fact(DisplayName = "B4-M36 · İptal edilmiş ödeme düzeltilemez (409 PAYMENT_ALREADY_CANCELLED)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task CorrectCancelledPayment_Returns409()
    {
        var a = await ArrangeAsync(amount: 100.00m);
        var (manager, _, _) = await StaffAsync(StaffRole.Manager);
        await manager.PostAsJsonAsync($"/api/payments/{a.PaymentId}/cancel", new { reason = "Yanlış masaya girildi." });

        var response = await CorrectAsync(manager, a.PaymentId, pin: null, ("Card", 100.00m));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.PaymentAlreadyCancelled, await CodeAsync(response));
    }

    [Fact(DisplayName = "B4-M36 · Önceki iş gününde kaydedilmiş ödeme düzeltilemez (409 PAYMENT_OUTSIDE_BUSINESS_DAY)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task CorrectFromPreviousBusinessDay_Returns409()
    {
        var a = await ArrangeAsync(recordedAgo: TimeSpan.FromDays(2));
        var (manager, _, _) = await StaffAsync(StaffRole.Manager);

        var response = await CorrectAsync(manager, a.PaymentId, pin: null, ("Card", 215.00m));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.PaymentOutsideBusinessDay, await CodeAsync(response));
    }

    [Fact(DisplayName = "B4-M38 · Kasiyer yanlış PIN'le düzeltme yapamaz (403 INVALID_APPROVAL_PIN)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M38"), Trait("Tur", "Entegrasyon")]
    public async Task CashierWithWrongPin_Returns403()
    {
        var a = await ArrangeAsync();
        var (cashier, _, _) = await StaffAsync(StaffRole.Cashier);
        await StaffAsync(StaffRole.Manager);

        var response = await CorrectAsync(cashier, a.PaymentId, "0000", ("Card", 215.00m));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ErrorCodes.InvalidApprovalPin, await CodeAsync(response));
    }

    [Fact(DisplayName = "H4 AC3 · Garson ödemeyi düzeltemez (403 FORBIDDEN_ROLE)")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC3"), Trait("Kural", "B4-M38"), Trait("Tur", "Entegrasyon")]
    public async Task CorrectAsWaiter_Returns403()
    {
        var a = await ArrangeAsync();
        var (waiter, _, _) = await StaffAsync(StaffRole.Waiter);

        var response = await CorrectAsync(waiter, a.PaymentId, "1234", ("Card", 215.00m));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ErrorCodes.ForbiddenRole, await CodeAsync(response));
    }

    [Fact(DisplayName = "H4 AC3 · Oturum açmadan ödeme düzeltilemez (401)")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC3"), Trait("Kural", "B4-M37"), Trait("Tur", "Entegrasyon")]
    public async Task CorrectWithoutToken_Returns401()
    {
        var a = await ArrangeAsync();

        var response = await CorrectAsync(factory.CreateClient(), a.PaymentId, "1234", ("Card", 215.00m));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "B4-M37 · Olmayan ödeme düzeltilemez (404 NOT_FOUND)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M37"), Trait("Tur", "Entegrasyon")]
    public async Task CorrectMissingPayment_Returns404()
    {
        var (manager, _, _) = await StaffAsync(StaffRole.Manager);

        var response = await CorrectAsync(manager, 999_999, pin: null, ("Card", 215.00m));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, await CodeAsync(response));
    }

    [Fact(DisplayName = "B1.3 · Düzeltme nedeni 3 karakterden kısa olamaz (400 VALIDATION_FAILED)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task CorrectWithShortReason_Returns400()
    {
        var a = await ArrangeAsync();
        var (manager, _, _) = await StaffAsync(StaffRole.Manager);

        var response = await CorrectAsync(manager, a.PaymentId, "ok", null, Guid.NewGuid().ToString(), ("Card", 215.00m));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, await CodeAsync(response));
    }
}
