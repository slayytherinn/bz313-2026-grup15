using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Kroren.Tests.Integration.Data.OrderTestData;
using static Kroren.Tests.Integration.Data.PaymentTestData;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Ödeme (payments) ve ödenen ürünler (payment_items) tablolarının kısıtları (docs/CONTRACT.md Bölüm 3).
/// Testler aynı veritabanını paylaşır; her test kendi masasını (401–499), anahtarını ve personelini oluşturur.
/// </summary>
public class PaymentConstraintsTests(KrorenApiFactory factory) : DataTestBase(factory)
{
    // ---------- payments ----------

    [Fact(DisplayName = "B3-Payment · Bölüm 9 örneği: Masa 7'nin adisyonuna 100,00 TL nakit kaydedilir")]
    [Trait("Kural", "B3-Payment"), Trait("Tur", "Entegrasyon")]
    public async Task CashPayment_IsSaved()
    {
        // Verilen: Masa 7'nin açık adisyonu
        var db = NewDb();
        var payment = CashPayment(OpenBill(TestValues.Table(7)), Cashier("kasa407"), 100.00m, "odeme-407");

        // Ne zaman: kasiyer 100,00 TL nakit kaydedince
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        // O zaman: tutar kuruş kaybı olmadan okunur, iptal alanları boştur
        var saved = NewDb().Payments.Single(p => p.Id == payment.Id);
        Assert.Equal(100.00m, saved.Amount);
        Assert.Null(saved.CancelledAt);
    }

    [Fact(DisplayName = "B3-Payment · Sınır: 0,00 TL'lik ödeme yazılamaz")]
    [Trait("Kural", "B3-Payment"), Trait("Tur", "Entegrasyon")]
    public async Task ZeroAmount_IsRejected()
    {
        // Verilen ve Ne zaman: tutarı 0,00 TL olan ödeme kaydedilince
        var db = NewDb();
        db.Payments.Add(CashPayment(OpenBill(TestValues.Table(401)), Cashier("kasa401"), 0.00m, "odeme-401"));

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_payments_amount_positive");
    }

    [Fact(DisplayName = "B3-Payment · Sınır: 0,01 TL'lik ödeme yazılır")]
    [Trait("Kural", "B3-Payment"), Trait("Tur", "Entegrasyon")]
    public async Task MinimumAmount_IsAccepted()
    {
        // Verilen ve Ne zaman: tutarı 0,01 TL olan ödeme kaydedilince
        var db = NewDb();
        var payment = CashPayment(OpenBill(TestValues.Table(402)), Cashier("kasa402"), 0.01m, "odeme-402");
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        // O zaman
        Assert.Equal(0.01m, NewDb().Payments.Single(p => p.Id == payment.Id).Amount);
    }

    [Fact(DisplayName = "B3-Payment · Listede olmayan ödeme yöntemi yazılamaz")]
    [Trait("Kural", "B3-Payment"), Trait("Tur", "Entegrasyon")]
    public async Task UnknownMethod_IsRejected()
    {
        // Verilen: Masa 403'ün açık adisyonu ve kasiyer
        var db = NewDb();
        var payment = CashPayment(OpenBill(TestValues.Table(403)), Cashier("kasa403"), 50.00m, "odeme-403");
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        // Ne zaman ve O zaman: EF Core'u atlayıp 'Crypto' yöntemiyle yazılınca reddedilir
        await ConstraintAssert.SqlRejectedByAsync(db,
            $"INSERT INTO payments (bill_id, method, amount, recorded_at, recorded_by_staff_id) VALUES ({payment.BillId}, 'Crypto', 50.00, {At}, {payment.RecordedByStaffId})",
            "ck_payments_method");
    }

    [Fact(DisplayName = "B3-Payment · Aynı istek anahtarıyla ikinci ödeme yazılamaz")]
    [Trait("Kural", "B3-Payment"), Trait("Kural", "B4-M12"), Trait("Tur", "Entegrasyon")]
    public async Task SameIdempotencyKey_IsRejected()
    {
        // Verilen: "odeme-404" anahtarıyla kaydedilmiş ödeme
        var db = NewDb();
        var first = CashPayment(OpenBill(TestValues.Table(404)), Cashier("kasa404"), 100.00m, "odeme-404");
        db.Payments.Add(first);
        await db.SaveChangesAsync();

        // Ne zaman: aynı anahtarla ikinci ödeme kaydedilince
        var second = NewDb();
        second.Payments.Add(new() { BillId = first.BillId, Method = first.Method, Amount = 100.00m, RecordedAt = At, RecordedByStaffId = first.RecordedByStaffId, IdempotencyKey = "odeme-404" });

        // O zaman
        await ConstraintAssert.RejectedByAsync(second, "ux_payments_idempotency_key");
    }

