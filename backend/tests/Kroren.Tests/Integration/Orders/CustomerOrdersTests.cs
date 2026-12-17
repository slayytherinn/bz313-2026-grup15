using System.Net;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Orders;

/// <summary>GET /api/public/orders: müşterinin kendi masasındaki siparişler (H13; CONTRACT Bölüm 5.1).</summary>
public class CustomerOrdersTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static async Task<List<JsonElement>> ListAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/public/orders");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await ReadJsonAsync(response)).EnumerateArray().ToList();
    }

    private async Task<int> SubmitAndGetIdAsync(HttpClient client, OrderTestTable table)
    {
        var response = await SubmitAsync(client, SampleOrder(table));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadJsonAsync(response)).GetProperty("id").GetInt32();
    }

    [Fact(DisplayName = "H13 AC1 · Müşteri masasındaki siparişleri eskiden yeniye ve durumlarıyla görür")]
    [Trait("Hikaye", "H13"), Trait("AC", "AC1"), Trait("Tur", "Entegrasyon")]
    public async Task ListsOwnOrders_OldestFirst()
    {
        // Verilen: masadan iki sipariş gönderildi
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);
        var first = await SubmitAndGetIdAsync(client, table);
        var second = await SubmitAndGetIdAsync(client, table);

        // Ne zaman
        var orders = await ListAsync(client);

        // O zaman
        Assert.Equal([first, second], orders.Select(o => o.GetProperty("id").GetInt32()));
        Assert.All(orders, o => Assert.Equal("PendingApproval", o.GetProperty("status").GetString()));
        Assert.All(orders, o => Assert.Equal(table.TableNo, o.GetProperty("tableNo").GetInt32()));
    }

    [Fact(DisplayName = "H13 AC2 · Reddedilen sipariş listede nedeniyle görünür")]
    [Trait("Hikaye", "H13"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task RejectedOrder_IsListedWithReason()
    {
        // Verilen: iki sipariş var, ilki reddedildi (adisyon ikinci sipariş yüzünden açık kalır)
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);
        var first = await SubmitAndGetIdAsync(client, table);
        await SubmitAndGetIdAsync(client, table);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var staff = new Staff { Username = $"kasa.{Guid.NewGuid():N}"[..20], FullName = "Ayşe Kaya", Role = StaffRole.Cashier, PasswordHash = "test-ozet" };
            db.Staff.Add(staff);
            await db.SaveChangesAsync();
            await db.Orders.Where(o => o.Id == first).ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Rejected)
                .SetProperty(o => o.RejectReason, "Ürün kalmadı.")
                .SetProperty(o => o.DecidedAt, DateTimeOffset.UtcNow)
                .SetProperty(o => o.DecidedByStaffId, staff.Id));
        }

        // Ne zaman
        var orders = await ListAsync(client);

        // O zaman
        var rejected = orders.Single(o => o.GetProperty("id").GetInt32() == first);
        Assert.Equal("Rejected", rejected.GetProperty("status").GetString());
        Assert.Equal("Ürün kalmadı.", rejected.GetProperty("rejectReason").GetString());
    }

    [Fact(DisplayName = "H13 · Masada açık adisyon yoksa liste boştur")]
    [Trait("Hikaye", "H13"), Trait("Tur", "Entegrasyon")]
    public async Task NoOpenBill_ReturnsEmptyList()
    {
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);

        Assert.Empty(await ListAsync(client));
    }

    [Fact(DisplayName = "H13 · Kapanmış adisyonun siparişleri listede görünmez")]
    [Trait("Hikaye", "H13"), Trait("Tur", "Entegrasyon")]
    public async Task ClosedBill_IsNotListed()
    {
        // Verilen: sipariş gönderildi, sonra adisyon kapandı
        var table = await ArrangeAsync(factory);
        var client = Client(factory, table.Token);
        await SubmitAndGetIdAsync(client, table);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Bills.Where(b => b.TableId == table.TableId).ExecuteUpdateAsync(s => s
                .SetProperty(b => b.Status, BillStatus.Closed)
                .SetProperty(b => b.ClosedAt, DateTimeOffset.UtcNow));
        }

        // Ne zaman / O zaman
        Assert.Empty(await ListAsync(client));
    }

    [Fact(DisplayName = "H13 · Başka masanın siparişleri görünmez")]
    [Trait("Hikaye", "H13"), Trait("Tur", "Entegrasyon")]
    public async Task OtherTablesOrders_AreNotListed()
    {
        // Verilen: başka bir masadan sipariş gönderildi
        var other = await ArrangeAsync(factory);
        await SubmitAndGetIdAsync(Client(factory, other.Token), other);
        var table = await ArrangeAsync(factory);

        // Ne zaman / O zaman
        Assert.Empty(await ListAsync(Client(factory, table.Token)));
    }

    [Fact(DisplayName = "H13 · Oturum token'ı olmadan liste alınamaz (401)")]
    [Trait("Hikaye", "H13"), Trait("Tur", "Entegrasyon")]
    public async Task WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/api/public/orders");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "B4-M19 · İptal edilmiş oturumla liste alınamaz (401)")]
    [Trait("Kural", "B4-M19"), Trait("Tur", "Entegrasyon")]
    public async Task RevokedSession_Returns401()
    {
        var table = await ArrangeAsync(factory, revokedSession: true);

        var response = await Client(factory, table.Token).GetAsync("/api/public/orders");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
