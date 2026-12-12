using Kroren.Api.Data;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using static Kroren.Tests.Integration.Data.OrderTestData;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Aynı anda gelen iki kaydın yalnızca birinin yazıldığını gösterir (veritabanı mimarisi belgesi Bölüm 5.2).
/// Hangisinin önce yazılacağı belli değildir; hangi sırayla gelirse gelsin sonuç tek kayıttır.
/// Reddedilen isteğin yakalanıp açık adisyonun yeniden okunması arka uç kodunun işidir.
/// Testler aynı veritabanını paylaşır; her test kendi masasını (301–399) oluşturur.
/// </summary>
public class OrderConcurrencyTests(KrorenApiFactory factory) : DataTestBase(factory)
{
    /// <summary>İki bağlamı aynı anda kaydeder; biri başarılı olmalı, öteki beklenen benzersiz kurala takılmalı.</summary>
    private static async Task OnlyOneSavedAsync(AppDbContext first, AppDbContext second, string constraintName)
    {
        var results = await Task.WhenAll(TrySaveAsync(first), TrySaveAsync(second));

        Assert.Single(results, error => error is null);
        var postgres = Assert.IsType<PostgresException>(Assert.Single(results, error => error is not null)!.InnerException);
        Assert.Equal(constraintName, postgres.ConstraintName);
    }

    private static async Task<DbUpdateException?> TrySaveAsync(AppDbContext db)
    {
        try
        {
            await db.SaveChangesAsync();
            return null;
        }
        catch (DbUpdateException error)
        {
            return error;
        }
    }

    [Fact(DisplayName = "B3-Bill · Masa 7'deki iki telefon aynı anda ilk siparişi gönderince yalnızca bir açık adisyon açılır")]
    [Trait("Kural", "B3-Bill"), Trait("Kural", "B4-M1"), Trait("Tur", "Entegrasyon")]
    public async Task TwoOpenBillsAtOnce_OnlyOneSaved()
    {
        // Verilen: açık adisyonu olmayan Masa 301
        var setup = NewDb();
        var table = TestValues.Table(301);
        setup.DiningTables.Add(table);
        await setup.SaveChangesAsync();

        // Ne zaman: iki ayrı bağlam aynı anda masaya açık adisyon yazınca
        var first = NewDb();
        var second = NewDb();
        first.Bills.Add(new() { TableId = table.Id, OpenedAt = At });
        second.Bills.Add(new() { TableId = table.Id, OpenedAt = At });

        // O zaman: biri yazılır, öteki kısmi benzersiz indekse takılır; masada tek açık adisyon var
        await OnlyOneSavedAsync(first, second, "ux_bills_table_open");
        Assert.Equal(1, NewDb().Bills.Count(b => b.TableId == table.Id && b.Status == BillStatus.Open));
    }

    [Fact(DisplayName = "B3-Order · Aynı istek anahtarıyla aynı anda gelen iki siparişten yalnızca biri yazılır")]
    [Trait("Kural", "B3-Order"), Trait("Kural", "B4-M12"), Trait("Tur", "Entegrasyon")]
    public async Task SameIdempotencyKeyAtOnce_OnlyOneSaved()
    {
        // Verilen: Masa 302'nin açık adisyonu
        var setup = NewDb();
        var bill = OpenBill(TestValues.Table(302));
        setup.Bills.Add(bill);
        await setup.SaveChangesAsync();

        // Ne zaman: aynı "siparis-302" anahtarlı iki sipariş iki bağlamdan aynı anda yazılınca
        var first = NewDb();
        var second = NewDb();
        first.Orders.Add(new() { BillId = bill.Id, CreatedAt = At, IdempotencyKey = "siparis-302" });
        second.Orders.Add(new() { BillId = bill.Id, CreatedAt = At, IdempotencyKey = "siparis-302" });

        // O zaman: biri yazılır, öteki benzersiz indekse takılır
        await OnlyOneSavedAsync(first, second, "ux_orders_idempotency_key");
        Assert.Equal(1, NewDb().Orders.Count(o => o.IdempotencyKey == "siparis-302"));
    }

    [Fact(DisplayName = "B3-Payment · Aynı istek anahtarıyla aynı anda gelen iki ödemeden yalnızca biri yazılır")]
    [Trait("Kural", "B3-Payment"), Trait("Kural", "B4-M12"), Trait("Tur", "Entegrasyon")]
    public async Task SamePaymentKeyAtOnce_OnlyOneSaved()
    {
        // Verilen: Masa 303'ün açık adisyonu ve kasiyer
        var setup = NewDb();
        var bill = OpenBill(TestValues.Table(303));
        var cashier = Cashier("kasa303");
        setup.AddRange(bill, cashier);
        await setup.SaveChangesAsync();

        // Ne zaman: aynı "odeme-303" anahtarlı iki 100,00 TL nakit ödeme iki bağlamdan aynı anda yazılınca
        var first = NewDb();
        var second = NewDb();
        first.Payments.Add(new() { BillId = bill.Id, Method = PaymentMethod.Cash, Amount = 100.00m, RecordedAt = At, RecordedByStaffId = cashier.Id, IdempotencyKey = "odeme-303" });
        second.Payments.Add(new() { BillId = bill.Id, Method = PaymentMethod.Cash, Amount = 100.00m, RecordedAt = At, RecordedByStaffId = cashier.Id, IdempotencyKey = "odeme-303" });

        // O zaman: biri yazılır, öteki benzersiz indekse takılır; para iki kez kaydedilmez
        await OnlyOneSavedAsync(first, second, "ux_payments_idempotency_key");
        Assert.Equal(1, NewDb().Payments.Count(p => p.IdempotencyKey == "odeme-303"));
    }
}