    [Fact(DisplayName = "B3-Payment · İstek anahtarı boş iki ödeme birlikte yazılır (düzeltmedeki ikinci ödeme)")]
    [Trait("Kural", "B3-Payment"), Trait("Tur", "Entegrasyon")]
    public async Task TwoPaymentsWithoutKey_AreAccepted()
    {
        // Verilen ve Ne zaman: aynı adisyona anahtarsız iki ödeme kaydedilince
        var db = NewDb();
        var bill = OpenBill(TestValues.Table(405));
        var cashier = Cashier("kasa405");
        db.Payments.AddRange(CashPayment(bill, cashier, 60.00m, null), CashPayment(bill, cashier, 40.00m, null));
        await db.SaveChangesAsync();

        // O zaman: ikisi de yazılır
        Assert.Equal(2, NewDb().Payments.Count(p => p.BillId == bill.Id));
    }

    [Fact(DisplayName = "B3-Payment · Kasiyerin başlatıp yöneticinin onayladığı iptal dört alanla yazılır")]
    [Trait("Kural", "B3-Payment"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task CancelWithAllFields_IsAccepted()
    {
        // Verilen: kaydedilmiş ödeme
        var db = NewDb();
        var cashier = Cashier("kasa406");
        var payment = CashPayment(OpenBill(TestValues.Table(406)), cashier, 215.00m, "odeme-406");
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        // Ne zaman: dört iptal alanı birlikte yazılınca
        Cancel(payment, cashier, Manager("yonetici406"));
        await db.SaveChangesAsync();

        // O zaman: ödeme silinmez, iptal edilmiş olarak durur
        var saved = NewDb().Payments.Single(p => p.Id == payment.Id);
        Assert.NotNull(saved.CancelledAt);
        Assert.Equal(215.00m, saved.Amount);
    }

    [Fact(DisplayName = "B3-Payment · Yalnızca iptal zamanı yazılan ödeme kaydedilemez")]
    [Trait("Kural", "B3-Payment"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task CancelledAtOnly_IsRejected()
    {
        // Verilen ve Ne zaman: iptal eden, onaylayan ve neden boşken iptal zamanı yazılınca
        var db = NewDb();
        var payment = CashPayment(OpenBill(TestValues.Table(408)), Cashier("kasa408"), 100.00m, "odeme-408");
        payment.CancelledAt = At.AddMinutes(40);
        db.Payments.Add(payment);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_payments_cancel_fields");
    }

    [Fact(DisplayName = "B3-Payment · Nedeni boş iptal kaydedilemez")]
    [Trait("Kural", "B3-Payment"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task CancelWithoutReason_IsRejected()
    {
        // Verilen ve Ne zaman: diğer üç alan dolu, iptal nedeni boş
        var db = NewDb();
        var cashier = Cashier("kasa409");
        var payment = CashPayment(OpenBill(TestValues.Table(409)), cashier, 100.00m, "odeme-409");
        Cancel(payment, cashier, Manager("yonetici409"));
        payment.CancelReason = null;
        db.Payments.Add(payment);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_payments_cancel_fields");
    }

    [Fact(DisplayName = "B3-Payment · Onaylayan yöneticisi boş iptal kaydedilemez")]
    [Trait("Kural", "B3-Payment"), Trait("Kural", "B4-M36"), Trait("Tur", "Entegrasyon")]
    public async Task CancelWithoutApprover_IsRejected()
    {
        // Verilen ve Ne zaman: diğer üç alan dolu, onaylayan boş
        var db = NewDb();
        var cashier = Cashier("kasa410");
        var payment = CashPayment(OpenBill(TestValues.Table(410)), cashier, 100.00m, "odeme-410");
        Cancel(payment, cashier, Manager("yonetici410"));
        payment.CancelApprovedBy = null;
        db.Payments.Add(payment);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_payments_cancel_fields");
    }

    [Fact(DisplayName = "B3-Payment · Düzeltmeyle girilen ödeme eski ödemeyi gösterir")]
    [Trait("Kural", "B3-Payment"), Trait("Kural", "B4-M37"), Trait("Tur", "Entegrasyon")]
    public async Task CorrectionPointsToOldPayment_IsAccepted()
    {
        // Verilen: yanlışlıkla nakit girilmiş 215,00 TL
        var db = NewDb();
        var cashier = Cashier("kasa411");
        var bill = OpenBill(TestValues.Table(411));
        var old = CashPayment(bill, cashier, 215.00m, "odeme-411");
        db.Payments.Add(old);
        await db.SaveChangesAsync();

        // Ne zaman: eski ödeme iptal edilip aynı tutarda kart ödemesi düzeltme olarak girilince
        Cancel(old, cashier, Manager("yonetici411"));
        var corrected = CashPayment(bill, cashier, 215.00m, "odeme-411-duzeltme");
        corrected.Method = PaymentMethod.Card;
        corrected.CorrectedFrom = old;
        db.Payments.Add(corrected);
        await db.SaveChangesAsync();

        // O zaman
        Assert.Equal(old.Id, NewDb().Payments.Single(p => p.Id == corrected.Id).CorrectedFromPaymentId);
    }

    [Fact(DisplayName = "B3-Payment · Ödeme kendisini düzeltemez")]
    [Trait("Kural", "B3-Payment"), Trait("Kural", "B4-M37"), Trait("Tur", "Entegrasyon")]
    public async Task CorrectedFromSelf_IsRejected()
    {
        // Verilen: kaydedilmiş ödeme
        var db = NewDb();
        var payment = CashPayment(OpenBill(TestValues.Table(412)), Cashier("kasa412"), 100.00m, "odeme-412");
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        // Ne zaman: ödeme kendi kendisini gösterince
        payment.CorrectedFromPaymentId = payment.Id;

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_payments_corrected_from_not_self");
    }

    // ---------- payment_items ----------

    [Fact(DisplayName = "B3-PaymentItem · 2 Mercimek satırından 1'i 90,00 TL'lik ürün bazlı ödemeyle ödenir")]
    [Trait("Kural", "B3-PaymentItem"), Trait("Kural", "B4-M40"), Trait("Tur", "Entegrasyon")]
    public async Task ItemBasedPayment_IsSaved()
    {
        // Verilen: Masa 413'te onaylanmış 2 Mercimek
        var db = NewDb();
        var cashier = Cashier("kasa413");
        var item = Item(ApprovedOrder(OpenBill(TestValues.Table(413)), cashier, "siparis-413"), Mercimek(), quantity: 2);
        db.OrderItems.Add(item);
        await db.SaveChangesAsync();

        // Ne zaman: satırdan 1 adet 90,00 TL ile ödenince
        var payment = CashPayment(item.Bill, cashier, 90.00m, "odeme-413");
        payment.Items.Add(new() { OrderItem = item, Quantity = 1 });
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        // O zaman: ödemenin karşıladığı satır ve adet okunur
        var saved = NewDb().Payments.Include(p => p.Items).Single(p => p.Id == payment.Id);
        var paid = Assert.Single(saved.Items);
        Assert.Equal(item.Id, paid.OrderItemId);
        Assert.Equal(1, paid.Quantity);
    }

    [Fact(DisplayName = "B3-PaymentItem · Sınır: adedi 0 olan ödenen ürün yazılamaz")]
    [Trait("Kural", "B3-PaymentItem"), Trait("Tur", "Entegrasyon")]
    public async Task ZeroQuantity_IsRejected()
    {
        // Verilen ve Ne zaman: ödemeye adedi 0 olan satır eklenince
        var db = NewDb();
        var cashier = Cashier("kasa414");
        var item = Item(ApprovedOrder(OpenBill(TestValues.Table(414)), cashier, "siparis-414"), Mercimek(), quantity: 2);
        var payment = CashPayment(item.Bill, cashier, 90.00m, "odeme-414");
        payment.Items.Add(new() { OrderItem = item, Quantity = 0 });
        db.Payments.Add(payment);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_payment_items_quantity_positive");
    }

    [Fact(DisplayName = "B3-PaymentItem · Aynı satır bir ödemede iki kez yazılamaz")]
    [Trait("Kural", "B3-PaymentItem"), Trait("Tur", "Entegrasyon")]
    public async Task SameItemTwiceInPayment_IsRejected()
    {
        // Verilen: satırı 1 adet ödenmiş ödeme
        var db = NewDb();
        var cashier = Cashier("kasa415");
        var item = Item(ApprovedOrder(OpenBill(TestValues.Table(415)), cashier, "siparis-415"), Mercimek(), quantity: 2);
        var payment = CashPayment(item.Bill, cashier, 90.00m, "odeme-415");
        payment.Items.Add(new() { OrderItem = item, Quantity = 1 });
        db.Payments.Add(payment);
        await db.SaveChangesAsync();

        // Ne zaman: aynı ödemeye aynı satır ikinci kez eklenince
        var second = NewDb();
        second.PaymentItems.Add(new() { PaymentId = payment.Id, OrderItemId = item.Id, Quantity = 1 });

        // O zaman: birleşik birincil anahtar reddeder
        await ConstraintAssert.RejectedByAsync(second, "pk_payment_items");
    }
}
