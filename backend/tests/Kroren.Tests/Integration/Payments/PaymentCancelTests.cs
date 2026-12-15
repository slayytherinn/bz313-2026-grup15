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

/// <summary>POST /api/payments/{id}/cancel (CONTRACT Bölüm 4, madde 36, 38, 39; Bölüm 5.3).</summary>
public class PaymentCancelTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _lastTableNo = 1000;
    private static int _lastPin = 1000;

    private static LocalizedText Tr(string text) => new() { Tr = text };

    /// <summary>Masa 7 örneği: 2 Mercimek (90) + 1 Ayran (35) = 215 TL; verilen ödemeler; ödeme toplamı 215 ise adisyon kapalı.</summary>
    private sealed record Arranged(int BillId, int TableId, IReadOnlyList<int> PaymentIds);

    private async Task<Arranged> ArrangeAsync(decimal[] payments, TimeSpan? recordedAgo = null, bool tableInactive = false)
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
        order.Items.Add(new OrderItem { Bill = bill, Product = soup, ProductNameTr = "Mercimek Çorbası", UnitPrice = 90.00m, Quantity = 2 });
        order.Items.Add(new OrderItem { Bill = bill, Product = ayran, ProductNameTr = "Ayran", UnitPrice = 35.00m, Quantity = 1 });
        db.Orders.Add(order);

        var added = payments.Select(amount => new Payment
        {
            Bill = bill, Method = PaymentMethod.Cash, Amount = amount, RecordedAt = recordedAt, RecordedBy = cashier,
            IdempotencyKey = Guid.NewGuid().ToString(),
        }).ToList();
        db.Payments.AddRange(added);

        if (payments.Sum() == 215.00m)
        {
            bill.Status = BillStatus.Closed;
            bill.ClosedAt = recordedAt;
        }
        await db.SaveChangesAsync();

        if (tableInactive)
        {
            table.IsActive = false;
            await db.SaveChangesAsync();
        }
        return new Arranged(bill.Id, table.Id, added.Select(p => p.Id).ToList());
    }

    /// <summary>Personel ve token'ı. Yönetici için her testte farklı bir onay PIN'i belirlenir.</summary>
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

    private static Task<HttpResponseMessage> CancelAsync(HttpClient client, int paymentId, string reason, string? pin) =>
        client.PostAsJsonAsync($"/api/payments/{paymentId}/cancel", new { reason, approvalPin = pin });

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await ReadJsonAsync(response)).GetProperty("code").GetString();

    [Fact(DisplayName = "B4-M36 · Kasiyer yönetici PIN'iyle 100 TL'lik ödemeyi iptal eder: ödeme silinmez, kalan 215 TL olur, kayıt oluşur")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task CashierWithPin_CancelsPayment()
    {
        // Verilen: 215 TL'lik adisyonda 100 TL nakit ödeme
        var a = await ArrangeAsync([100.00m]);
        var (cashier, cashierStaff, _) = await StaffAsync(StaffRole.Cashier);
        var (_, manager, pin) = await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var response = await CancelAsync(cashier, a.PaymentIds[0], "Yanlış masaya girildi.", pin);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadJsonAsync(response);
        var payment = body.GetProperty("payment");
        Assert.NotEqual(JsonValueKind.Null, payment.GetProperty("cancelledAt").ValueKind);
        Assert.Equal(cashierStaff.Id, payment.GetProperty("cancelledBy").GetProperty("id").GetInt32());
        Assert.Equal(manager.Id, payment.GetProperty("cancelApprovedBy").GetProperty("id").GetInt32());
        Assert.Equal("Yanlış masaya girildi.", payment.GetProperty("cancelReason").GetString());
        Assert.Equal(215.00m, body.GetProperty("bill").GetProperty("remaining").GetDecimal());

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.True(await db.Payments.AnyAsync(p => p.Id == a.PaymentIds[0]));
        var log = await db.AuditLogs.SingleAsync(l => l.EntityId == a.PaymentIds[0] && l.Action == AuditAction.PaymentCancelled);
        Assert.Equal("Yanlış masaya girildi.", log.Note);
    }

    [Fact(DisplayName = "B4-M38 · Yönetici ödemeyi PIN girmeden iptal eder; onaylayan kendisidir")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M38"), Trait("Tur", "Entegrasyon")]
    public async Task ManagerWithoutPin_CancelsPayment()
    {
        var a = await ArrangeAsync([100.00m]);
        var (client, manager, _) = await StaffAsync(StaffRole.Manager);

        var response = await CancelAsync(client, a.PaymentIds[0], "Yanlış masaya girildi.", pin: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var payment = (await ReadJsonAsync(response)).GetProperty("payment");
        Assert.Equal(manager.Id, payment.GetProperty("cancelledBy").GetProperty("id").GetInt32());
        Assert.Equal(manager.Id, payment.GetProperty("cancelApprovedBy").GetProperty("id").GetInt32());
    }

    [Fact(DisplayName = "B4-M39 · Kapalı adisyonun ödemesi iptal edilince adisyon yeniden açılır")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M39"), Trait("Tur", "Entegrasyon")]
    public async Task CancelOnClosedBill_ReopensBill()
    {
        // Verilen: 115 + 100 TL ödendi, adisyon kapandı
        var a = await ArrangeAsync([115.00m, 100.00m]);
        var (client, _, _) = await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var response = await CancelAsync(client, a.PaymentIds[1], "Yanlış masaya girildi.", pin: null);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var bill = (await ReadJsonAsync(response)).GetProperty("bill");
        Assert.Equal("Open", bill.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, bill.GetProperty("closedAt").ValueKind);
        Assert.Equal(100.00m, bill.GetProperty("remaining").GetDecimal());
    }

    [Fact(DisplayName = "B4-M39 · Masada başka açık adisyon varsa kapalı adisyonun ödemesi iptal edilmez (409 TABLE_HAS_OPEN_BILL)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M39"), Trait("Tur", "Entegrasyon")]
    public async Task CancelOnClosedBill_WithOtherOpenBill_Returns409()
    {
        // Verilen: adisyon kapandı, masada yeni bir adisyon açıldı
        var a = await ArrangeAsync([215.00m]);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Bills.Add(new Bill { TableId = a.TableId, OpenedAt = DateTimeOffset.UtcNow });
            await db.SaveChangesAsync();
        }
        var (client, _, _) = await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var response = await CancelAsync(client, a.PaymentIds[0], "Yanlış masaya girildi.", pin: null);

        // O zaman: hiçbir şey değişmez
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.TableHasOpenBill, await CodeAsync(response));
        using var check = factory.Services.CreateScope();
        var checkDb = check.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Null((await checkDb.Payments.SingleAsync(p => p.Id == a.PaymentIds[0])).CancelledAt);
        Assert.Equal(BillStatus.Closed, (await checkDb.Bills.SingleAsync(b => b.Id == a.BillId)).Status);
    }

    [Fact(DisplayName = "B4-M39 · Masa pasifse kapalı adisyonun ödemesi iptal edilmez (409 TABLE_INACTIVE)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M39"), Trait("Tur", "Entegrasyon")]
    public async Task CancelOnClosedBill_TableInactive_Returns409()
    {
        var a = await ArrangeAsync([215.00m], tableInactive: true);
        var (client, _, _) = await StaffAsync(StaffRole.Manager);

        var response = await CancelAsync(client, a.PaymentIds[0], "Yanlış masaya girildi.", pin: null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.TableInactive, await CodeAsync(response));
    }

    [Fact(DisplayName = "B4-M36 · Aynı ödeme iki kez iptal edilemez (409 PAYMENT_ALREADY_CANCELLED)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task CancelTwice_Returns409()
    {
        var a = await ArrangeAsync([100.00m]);
        var (client, _, _) = await StaffAsync(StaffRole.Manager);
        await CancelAsync(client, a.PaymentIds[0], "Yanlış masaya girildi.", pin: null);

        var response = await CancelAsync(client, a.PaymentIds[0], "Yanlış masaya girildi.", pin: null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.PaymentAlreadyCancelled, await CodeAsync(response));
    }

    [Fact(DisplayName = "B4-M36 · Aynı ödemeye aynı anda iki iptal gelirse biri kabul edilir, diğeri 409 alır; tek kayıt oluşur")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task ConcurrentCancels_OnlyOneSucceeds()
    {
        // Verilen
        var a = await ArrangeAsync([100.00m]);
        var (first, _, _) = await StaffAsync(StaffRole.Manager);
        var (second, _, _) = await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var responses = await Task.WhenAll(
            CancelAsync(first, a.PaymentIds[0], "Yanlış masaya girildi.", pin: null),
            CancelAsync(second, a.PaymentIds[0], "Yanlış masaya girildi.", pin: null));

        // O zaman
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Conflict);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(1, await db.AuditLogs.CountAsync(l => l.EntityId == a.PaymentIds[0] && l.Action == AuditAction.PaymentCancelled));
    }

    [Fact(DisplayName = "B4-M36 · Önceki iş gününde kaydedilmiş ödeme iptal edilemez (409 PAYMENT_OUTSIDE_BUSINESS_DAY)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task CancelFromPreviousBusinessDay_Returns409()
    {
        // Verilen: ödeme iki gün önce kaydedildi
        var a = await ArrangeAsync([100.00m], recordedAgo: TimeSpan.FromDays(2));
        var (client, _, _) = await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var response = await CancelAsync(client, a.PaymentIds[0], "Yanlış masaya girildi.", pin: null);

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.PaymentOutsideBusinessDay, await CodeAsync(response));
    }

    [Theory(DisplayName = "B4-M38 · Kasiyer PIN'siz, hatalı biçimli ya da yanlış PIN'le iptal edemez (403 INVALID_APPROVAL_PIN)")]
    [InlineData(null)]
    [InlineData("12")]
    [InlineData("12a4")]
    [InlineData("0000")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M38"), Trait("Tur", "Entegrasyon")]
    public async Task CashierWithInvalidPin_Returns403(string? pin)
    {
        // Verilen
        var a = await ArrangeAsync([100.00m]);
        var (cashier, _, _) = await StaffAsync(StaffRole.Cashier);
        await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var response = await CancelAsync(cashier, a.PaymentIds[0], "Yanlış masaya girildi.", pin);

        // O zaman: ödeme değişmez
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ErrorCodes.InvalidApprovalPin, await CodeAsync(response));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Null((await db.Payments.SingleAsync(p => p.Id == a.PaymentIds[0])).CancelledAt);
    }

    [Fact(DisplayName = "H4 AC3 · Garson ödemeyi iptal edemez (403 FORBIDDEN_ROLE)")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC3"), Trait("Kural", "B4-M38"), Trait("Tur", "Entegrasyon")]
    public async Task CancelAsWaiter_Returns403()
    {
        var a = await ArrangeAsync([100.00m]);
        var (waiter, _, _) = await StaffAsync(StaffRole.Waiter);

        var response = await CancelAsync(waiter, a.PaymentIds[0], "Yanlış masaya girildi.", "1234");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(ErrorCodes.ForbiddenRole, await CodeAsync(response));
    }

    [Fact(DisplayName = "H4 AC3 · Oturum açmadan ödeme iptal edilemez (401)")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC3"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task CancelWithoutToken_Returns401()
    {
        var a = await ArrangeAsync([100.00m]);

        var response = await CancelAsync(factory.CreateClient(), a.PaymentIds[0], "Yanlış masaya girildi.", "1234");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "B4-M36 · Olmayan ödeme iptal edilemez (404 NOT_FOUND)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task CancelMissingPayment_Returns404()
    {
        var (client, _, _) = await StaffAsync(StaffRole.Manager);

        var response = await CancelAsync(client, 999_999, "Yanlış masaya girildi.", pin: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, await CodeAsync(response));
    }

    [Fact(DisplayName = "B1.3 · İptal nedeni 3 karakterden kısa olamaz (400 VALIDATION_FAILED)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task CancelWithShortReason_Returns400()
    {
        var a = await ArrangeAsync([100.00m]);
        var (client, _, _) = await StaffAsync(StaffRole.Manager);

        var response = await CancelAsync(client, a.PaymentIds[0], "ok", pin: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, await CodeAsync(response));
    }
}
