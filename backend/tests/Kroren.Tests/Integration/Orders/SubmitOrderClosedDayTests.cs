using System.Net;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Orders;

/// <summary>
/// Kapatılmış iş gününde sipariş (CONTRACT Bölüm 4, madde 45).
/// Günün kapatılması bütün veritabanını etkilediği için bu test kendi veritabanını kullanır.
/// </summary>
public class SubmitOrderClosedDayTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    [Fact(DisplayName = "B4-M45 · Kapatılmış iş gününde sipariş gönderilemez (409 BUSINESS_DAY_CLOSED)")]
    [Trait("Kural", "B4-M45"), Trait("Tur", "Entegrasyon")]
    public async Task ClosedBusinessDay_Returns409()
    {
        // Verilen: bugünün iş günü yönetici tarafından kapatılmış
        var table = await ArrangeAsync(factory);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var manager = new Staff { Username = "yonetici-gun", FullName = "Deneme Yönetici", Role = StaffRole.Manager, PasswordHash = "test-ozet" };
            db.DailyReports.Add(new DailyReport
            {
                BusinessDate = BusinessDay.Of(DateTimeOffset.UtcNow),
                ClosedAt = DateTimeOffset.UtcNow,
                ClosedBy = manager,
                Payload = JsonDocument.Parse("{}"),
            });
            await db.SaveChangesAsync();
        }
        var client = Client(factory, table.Token);

        // Ne zaman
        var response = await SubmitAsync(client, SampleOrder(table));

        // O zaman
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ErrorCodes.BusinessDayClosed, (await ReadJsonAsync(response)).GetProperty("code").GetString());
    }
}
