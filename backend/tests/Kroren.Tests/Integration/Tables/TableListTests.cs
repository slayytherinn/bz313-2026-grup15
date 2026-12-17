using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Tables;

/// <summary>GET /api/tables (CONTRACT Bölüm 5.3, 5.5; Masa 7 örneği: 215 TL, 100 TL ödendi, kalan 115 TL).</summary>
public class TableListTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static int _lastTableNo = 1500;

    private static LocalizedText Tr(string text) => new() { Tr = text };

    /// <summary>Masa; istenirse açık adisyon (2 Mercimek + 1 Ayran onaylı), ödeme, onay bekleyen sipariş ve garson çağrısı.</summary>
    private async Task<DiningTable> ArrangeAsync(
        bool openBill = false, decimal paid = 0m, bool pendingOrder = false, bool waiterCall = false, bool active = true)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;
        var table = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N"), IsActive = active };
        db.DiningTables.Add(table);

        if (openBill)
        {
            var category = new Category { Name = Tr("Test kategorisi"), SortOrder = 1 };
            var soup = new Product { Category = category, Name = Tr("Mercimek Çorbası"), Price = 90.00m };
            var ayran = new Product { Category = category, Name = Tr("Ayran"), Price = 35.00m };
            var cashier = new Staff { Username = $"kasa.{Guid.NewGuid():N}"[..20], FullName = "Ayşe Kaya", Role = StaffRole.Cashier, PasswordHash = "test-ozet" };
            var bill = new Bill { Table = table, OpenedAt = now };
            var order = new Order { Bill = bill, Status = OrderStatus.Approved, CreatedAt = now, DecidedAt = now, DecidedBy = cashier, IdempotencyKey = Guid.NewGuid().ToString() };
            order.Items.Add(new OrderItem { Bill = bill, Product = soup, ProductNameTr = "Mercimek Çorbası", UnitPrice = 90.00m, Quantity = 2 });
            order.Items.Add(new OrderItem { Bill = bill, Product = ayran, ProductNameTr = "Ayran", UnitPrice = 35.00m, Quantity = 1 });
            db.Orders.Add(order);
            if (paid > 0)
                db.Payments.Add(new Payment { Bill = bill, Method = PaymentMethod.Cash, Amount = paid, RecordedAt = now, RecordedBy = cashier, IdempotencyKey = Guid.NewGuid().ToString() });
            if (pendingOrder)
            {
                var pending = new Order { Bill = bill, CreatedAt = now, IdempotencyKey = Guid.NewGuid().ToString() };
                pending.Items.Add(new OrderItem { Bill = bill, Product = ayran, ProductNameTr = "Ayran", UnitPrice = 35.00m, Quantity = 1 });
                db.Orders.Add(pending);
            }
        }
        if (waiterCall)
            db.WaiterCalls.Add(new WaiterCall { Table = table, CreatedAt = now });

        await db.SaveChangesAsync();
        return table;
    }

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

    private static async Task<List<JsonElement>> ListAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/tables");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.EnumerateArray().ToList();
    }

    private static JsonElement Find(List<JsonElement> tables, int id) =>
        tables.Single(t => t.GetProperty("id").GetInt32() == id);

    [Fact(DisplayName = "H4 · Açık adisyonu olmayan masa Empty görünür")]
    [Trait("Hikaye", "H4"), Trait("Tur", "Entegrasyon")]
    public async Task TableWithoutBill_IsEmpty()
    {
        // Verilen
        var table = await ArrangeAsync();

        // Ne zaman
        var row = Find(await ListAsync(await StaffAsync(StaffRole.Cashier)), table.Id);

        // O zaman
        Assert.Equal(table.No, row.GetProperty("no").GetInt32());
        Assert.Equal("Empty", row.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, row.GetProperty("openBillId").ValueKind);
        Assert.Equal(0.00m, row.GetProperty("total").GetDecimal());
        Assert.Equal(0.00m, row.GetProperty("remaining").GetDecimal());
        Assert.False(row.GetProperty("hasOpenWaiterCall").GetBoolean());
    }

    [Fact(DisplayName = "H4 · Açık adisyonlu masa Occupied; toplam 215 TL, 100 TL ödenince kalan 115 TL")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M4"), Trait("Tur", "Entegrasyon")]
    public async Task TableWithBill_ShowsTotalAndRemaining()
    {
        var table = await ArrangeAsync(openBill: true, paid: 100.00m);

        var row = Find(await ListAsync(await StaffAsync(StaffRole.Cashier)), table.Id);

        Assert.Equal("Occupied", row.GetProperty("status").GetString());
        Assert.NotEqual(JsonValueKind.Null, row.GetProperty("openBillId").ValueKind);
        Assert.Equal(215.00m, row.GetProperty("total").GetDecimal());
        Assert.Equal(115.00m, row.GetProperty("remaining").GetDecimal());
    }

    [Fact(DisplayName = "H5 · Onay bekleyen siparişi olan masa HasPendingOrder; bekleyen sipariş toplama girmez")]
    [Trait("Hikaye", "H5"), Trait("Kural", "B4-M2"), Trait("Tur", "Entegrasyon")]
    public async Task PendingOrder_ShowsHasPendingOrder()
    {
        var table = await ArrangeAsync(openBill: true, pendingOrder: true);

        var row = Find(await ListAsync(await StaffAsync(StaffRole.Cashier)), table.Id);

        Assert.Equal("HasPendingOrder", row.GetProperty("status").GetString());
        Assert.Equal(215.00m, row.GetProperty("total").GetDecimal());
    }

    [Fact(DisplayName = "Garson çağrısı açık olan masada hasOpenWaiterCall = true")]
    [Trait("Kural", "B5.5"), Trait("Tur", "Entegrasyon")]
    public async Task OpenWaiterCall_IsShown()
    {
        var table = await ArrangeAsync(waiterCall: true);

        var row = Find(await ListAsync(await StaffAsync(StaffRole.Waiter)), table.Id);

        Assert.True(row.GetProperty("hasOpenWaiterCall").GetBoolean());
    }

    [Fact(DisplayName = "B4-M18 · Pasif masayı yalnızca yönetici görür")]
    [Trait("Kural", "B4-M18"), Trait("Tur", "Entegrasyon")]
    public async Task InactiveTable_OnlyManagerSees()
    {
        // Verilen
        var table = await ArrangeAsync(active: false);

        // Ne zaman
        var asManager = await ListAsync(await StaffAsync(StaffRole.Manager));
        var asCashier = await ListAsync(await StaffAsync(StaffRole.Cashier));

        // O zaman
        Assert.Contains(asManager, t => t.GetProperty("id").GetInt32() == table.Id);
        Assert.DoesNotContain(asCashier, t => t.GetProperty("id").GetInt32() == table.Id);
    }

    [Theory(DisplayName = "B5.5 · Masanın aktifliği isActive alanında gelir")]
    [InlineData(true)]
    [InlineData(false)]
    [Trait("Kural", "B5.5"), Trait("Tur", "Entegrasyon")]
    public async Task IsActive_IsReturned(bool active)
    {
        // Verilen
        var table = await ArrangeAsync(active: active);

        // Ne zaman
        var row = Find(await ListAsync(await StaffAsync(StaffRole.Manager)), table.Id);

        // O zaman
        Assert.Equal(active, row.GetProperty("isActive").GetBoolean());
    }

    [Fact(DisplayName = "Masalar masa numarasına göre sıralı gelir")]
    [Trait("Tur", "Entegrasyon")]
    public async Task Tables_AreOrderedByNo()
    {
        await ArrangeAsync();
        await ArrangeAsync();

        var numbers = (await ListAsync(await StaffAsync(StaffRole.Manager))).Select(t => t.GetProperty("no").GetInt32()).ToList();

        Assert.Equal(numbers.Order(), numbers);
    }

    [Fact(DisplayName = "Oturum açmadan masalar görülemez (401)")]
    [Trait("Tur", "Entegrasyon")]
    public async Task WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/api/tables");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "Müşteri (masa oturumu) masa listesini göremez (403 FORBIDDEN_ROLE)")]
    [Trait("Tur", "Entegrasyon")]
    public async Task TableSession_Returns403()
    {
        // Verilen: müşteri masa oturumu token'ı
        var table = await ArrangeAsync();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = new TableSession { Id = Guid.NewGuid(), TableId = table.Id, CreatedAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddHours(3) };
        db.TableSessions.Add(session);
        await db.SaveChangesAsync();
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            factory.Services.GetRequiredService<TokenService>().CreateTableSessionToken(session.Id, table.Id, table.No).Token);

        // Ne zaman
        var response = await client.GetAsync("/api/tables");

        // O zaman
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
