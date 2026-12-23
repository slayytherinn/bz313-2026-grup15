using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Reports;

/// <summary>GET /api/reports/daily, /cancellations ve POST /api/reports/daily/{date}/close (CONTRACT 5.4, madde 44–46; H15).</summary>
public class ReportsTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _tableNo = 2000;

    private async Task<HttpClient> StaffAsync(StaffRole role)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff { Username = $"{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}"[..24], FullName = $"Deneme {role}", Role = role, PasswordHash = "test-ozet" };
        db.Staff.Add(staff);
        await db.SaveChangesAsync();

        var client = factory.CreateClient();
        var token = factory.Services.GetRequiredService<TokenService>().CreateStaffToken(staff.Id, staff.Username, role).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private DateOnly Today() => BusinessDay.Of(factory.Services.GetRequiredService<TimeProvider>().GetUtcNow());

    private static async Task<JsonElement> GetJsonOkAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadJsonAsync(response);
    }

    private async Task<(int OrderId, int BillId)> SubmitAndApproveAsync(HttpClient manager)
    {
        var t = await ArrangeAsync(factory);
        var submit = await SubmitAsync(Client(factory, t.Token), SampleOrder(t));
        Assert.Equal(HttpStatusCode.Created, submit.StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var order = await db.Set<Order>().AsNoTracking().OrderByDescending(o => o.Id).FirstAsync();

        var approve = await manager.PostAsJsonAsync($"/api/orders/{order.Id}/approve", new { });
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
        return (order.Id, Convert.ToInt32(order.BillId));
    }

    private static async Task PayAsync(HttpClient client, int billId, string method, decimal amount)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/bills/{billId}/payments")
        {
            Content = JsonContent.Create(new { method, amount }),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.Created, (await client.SendAsync(request)).StatusCode);
    }

    /// <summary>Belirli bir ana kaydedilmiş nakit ödemeyi doğrudan veritabanına ekler (iş günü sınırı testi için).</summary>
    private async Task AddCashPaymentAsync(DateTimeOffset at, decimal amount)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff { Username = $"sinir.{Guid.NewGuid():N}"[..24], FullName = "Sınır Deneme", Role = StaffRole.Cashier, PasswordHash = "test-ozet" };
        var bill = new Bill { Table = new DiningTable { No = Interlocked.Increment(ref _tableNo), QrKey = Guid.NewGuid().ToString("N") }, OpenedAt = at };
        db.Payments.Add(new Payment { Bill = bill, Method = PaymentMethod.Cash, Amount = amount, RecordedAt = at, RecordedBy = staff, IdempotencyKey = Guid.NewGuid().ToString() });
        await db.SaveChangesAsync();
    }

    // ---- GET /api/reports/daily ----

    [Fact(DisplayName = "H15 · Gün sonu raporu: giriş yoksa 401")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task Daily_WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/api/reports/daily?date=2020-03-10");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H15 · Gün sonu raporu: kasiyer 403 alır")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task Daily_AsCashier_Returns403()
    {
        var cashier = await StaffAsync(StaffRole.Cashier);

        var response = await cashier.GetAsync("/api/reports/daily?date=2020-03-10");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory(DisplayName = "H15 · Gün sonu raporu: geçersiz tarih 400 VALIDATION_FAILED")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    [InlineData("abc")]
    [InlineData("2026-13-40")]
    [InlineData("05.12.2026")]
    public async Task Daily_InvalidDate_Returns400(string date)
    {
        var manager = await StaffAsync(StaffRole.Manager);

        var response = await manager.GetAsync($"/api/reports/daily?date={date}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H15 · Satışı olmayan günde toplamlar 0,00, ürün listesi boş, topProduct null; iş günü 05.00'te başlar")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B4-M44"), Trait("Tur", "Entegrasyon")]
    public async Task Daily_EmptyDay_ReturnsZeros()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var report = await GetJsonOkAsync(manager, "/api/reports/daily?date=2020-03-10");

        // O zaman
        Assert.Equal("2020-03-10", report.GetProperty("date").GetString());
        Assert.Equal(0.00m, report.GetProperty("cashTotal").GetDecimal());
        Assert.Equal(0.00m, report.GetProperty("cardTotal").GetDecimal());
        Assert.Equal(0.00m, report.GetProperty("grandTotal").GetDecimal());
        Assert.Equal(JsonValueKind.Null, report.GetProperty("topProduct").ValueKind);
        Assert.Equal(0, report.GetProperty("products").GetArrayLength());
        Assert.Equal(new DateTimeOffset(2020, 3, 10, 2, 0, 0, TimeSpan.Zero), report.GetProperty("businessDay").GetProperty("start").GetDateTimeOffset());
        Assert.Equal(new DateTimeOffset(2020, 3, 11, 2, 0, 0, TimeSpan.Zero), report.GetProperty("businessDay").GetProperty("end").GetDateTimeOffset());
    }

    [Fact(DisplayName = "H15 · Onaylanan sipariş ve kaydedilen ödemeler rapora girer (nakit + kart = genel toplam)")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B4-M44"), Trait("Tur", "Entegrasyon")]
    public async Task Daily_CountsApprovedOrderAndPayments()
    {
        // Verilen: bugünün raporu (diğer verilerden etkilenmemek için fark alınır)
        var manager = await StaffAsync(StaffRole.Manager);
        var url = $"/api/reports/daily?date={Today():yyyy-MM-dd}";
        var before = await GetJsonOkAsync(manager, url);

        // Ne zaman: sipariş onaylanır, 10,00 nakit ve 5,00 kart ödeme kaydedilir
        var (_, billId) = await SubmitAndApproveAsync(manager);
        await PayAsync(manager, billId, "Cash", 10.00m);
        await PayAsync(manager, billId, "Card", 5.00m);
        var after = await GetJsonOkAsync(manager, url);

        // O zaman
        Assert.Equal(before.GetProperty("cashTotal").GetDecimal() + 10.00m, after.GetProperty("cashTotal").GetDecimal());
        Assert.Equal(before.GetProperty("cardTotal").GetDecimal() + 5.00m, after.GetProperty("cardTotal").GetDecimal());
        Assert.Equal(before.GetProperty("grandTotal").GetDecimal() + 15.00m, after.GetProperty("grandTotal").GetDecimal());
        Assert.Equal(
            before.GetProperty("orderCounts").GetProperty("approved").GetInt32() + 1,
            after.GetProperty("orderCounts").GetProperty("approved").GetInt32());
        Assert.True(after.GetProperty("products").GetArrayLength() >= 1);
        Assert.NotEqual(JsonValueKind.Null, after.GetProperty("topProduct").ValueKind);
    }

    [Fact(DisplayName = "H15 · İş günü sınırı: 04.59'daki ödeme önceki güne, 05.00'teki yeni güne yazılır")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B4-M44"), Trait("Tur", "Entegrasyon")]
    public async Task Daily_PaymentsAtBoundary_FallOnCorrectDay()
    {
        // Verilen: 11 Mayıs 2020 04.59 İstanbul = 01.59Z, 05.00 İstanbul = 02.00Z
        var manager = await StaffAsync(StaffRole.Manager);
        await AddCashPaymentAsync(new DateTimeOffset(2020, 5, 11, 1, 59, 0, TimeSpan.Zero), 10.00m);
        await AddCashPaymentAsync(new DateTimeOffset(2020, 5, 11, 2, 0, 0, TimeSpan.Zero), 20.00m);

        // Ne zaman
        var previous = await GetJsonOkAsync(manager, "/api/reports/daily?date=2020-05-10");
        var next = await GetJsonOkAsync(manager, "/api/reports/daily?date=2020-05-11");

        // O zaman
        Assert.Equal(10.00m, previous.GetProperty("cashTotal").GetDecimal());
        Assert.Equal(20.00m, next.GetProperty("cashTotal").GetDecimal());
    }

    [Fact(DisplayName = "H15 · Gün sonu raporu ve günü kapatma: ileri tarih 400 VALIDATION_FAILED")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task DailyAndClose_FutureDate_Returns400()
    {
        var manager = await StaffAsync(StaffRole.Manager);
        var tomorrow = $"{Today().AddDays(1):yyyy-MM-dd}";

        var get = await manager.GetAsync($"/api/reports/daily?date={tomorrow}");
        var close = await manager.PostAsync($"/api/reports/daily/{tomorrow}/close", null);

        foreach (var response in new[] { get, close })
        {
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(ErrorCodes.ValidationFailed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
        }
    }

    // ---- GET /api/reports/cancellations ----

    [Fact(DisplayName = "H15 · İptal raporu: giriş yoksa 401")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task Cancellations_WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/api/reports/cancellations?date=2020-03-10");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H15 · İptal raporu: kasiyer 403 alır")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task Cancellations_AsCashier_Returns403()
    {
        var cashier = await StaffAsync(StaffRole.Cashier);

        var response = await cashier.GetAsync("/api/reports/cancellations?date=2020-03-10");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact(DisplayName = "H15 · İptal raporu: geçersiz tarih 400 VALIDATION_FAILED")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task Cancellations_InvalidDate_Returns400()
    {
        var manager = await StaffAsync(StaffRole.Manager);

        var response = await manager.GetAsync("/api/reports/cancellations?date=abc");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H16 · İptal raporu: ileri tarih 400 VALIDATION_FAILED")]
    [Trait("Hikaye", "H16"), Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task Cancellations_FutureDate_Returns400()
    {
        var manager = await StaffAsync(StaffRole.Manager);

        var response = await manager.GetAsync($"/api/reports/cancellations?date={Today().AddDays(1):yyyy-MM-dd}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H15 · İptal edilen sipariş yoksa iptal raporu boş listeler döner")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B4-M45"), Trait("Tur", "Entegrasyon")]
    public async Task Cancellations_EmptyDay_ReturnsEmptyLists()
    {
        var manager = await StaffAsync(StaffRole.Manager);

        var report = await GetJsonOkAsync(manager, "/api/reports/cancellations?date=2020-03-10");

        Assert.Equal(0, report.GetProperty("orders").GetArrayLength());
        Assert.Equal(0, report.GetProperty("payments").GetArrayLength());
    }

    [Fact(DisplayName = "H15 · İptal edilen onaylı sipariş iptal raporunda görünür")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B4-M45"), Trait("Tur", "Entegrasyon")]
    public async Task Cancellations_ListsCancelledOrder()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        var (orderId, _) = await SubmitAndApproveAsync(manager);
        var cancel = await manager.PostAsJsonAsync($"/api/orders/{orderId}/cancel", new { reason = "Müşteri vazgeçti." });
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        // Ne zaman
        var report = await GetJsonOkAsync(manager, $"/api/reports/cancellations?date={Today():yyyy-MM-dd}");

        // O zaman
        var ids = report.GetProperty("orders").EnumerateArray().Select(o => o.GetProperty("orderId").GetInt32());
        Assert.Contains(orderId, ids);
    }

    private static string[] Names(JsonElement element) =>
        element.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray();

    private static string[] Sorted(params string[] names) => names.Order(StringComparer.Ordinal).ToArray();

    [Fact(DisplayName = "H16 · İptal raporu: bütün alanlar sözleşmedeki adlarla gelir")]
    [Trait("Hikaye", "H16"), Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task Cancellations_ReturnsContractShape()
    {
        // Verilen: biri iptal edilen sipariş, biri iptal edilen ödeme
        var manager = await StaffAsync(StaffRole.Manager);
        var (orderId, _) = await SubmitAndApproveAsync(manager);
        var cancelOrder = await manager.PostAsJsonAsync($"/api/orders/{orderId}/cancel", new { reason = "Müşteri vazgeçti." });
        Assert.Equal(HttpStatusCode.OK, cancelOrder.StatusCode);
        var (_, billId) = await SubmitAndApproveAsync(manager);
        await PayAsync(manager, billId, "Cash", 10.00m);
        var paymentId = await LastPaymentIdAsync(billId);
        var cancelPayment = await manager.PostAsJsonAsync($"/api/payments/{paymentId}/cancel", new { reason = "Yanlışlıkla girildi." });
        Assert.Equal(HttpStatusCode.OK, cancelPayment.StatusCode);

        // Ne zaman
        var report = await GetJsonOkAsync(manager, $"/api/reports/cancellations?date={Today():yyyy-MM-dd}");

        // O zaman
        Assert.Equal(Sorted("date", "businessDay", "orders", "payments", "totals"), Names(report));
        Assert.Equal(
            Sorted("orderCount", "orderAmount", "paymentCount", "paymentAmount", "correctionCount", "correctionAmount"),
            Names(report.GetProperty("totals")));

        var order = report.GetProperty("orders").EnumerateArray().Single(o => o.GetProperty("orderId").GetInt32() == orderId);
        Assert.Equal(
            Sorted("orderId", "billId", "tableNo", "amount", "createdAt", "cancelledAt", "cancelledBy", "reason", "items"),
            Names(order));
        Assert.Equal(Sorted("id", "fullName"), Names(order.GetProperty("cancelledBy")));
        Assert.Equal(215.00m, order.GetProperty("amount").GetDecimal());
        Assert.Equal("Müşteri vazgeçti.", order.GetProperty("reason").GetString());
        var items = order.GetProperty("items").EnumerateArray().ToList();
        Assert.All(items, i => Assert.Equal(Sorted("name", "quantity", "unitPrice"), Names(i)));
        Assert.Equal(215.00m, items.Sum(i => i.GetProperty("quantity").GetInt32() * i.GetProperty("unitPrice").GetDecimal()));

        var payment = report.GetProperty("payments").EnumerateArray().Single(p => p.GetProperty("paymentId").GetInt32() == paymentId);
        Assert.Equal(
            Sorted("paymentId", "billId", "tableNo", "method", "amount", "recordedAt", "recordedBy", "cancelledAt",
                "cancelledBy", "cancelApprovedBy", "cancelReason", "correctedByPaymentIds"),
            Names(payment));
        foreach (var name in new[] { "recordedBy", "cancelledBy", "cancelApprovedBy" })
            Assert.Equal(Sorted("id", "fullName"), Names(payment.GetProperty(name)));
        Assert.Equal(0, payment.GetProperty("correctedByPaymentIds").GetArrayLength());
    }

    [Fact(DisplayName = "H16 · İptal raporu: düz iptal ve düzeltme toplamlara ayrı girer")]
    [Trait("Hikaye", "H16"), Trait("Kural", "B4-M37"), Trait("Tur", "Entegrasyon")]
    public async Task Cancellations_TotalsSeparateCorrections()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        var url = $"/api/reports/cancellations?date={Today():yyyy-MM-dd}";
        var before = (await GetJsonOkAsync(manager, url)).GetProperty("totals");
        var (_, billId) = await SubmitAndApproveAsync(manager);
        await PayAsync(manager, billId, "Cash", 10.00m);
        var cancelledId = await LastPaymentIdAsync(billId);
        await PayAsync(manager, billId, "Cash", 100.00m);
        var correctedId = await LastPaymentIdAsync(billId);

        // Ne zaman: biri düz iptal edilir, diğeri karta düzeltilir
        var cancel = await manager.PostAsJsonAsync($"/api/payments/{cancelledId}/cancel", new { reason = "Yanlışlıkla girildi." });
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/payments/{correctedId}/correct")
        {
            Content = JsonContent.Create(new { reason = "Kartla ödendi.", payments = new[] { new { method = "Card", amount = 100.00m } } }),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        Assert.Equal(HttpStatusCode.OK, (await manager.SendAsync(request)).StatusCode);
        var newId = await LastPaymentIdAsync(billId);
        var report = await GetJsonOkAsync(manager, url);

        // O zaman
        var after = report.GetProperty("totals");
        decimal Diff(string name) => after.GetProperty(name).GetDecimal() - before.GetProperty(name).GetDecimal();
        Assert.Equal(1m, Diff("paymentCount"));
        Assert.Equal(10.00m, Diff("paymentAmount"));
        Assert.Equal(1m, Diff("correctionCount"));
        Assert.Equal(100.00m, Diff("correctionAmount"));
        var corrected = report.GetProperty("payments").EnumerateArray().Single(p => p.GetProperty("paymentId").GetInt32() == correctedId);
        Assert.Equal([newId], corrected.GetProperty("correctedByPaymentIds").EnumerateArray().Select(i => i.GetInt32()));
    }

    private async Task<int> LastPaymentIdAsync(int billId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Payments.Where(p => p.BillId == billId).MaxAsync(p => p.Id);
    }

    // ---- POST /api/reports/daily/{date}/close ----

    [Fact(DisplayName = "H15 · Günü kapatma: giriş yoksa 401")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task Close_WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().PostAsync("/api/reports/daily/2020-04-01/close", null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "H15 · Günü kapatma: kasiyer 403 alır")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task Close_AsCashier_Returns403()
    {
        var cashier = await StaffAsync(StaffRole.Cashier);

        var response = await cashier.PostAsync("/api/reports/daily/2020-04-01/close", null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact(DisplayName = "H15 · Günü kapatma: geçersiz tarih 400 VALIDATION_FAILED")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B5-4"), Trait("Tur", "Entegrasyon")]
    public async Task Close_InvalidDate_Returns400()
    {
        var manager = await StaffAsync(StaffRole.Manager);

        var response = await manager.PostAsync("/api/reports/daily/abc/close", null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H15 · Günü kapatınca 201 döner, DailyReport kaydedilir ve GET aynı raporu verir")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B4-M46"), Trait("Tur", "Entegrasyon")]
    public async Task Close_Returns201_AndStoresReport()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var response = await manager.PostAsync("/api/reports/daily/2020-04-02/close", null);

        // O zaman
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadJsonAsync(response);
        Assert.Equal("2020-04-02", created.GetProperty("date").GetString());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.Set<DailyReport>().AsNoTracking().SingleAsync(r => r.BusinessDate == new DateOnly(2020, 4, 2));
        Assert.Equal(created.GetProperty("grandTotal").GetDecimal(), saved.Payload.RootElement.GetProperty("grandTotal").GetDecimal());

        var get = await GetJsonOkAsync(manager, "/api/reports/daily?date=2020-04-02");
        Assert.Equal(created.GetProperty("grandTotal").GetDecimal(), get.GetProperty("grandTotal").GetDecimal());
    }

    [Fact(DisplayName = "H15 · Aynı günü ikinci kez kapatmak 409 DAY_ALREADY_CLOSED döner; kayıt değişmez")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B4-M46"), Trait("Tur", "Entegrasyon")]
    public async Task Close_Twice_Returns409()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        Assert.Equal(HttpStatusCode.Created, (await manager.PostAsync("/api/reports/daily/2020-04-03/close", null)).StatusCode);

        // Ne zaman
        var second = await manager.PostAsync("/api/reports/daily/2020-04-03/close", null);

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(ErrorCodes.DayAlreadyClosed, (await ReadJsonAsync(second)).GetProperty("code").GetString());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.Set<DailyReport>().CountAsync(r => r.BusinessDate == new DateOnly(2020, 4, 3)));
    }
}
