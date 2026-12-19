using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Reports;

/// <summary>Günü kapatınca yeni sipariş gönderilemez, ödeme iptal edilemez (BUSINESS_DAY_CLOSED). Bugünü kapattığı için ayrı veritabanında çalışır.</summary>
public class ReportsCloseDayTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _tableNo = 3000;

    [Fact(DisplayName = "H15 · Kapatılan günde yeni sipariş gönderilemez (BUSINESS_DAY_CLOSED)")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B4-M46"), Trait("Tur", "Entegrasyon")]
    public async Task AfterClose_SubmitOrder_IsRejected()
    {
        // Verilen: bugünün iş günü kapatılmış
        var t = await ArrangeAsync(factory);
        var manager = await ManagerAsync();
        await EnsureTodayClosedAsync(manager);

        // Ne zaman
        var submit = await SubmitAsync(Client(factory, t.Token), SampleOrder(t));

        // O zaman
        Assert.NotEqual(HttpStatusCode.Created, submit.StatusCode);
        Assert.Equal(ErrorCodes.BusinessDayClosed, (await ReadJsonAsync(submit)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "H15 · Kapatılan günün ödemesi iptal edilemez (409 BUSINESS_DAY_CLOSED)")]
    [Trait("Hikaye", "H15"), Trait("Kural", "B4-M46"), Trait("Tur", "Entegrasyon")]
    public async Task AfterClose_CancelPayment_IsRejected()
    {
        // Verilen: bugün ödeme alınmış ve gün kapatılmış
        var paymentId = await AddTodayPaymentAsync();
        var manager = await ManagerAsync();
        await EnsureTodayClosedAsync(manager);

        // Ne zaman
        var response = await manager.PostAsJsonAsync($"/api/payments/{paymentId}/cancel", new { reason = "Yanlış masaya girildi." });

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.BusinessDayClosed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }

    /// <summary>Testlerin sırası belli olmadığı için: gün zaten kapalıysa (409) da kabul edilir.</summary>
    private async Task EnsureTodayClosedAsync(HttpClient manager)
    {
        var today = BusinessDay.Of(factory.Services.GetRequiredService<TimeProvider>().GetUtcNow());
        var close = await manager.PostAsync($"/api/reports/daily/{today:yyyy-MM-dd}/close", null);
        Assert.True(close.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict);
    }

    private async Task<int> AddTodayPaymentAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var staff = new Staff { Username = $"kasa.{Guid.NewGuid():N}"[..24], FullName = "Deneme Kasiyer", Role = StaffRole.Cashier, PasswordHash = "test-ozet" };
        var bill = new Bill { Table = new DiningTable { No = Interlocked.Increment(ref _tableNo), QrKey = Guid.NewGuid().ToString("N") }, OpenedAt = now };
        var payment = new Payment { Bill = bill, Method = PaymentMethod.Cash, Amount = 100.00m, RecordedAt = now, RecordedBy = staff, IdempotencyKey = Guid.NewGuid().ToString() };
        db.Payments.Add(payment);
        await db.SaveChangesAsync();
        return payment.Id;
    }

    private async Task<HttpClient> ManagerAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff { Username = $"manager.{Guid.NewGuid():N}"[..24], FullName = "Deneme Manager", Role = StaffRole.Manager, PasswordHash = "test-ozet" };
        db.Staff.Add(staff);
        await db.SaveChangesAsync();

        var client = factory.CreateClient();
        var token = factory.Services.GetRequiredService<TokenService>().CreateStaffToken(staff.Id, staff.Username, StaffRole.Manager).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
