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

namespace Kroren.Tests.Integration.Payments;

/// <summary>
/// Kapatılmış iş gününün ödemesi iptal edilemez ve düzeltilemez (madde 45). Günü kapatmak bu sınıfın veritabanındaki
/// bütün testleri etkilediği için ayrı sınıftadır.
/// </summary>
public class PaymentCancelClosedDayTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    /// <summary>Bugün 100 TL ödeme alındı, sonra yönetici günü kapattı. İkinci çağrıda aynı ödeme ve yönetici döner.</summary>
    private async Task<(int PaymentId, HttpClient Client)> ArrangeAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var manager = await db.Staff.FirstOrDefaultAsync(s => s.Username == "yonetici-gun-odeme");
        int paymentId;
        if (manager is null)
        {
            var now = DateTimeOffset.UtcNow;
            manager = new Staff { Username = "yonetici-gun-odeme", FullName = "Deneme Yönetici", Role = StaffRole.Manager, PasswordHash = "test-ozet" };
            var category = new Category { Name = new LocalizedText { Tr = "Test kategorisi" }, SortOrder = 1 };
            var soup = new Product { Category = category, Name = new LocalizedText { Tr = "Mercimek Çorbası" }, Price = 90.00m };
            var bill = new Bill { Table = new DiningTable { No = 1100, QrKey = Guid.NewGuid().ToString("N") }, OpenedAt = now };
            var order = new Order { Bill = bill, Status = OrderStatus.Approved, CreatedAt = now, DecidedAt = now, DecidedBy = manager, IdempotencyKey = Guid.NewGuid().ToString() };
            order.Items.Add(new OrderItem { Bill = bill, Product = soup, ProductNameTr = "Mercimek Çorbası", UnitPrice = 90.00m, Quantity = 2 });
            db.Orders.Add(order);
            var payment = new Payment { Bill = bill, Method = PaymentMethod.Cash, Amount = 100.00m, RecordedAt = now, RecordedBy = manager, IdempotencyKey = Guid.NewGuid().ToString() };
            db.Payments.Add(payment);
            db.DailyReports.Add(new DailyReport
            {
                BusinessDate = BusinessDay.Of(now),
                ClosedAt = now,
                ClosedBy = manager,
                Payload = JsonDocument.Parse("{}"),
            });
            await db.SaveChangesAsync();
            paymentId = payment.Id;
        }
        else
        {
            paymentId = await db.Payments.Where(p => p.RecordedByStaffId == manager.Id).Select(p => p.Id).FirstAsync();
        }

        var client = factory.CreateClient();
        var token = factory.Services.GetRequiredService<TokenService>().CreateStaffToken(manager.Id, manager.Username, StaffRole.Manager).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return (paymentId, client);
    }

    [Fact(DisplayName = "B4-M45 · Kapatılmış iş gününün ödemesi iptal edilemez (409 BUSINESS_DAY_CLOSED)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M45"), Trait("Tur", "Entegrasyon")]
    public async Task CancelOnClosedBusinessDay_Returns409()
    {
        // Verilen: bugün 100 TL ödeme alındı, sonra yönetici günü kapattı
        var (paymentId, client) = await ArrangeAsync();

        // Ne zaman
        var response = await client.PostAsJsonAsync($"/api/payments/{paymentId}/cancel", new { reason = "Yanlış masaya girildi." });

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(ErrorCodes.BusinessDayClosed, body.GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B4-M45 · Kapatılmış iş gününün ödemesi düzeltilemez (409 BUSINESS_DAY_CLOSED)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M45"), Trait("Tur", "Entegrasyon")]
    public async Task CorrectOnClosedBusinessDay_Returns409()
    {
        // Verilen: bugün 100 TL ödeme alındı, sonra yönetici günü kapattı
        var (paymentId, client) = await ArrangeAsync();

        // Ne zaman
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/payments/{paymentId}/correct")
        {
            Content = JsonContent.Create(new { reason = "Müşteri kartla ödedi.", payments = new[] { new { method = "Card", amount = 100.00m } } }),
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var response = await client.SendAsync(request);

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(ErrorCodes.BusinessDayClosed, body.GetProperty("code").GetString());
    }
}
