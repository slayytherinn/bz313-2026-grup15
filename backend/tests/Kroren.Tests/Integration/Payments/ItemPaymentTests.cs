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
/// Ürün seçerek ödeme ve tutar hesaplama (CONTRACT Bölüm 4, madde 40–41; Bölüm 5.3).
/// </summary>
public class ItemPaymentTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _lastTableNo = 900;

    private static LocalizedText Tr(string text) => new() { Tr = text };

    /// <summary>Onaylı 2 Mercimek (90) + 1 Ayran (35) = 215 TL; ayrıca onay bekleyen siparişte 1 Ayran.</summary>
    private sealed record Arranged(int BillId, int SoupItemId, int AyranItemId, int PendingItemId);

    private async Task<Arranged> ArrangeAsync(bool withPendingOrder = true)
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

        var approved = new Order
        {
            Bill = bill, Status = OrderStatus.Approved, CreatedAt = now, DecidedAt = now, DecidedBy = cashier,
            IdempotencyKey = Guid.NewGuid().ToString(),
        };
        var soupItem = new OrderItem { Bill = bill, Product = soup, ProductNameTr = "Mercimek Çorbası", UnitPrice = 90.00m, Quantity = 2 };
        var ayranItem = new OrderItem { Bill = bill, Product = ayran, ProductNameTr = "Ayran", UnitPrice = 35.00m, Quantity = 1 };
        approved.Items.Add(soupItem);
        approved.Items.Add(ayranItem);

        var pending = new Order { Bill = bill, CreatedAt = now, IdempotencyKey = Guid.NewGuid().ToString() };
        var pendingItem = new OrderItem { Bill = bill, Product = ayran, ProductNameTr = "Ayran", UnitPrice = 35.00m, Quantity = 1 };
        pending.Items.Add(pendingItem);

        db.Orders.Add(approved);
        if (withPendingOrder)
            db.Orders.Add(pending);
        await db.SaveChangesAsync();
        return new Arranged(bill.Id, soupItem.Id, ayranItem.Id, withPendingOrder ? pendingItem.Id : 0);
    }

    private Task<HttpClient> CashierAsync() => StaffAsync(StaffRole.Cashier);

    private async Task<HttpClient> StaffAsync(StaffRole role)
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

    private static Task<HttpResponseMessage> PayAsync(HttpClient client, int billId, object body, string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/bills/{billId}/payments") { Content = JsonContent.Create(body) };
        request.Headers.Add("Idempotency-Key", idempotencyKey ?? Guid.NewGuid().ToString());
        return client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> QuoteAsync(HttpClient client, int billId, params (int OrderItemId, int Quantity)[] lines) =>
        client.PostAsJsonAsync($"/api/bills/{billId}/payment-quote", new
        {
            items = lines.Select(l => new { orderItemId = l.OrderItemId, quantity = l.Quantity }).ToArray(),
        });

    /// <summary>Hatalı ürün listeleri: boş liste, aynı satır iki kez, 0 adet.</summary>
    private static (int OrderItemId, int Quantity)[] BadLines(string kind, Arranged a) => kind switch
    {
        "bos" => [],
        "tekrar" => [(a.SoupItemId, 1), (a.SoupItemId, 1)],
        "sifir" => [(a.SoupItemId, 0)],
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static object Items(string method, params (int OrderItemId, int Quantity)[] lines) => new
    {
        method,
        items = lines.Select(l => new { orderItemId = l.OrderItemId, quantity = l.Quantity }).ToArray(),
    };

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact(DisplayName = "H4 AC1 · 1 Mercimek seçilerek ödenir: tutarı sunucu 90 TL hesaplar, satırın ödenmiş adedi 1 olur")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC1"), Trait("Kural", "B4-M40"), Trait("Tur", "Entegrasyon")]
    public async Task PayOneSoup_ServerCalculatesAmount()
    {
        // Verilen
        var a = await ArrangeAsync();
        var cashier = await CashierAsync();

        // Ne zaman
        var response = await PayAsync(cashier, a.BillId, Items("Card", (a.SoupItemId, 1)));

        // O zaman
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var payment = body.GetProperty("payment");
        Assert.Equal(90.00m, payment.GetProperty("amount").GetDecimal());
        Assert.Equal(a.SoupItemId, payment.GetProperty("items")[0].GetProperty("orderItemId").GetInt32());
        var bill = body.GetProperty("bill");
        Assert.Equal(125.00m, bill.GetProperty("remaining").GetDecimal());
        var soupLine = bill.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("orderItemId").GetInt32() == a.SoupItemId);
        Assert.Equal(1, soupLine.GetProperty("paidQuantity").GetInt32());
    }

    [Fact(DisplayName = "B4-M41 · Ödenmiş adet yeniden ödenemez (409 ORDER_ITEM_NOT_PAYABLE, QuantityTooLarge)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M41"), Trait("Tur", "Entegrasyon")]
    public async Task PaySameItemTwice_Returns409()
    {
        // Verilen: 2 Mercimeğin ikisi de ödendi
        var a = await ArrangeAsync();
        var cashier = await CashierAsync();
        await PayAsync(cashier, a.BillId, Items("Cash", (a.SoupItemId, 2)));

        // Ne zaman
        var response = await PayAsync(cashier, a.BillId, Items("Card", (a.SoupItemId, 1)));

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(ErrorCodes.OrderItemNotPayable, body.GetProperty("code").GetString());
        Assert.Equal("QuantityTooLarge", body.GetProperty("details")[0].GetProperty("reason").GetString());
    }

    [Fact(DisplayName = "B4-M41 · Onay bekleyen siparişin satırı ödenemez (409 ORDER_ITEM_NOT_PAYABLE, NotApproved)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M41"), Trait("Tur", "Entegrasyon")]
    public async Task PayPendingItem_Returns409()
    {
        var a = await ArrangeAsync();
        var cashier = await CashierAsync();

        var response = await PayAsync(cashier, a.BillId, Items("Cash", (a.PendingItemId, 1)));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("NotApproved", (await ReadJsonAsync(response)).GetProperty("details")[0].GetProperty("reason").GetString());
    }

    [Fact(DisplayName = "B4-M41 · Ürün bazlı tutar kalanı aşamaz (409 AMOUNT_EXCEEDS_REMAINING)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M41"), Trait("Tur", "Entegrasyon")]
    public async Task ItemAmountAboveRemaining_Returns409()
    {
        // Verilen: 215 TL'nin 200 TL'si tutar bazlı ödendi, kalan 15 TL; ürünlerin hiçbiri "ödenmiş" değil
        var a = await ArrangeAsync();
        var cashier = await CashierAsync();
        await PayAsync(cashier, a.BillId, new { method = "Cash", amount = 200.00m });

        // Ne zaman: 1 Ayran (35 TL) seçilir
        var response = await PayAsync(cashier, a.BillId, Items("Card", (a.AyranItemId, 1)));

        // O zaman: kalan tutar kesindir (madde 42)
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.AmountExceedsRemaining, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M40 · Tutar ve ürün listesi birlikte gönderilemez (400 VALIDATION_FAILED)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M40"), Trait("Tur", "Entegrasyon")]
    public async Task AmountAndItems_Returns400()
    {
        var a = await ArrangeAsync();
        var cashier = await CashierAsync();

        var response = await PayAsync(cashier, a.BillId, new
        {
            method = "Cash",
            amount = 90.00m,
            items = new[] { new { orderItemId = a.SoupItemId, quantity = 1 } },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M40 · Tutar hesaplama (payment-quote) 1 Mercimek + 1 Ayran için 125 TL döner ve hiçbir şey kaydetmez")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M40"), Trait("Tur", "Entegrasyon")]
    public async Task Quote_ReturnsAmountWithoutSaving()
    {
        // Verilen
        var a = await ArrangeAsync();
        var cashier = await CashierAsync();

        // Ne zaman
        var response = await cashier.PostAsJsonAsync($"/api/bills/{a.BillId}/payment-quote", new
        {
            items = new[] { new { orderItemId = a.SoupItemId, quantity = 1 }, new { orderItemId = a.AyranItemId, quantity = 1 } },
        });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(125.00m, (await ReadJsonAsync(response)).GetProperty("amount").GetDecimal());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Payments.AnyAsync(p => p.BillId == a.BillId));
    }

    [Fact(DisplayName = "B4-M5 · Kapanmış adisyon için tutar hesaplanmaz (409 BILL_CLOSED)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M5"), Trait("Tur", "Entegrasyon")]
    public async Task QuoteOnClosedBill_Returns409()
    {
        // Verilen: bütün ürünler seçilerek ödendi, adisyon kapandı
        var a = await ArrangeAsync(withPendingOrder: false);
        var cashier = await CashierAsync();
        var paid = await PayAsync(cashier, a.BillId, Items("Cash", (a.SoupItemId, 2), (a.AyranItemId, 1)));
        Assert.Equal("Closed", (await ReadJsonAsync(paid)).GetProperty("bill").GetProperty("status").GetString());

        // Ne zaman
        var response = await cashier.PostAsJsonAsync($"/api/bills/{a.BillId}/payment-quote", new
        {
            items = new[] { new { orderItemId = a.SoupItemId, quantity = 1 } },
        });

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.BillClosed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Theory(DisplayName = "B4-M40 · Hatalı ürün listesiyle ödeme yapılamaz (400 VALIDATION_FAILED): boş liste, tekrarlı satır, 0 adet")]
    [InlineData("bos")]
    [InlineData("tekrar")]
    [InlineData("sifir")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M40"), Trait("Tur", "Entegrasyon")]
    public async Task PayWithBadItemList_Returns400(string kind)
    {
        // Verilen
        var a = await ArrangeAsync();
        var cashier = await CashierAsync();

        // Ne zaman
        var response = await PayAsync(cashier, a.BillId, Items("Cash", BadLines(kind, a)));

        // O zaman: hata döner ve ödeme kaydedilmez
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(await db.Payments.AnyAsync(p => p.BillId == a.BillId));
    }

    [Fact(DisplayName = "B4-M41 · İptal edilmiş ödemenin ürünleri yeniden ödenebilir (yalnızca iptal edilmemiş ödemeler sayılır)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M41"), Trait("Tur", "Entegrasyon")]
    public async Task ItemsOfCancelledPayment_CanBePaidAgain()
    {
        // Verilen: 2 Mercimek ödendi, sonra bu ödeme iptal edildi (iptal ucu henüz yok; alanlar doğrudan yazılır)
        var a = await ArrangeAsync();
        var cashier = await CashierAsync();
        var first = await PayAsync(cashier, a.BillId, Items("Cash", (a.SoupItemId, 2)));
        var firstId = (await ReadJsonAsync(first)).GetProperty("payment").GetProperty("id").GetInt32();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var payment = await db.Payments.SingleAsync(p => p.Id == firstId);
            payment.CancelledAt = DateTimeOffset.UtcNow;
            payment.CancelledByStaffId = payment.RecordedByStaffId;
            payment.CancelApprovedByStaffId = payment.RecordedByStaffId;
            payment.CancelReason = "Yanlış masaya girildi.";
            await db.SaveChangesAsync();
        }

        // Ne zaman: aynı 2 Mercimek yeniden ödenir
        var response = await PayAsync(cashier, a.BillId, Items("Card", (a.SoupItemId, 2)));

        // O zaman: kabul edilir; iptal edilen ödeme ödenmiş adede sayılmaz
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var bill = (await ReadJsonAsync(response)).GetProperty("bill");
        Assert.Equal(35.00m, bill.GetProperty("remaining").GetDecimal());
        var soupLine = bill.GetProperty("items").EnumerateArray().Single(i => i.GetProperty("orderItemId").GetInt32() == a.SoupItemId);
        Assert.Equal(2, soupLine.GetProperty("paidQuantity").GetInt32());
    }

    [Fact(DisplayName = "B4-M12 · Ürün bazlı ödeme aynı Idempotency-Key ile tekrar gelirse ödeme ve ödeme satırları ikinci kez yazılmaz")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M12"), Trait("Tur", "Entegrasyon")]
    public async Task ItemPaymentReplay_DoesNotDuplicatePaymentItems()
    {
        // Verilen
        var a = await ArrangeAsync();
        var cashier = await CashierAsync();
        var key = Guid.NewGuid().ToString();
        var body = Items("Cash", (a.SoupItemId, 1), (a.AyranItemId, 1));

        // Ne zaman: aynı istek aynı anahtarla iki kez gönderilir
        var first = await PayAsync(cashier, a.BillId, body, key);
        var second = await PayAsync(cashier, a.BillId, body, key);

        // O zaman: ikisi de aynı ödemeyi döner; veritabanında tek ödeme ve iki ödeme satırı vardır
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        var firstId = (await ReadJsonAsync(first)).GetProperty("payment").GetProperty("id").GetInt32();
        Assert.Equal(firstId, (await ReadJsonAsync(second)).GetProperty("payment").GetProperty("id").GetInt32());
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Payments.CountAsync(p => p.BillId == a.BillId));
        Assert.Equal(2, await db.PaymentItems.CountAsync(p => p.PaymentId == firstId));
    }

    [Theory(DisplayName = "B4-M40 · Hatalı ürün listesiyle tutar hesaplanmaz (payment-quote 400 VALIDATION_FAILED)")]
    [InlineData("bos")]
    [InlineData("tekrar")]
    [InlineData("sifir")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M40"), Trait("Tur", "Entegrasyon")]
    public async Task QuoteWithBadItemList_Returns400(string kind)
    {
        var a = await ArrangeAsync();
        var cashier = await CashierAsync();

        var response = await QuoteAsync(cashier, a.BillId, BadLines(kind, a));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H4 AC3 · Oturum açmadan tutar hesaplanmaz (payment-quote 401)")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC3"), Trait("Kural", "B4-M40"), Trait("Tur", "Entegrasyon")]
    public async Task QuoteWithoutToken_Returns401()
    {
        var a = await ArrangeAsync();
        var anonymous = factory.CreateClient();

        var response = await QuoteAsync(anonymous, a.BillId, (a.SoupItemId, 1));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H4 AC3 · Garson tutar hesaplatamaz (payment-quote 403 FORBIDDEN_ROLE)")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC3"), Trait("Kural", "B4-M40"), Trait("Tur", "Entegrasyon")]
    public async Task QuoteAsWaiter_Returns403()
    {
        var a = await ArrangeAsync();
        var waiter = await StaffAsync(StaffRole.Waiter);

        var response = await QuoteAsync(waiter, a.BillId, (a.SoupItemId, 1));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ErrorCodes.ForbiddenRole, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M40 · Olmayan adisyon için tutar hesaplanmaz (payment-quote 404 NOT_FOUND)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M40"), Trait("Tur", "Entegrasyon")]
    public async Task QuoteOnMissingBill_Returns404()
    {
        var a = await ArrangeAsync();
        var cashier = await CashierAsync();

        var response = await QuoteAsync(cashier, 999_999, (a.SoupItemId, 1));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M41 · Onay bekleyen satır için tutar hesaplanmaz (payment-quote 409 ORDER_ITEM_NOT_PAYABLE)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M41"), Trait("Tur", "Entegrasyon")]
    public async Task QuoteOnPendingItem_Returns409()
    {
        var a = await ArrangeAsync();
        var cashier = await CashierAsync();

        var response = await QuoteAsync(cashier, a.BillId, (a.PendingItemId, 1));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await ReadJsonAsync(response);
        Assert.Equal(ErrorCodes.OrderItemNotPayable, body.GetProperty("code").GetString());
        Assert.Equal("NotApproved", body.GetProperty("details")[0].GetProperty("reason").GetString());
    }
}
