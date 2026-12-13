using System.Text.Json;
using Kroren.Api.Data.Entities;
using Kroren.Api.Data.Seed;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Deneme verisindeki örnek senaryo (docs/CONTRACT.md Bölüm 9). Testler aynı veritabanını paylaşır: her test önce
/// deneme verisini ve senaryoyu sabit bir zamanla yükler; zaten yüklüyse yükleme bir şey yapmaz.
/// Beklenen değerler sözleşmeden elle yazılmıştır.
/// </summary>
public class DevelopmentSampleScenarioTests(KrorenApiFactory factory) : DataTestBase(factory)
{
    private static readonly DateTimeOffset LoadedAt = new(2026, 12, 5, 16, 43, 10, TimeSpan.Zero);

    private async Task SeedAsync()
    {
        await new DevelopmentSeeder(NewDb(), new PasswordHasher<Staff>()).SeedAsync();
        await new DevelopmentSampleScenario(NewDb(), new FixedTime(LoadedAt)).SeedAsync();
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Masa 7'de açık adisyon: toplam 215,00 TL, ödenen 100,00 TL, kalan 115,00 TL")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Scenario_Remaining115()
    {
        // Verilen: deneme verisi ve örnek senaryo yüklendi
        await SeedAsync();

        // Ne zaman: Masa 7'nin adisyonu sözleşme 4. bölümdeki kuralla hesaplanınca
        var db = NewDb();
        var bill = await db.Bills.SingleAsync(b => b.Table.No == 7);
        var total = await db.OrderItems
            .Where(i => i.BillId == bill.Id && !i.IsCancelled && i.Order.Status == OrderStatus.Approved)
            .SumAsync(i => i.UnitPrice * i.Quantity);
        var paid = await db.Payments
            .Where(p => p.BillId == bill.Id && p.CancelledAt == null)
            .SumAsync(p => p.Amount);

        // O zaman: adisyon açık; 215,00 − 100,00 = 115,00
        Assert.Equal(BillStatus.Open, bill.Status);
        Assert.Equal(215.00m, total);
        Assert.Equal(100.00m, paid);
        Assert.Equal(115.00m, total - paid);
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Sipariş kasa1 tarafından onaylanmış: 2 × Mercimek (Limonsuz) + 1 × Ayran, müşteri notuyla")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Scenario_ApprovedOrderMatchesContract()
    {
        // Verilen: deneme verisi ve örnek senaryo yüklendi
        await SeedAsync();

        // Ne zaman: sipariş satırları ve çıkarılan malzemeleriyle okununca
        var order = await NewDb().Orders
            .Include(o => o.DecidedBy)
            .Include(o => o.Items).ThenInclude(i => i.RemovedIngredients)
            .SingleAsync();

        // O zaman: onaylı, karar veren kasa1; satırlarda sipariş anındaki ad ve fiyat; Mercimek'te Limon çıkarılmış
        Assert.Equal(OrderStatus.Approved, order.Status);
        Assert.Equal("kasa1", order.DecidedBy!.Username);
        Assert.Equal("Çorbalar sıcak olsun.", order.CustomerNote);
        var soup = order.Items.Single(i => i.ProductId == 101);
        var ayran = order.Items.Single(i => i.ProductId == 201);
        Assert.Equal(("Mercimek Çorbası", 90.00m, 2), (soup.ProductNameTr, soup.UnitPrice, soup.Quantity));
        Assert.Equal(("Ayran", 35.00m, 1), (ayran.ProductNameTr, ayran.UnitPrice, ayran.Quantity));
        Assert.Equal([1], soup.RemovedIngredients.Select(r => r.IngredientId));
        Assert.Empty(ayran.RemovedIngredients);
        Assert.Equal(2, order.Items.Count);
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Ödeme kasa1 tarafından kaydedilmiş 100,00 TL nakit, iptal edilmemiş")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Scenario_CashPayment()
    {
        // Verilen: deneme verisi ve örnek senaryo yüklendi
        await SeedAsync();

        // Ne zaman: ödeme okununca
        var payment = await NewDb().Payments.Include(p => p.RecordedBy).SingleAsync();

        // O zaman: nakit, 100,00 TL, kasa1; iptal alanları boş
        Assert.Equal(PaymentMethod.Cash, payment.Method);
        Assert.Equal(100.00m, payment.Amount);
        Assert.Equal("kasa1", payment.RecordedBy.Username);
        Assert.Null(payment.CancelledAt);
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Fiş işi basılmış (Printed); fiş Bölüm 8'deki biçimde, Limonsuz ve notlu")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Scenario_PrintJobPrinted()
    {
        // Verilen: deneme verisi ve örnek senaryo yüklendi
        await SeedAsync();

        // Ne zaman: fiş işi okununca
        var db = NewDb();
        var job = await db.PrintJobs.SingleAsync();
        var orderId = await db.Orders.Select(o => o.Id).SingleAsync();

        // O zaman: yeni sipariş fişi basılmış (fiş programı açılışta yeniden basmaz); fişin içeriği siparişle aynı
        Assert.Equal((PrintJobType.New, PrintJobStatus.Printed, 1), (job.Type, job.Status, job.Attempts));
        Assert.Equal(orderId, job.OrderId);
        Assert.Equal(LoadedAt, job.PrintedAt);
        var payload = job.Payload.RootElement;
        Assert.Equal(job.Id, payload.GetProperty("id").GetInt32());
        Assert.Equal("New", payload.GetProperty("type").GetString());
        Assert.Equal(orderId, payload.GetProperty("orderId").GetInt32());
        Assert.Equal(7, payload.GetProperty("tableNo").GetInt32());
        Assert.Equal(JsonValueKind.Null, payload.GetProperty("previousTableNo").ValueKind);
        Assert.Equal("Çorbalar sıcak olsun.", payload.GetProperty("note").GetString());
        var lines = payload.GetProperty("lines").EnumerateArray().ToList();
        Assert.Equal(2, lines.Count);
        Assert.Equal("Mercimek Çorbası", lines[0].GetProperty("name").GetString());
        Assert.Equal(2, lines[0].GetProperty("quantity").GetInt32());
        Assert.Equal(["Limon"], lines[0].GetProperty("removedIngredients").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("Ayran", lines[1].GetProperty("name").GetString());
        Assert.Equal(1, lines[1].GetProperty("quantity").GetInt32());
        Assert.Empty(lines[1].GetProperty("removedIngredients").EnumerateArray());
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Onay ve ödeme için değişiklik kaydı kasa1 adına yazılmış")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Scenario_AuditLogs()
    {
        // Verilen: deneme verisi ve örnek senaryo yüklendi
        await SeedAsync();

        // Ne zaman: değişiklik kayıtları okununca
        var db = NewDb();
        var logs = await db.AuditLogs.Include(l => l.Staff).OrderBy(l => l.Id).ToListAsync();
        var orderId = await db.Orders.Select(o => o.Id).SingleAsync();
        var paymentId = await db.Payments.Select(p => p.Id).SingleAsync();

        // O zaman: iki kayıt; biri siparişin onayı, biri ödemenin kaydı
        Assert.Equal(
            [(AuditAction.OrderApproved, "Order", orderId), (AuditAction.PaymentRecorded, "Payment", paymentId)],
            logs.Select(l => (l.Action, l.EntityType, l.EntityId)));
        Assert.All(logs, l => Assert.Equal("kasa1", l.Staff.Username));
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Senaryodaki bütün kayıtların zamanı yükleme anı (aynı iş günü)")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Scenario_AllTimestampsAreLoadTime()
    {
        // Verilen: deneme verisi ve örnek senaryo sabit bir zamanda yüklendi
        await SeedAsync();

        // Ne zaman: kayıtların zamanları okununca
        var db = NewDb();
        var bill = await db.Bills.SingleAsync();
        var order = await db.Orders.SingleAsync();
        var payment = await db.Payments.SingleAsync();
        var job = await db.PrintJobs.SingleAsync();
        var logTimes = await db.AuditLogs.Select(l => l.At).ToListAsync();

        // O zaman: hepsi yükleme anı
        Assert.Equal(LoadedAt, bill.OpenedAt);
        Assert.Equal(LoadedAt, order.CreatedAt);
        Assert.Equal(LoadedAt, order.DecidedAt);
        Assert.Equal(LoadedAt, payment.RecordedAt);
        Assert.Equal(LoadedAt, job.CreatedAt);
        Assert.All(logTimes, at => Assert.Equal(LoadedAt, at));
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Senaryo ikinci kez yüklenmez; yeni masa, ürün ya da personel eklemez")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task SecondScenarioSeed_AddsNothing()
    {
        // Verilen: deneme verisi ve örnek senaryo yüklendi
        await SeedAsync();
        var before = await CountsAsync();

        // Ne zaman: senaryo yeniden yüklenmek istenince
        var seededAgain = await new DevelopmentSampleScenario(NewDb(), new FixedTime(LoadedAt)).SeedAsync();

        // O zaman: hiçbir satır eklenmez; masa, ürün ve personel sayıları deneme verisindeki gibi kalır
        Assert.False(seededAgain);
        Assert.Equal(before, await CountsAsync());
        Assert.Equal([1, 1, 2, 1, 2, 1, 10, 6, 4], before);
    }

    /// <summary>Adisyon, sipariş, satır, ödeme, değişiklik kaydı, fiş işi; masa, ürün, personel.</summary>
    private async Task<int[]> CountsAsync()
    {
        var db = NewDb();
        return
        [
            await db.Bills.CountAsync(), await db.Orders.CountAsync(), await db.OrderItems.CountAsync(),
            await db.Payments.CountAsync(), await db.AuditLogs.CountAsync(), await db.PrintJobs.CountAsync(),
            await db.DiningTables.CountAsync(), await db.Products.CountAsync(), await db.Staff.CountAsync(),
        ];
    }

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
