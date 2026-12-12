using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using static Kroren.Tests.Integration.Data.OrderTestData;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Adisyon (bills) ve sipariş (orders) tablolarının kısıtları (docs/CONTRACT.md Bölüm 3).
/// Testler aynı veritabanını paylaşır; her test kendi masasını (101–199), anahtarını ve personelini oluşturur.
/// </summary>
public class BillOrderConstraintsTests(KrorenApiFactory factory) : DataTestBase(factory)
{
    // ---------- bills ----------

    [Fact(DisplayName = "B3-Bill · Kapanış zamanı olmayan kapalı adisyon yazılamaz")]
    [Trait("Kural", "B3-Bill"), Trait("Tur", "Entegrasyon")]
    public async Task ClosedBillWithoutClosedAt_IsRejected()
    {
        // Verilen ve Ne zaman: durumu Closed ama kapanış zamanı boş adisyon kaydedilince
        var db = NewDb();
        var bill = OpenBill(TestValues.Table(101));
        bill.Status = BillStatus.Closed;
        db.Bills.Add(bill);

        // O zaman: eşleşme kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ck_bills_status_closed_at");
    }

    [Fact(DisplayName = "B3-Bill · Kapanış zamanı dolu açık adisyon yazılamaz")]
    [Trait("Kural", "B3-Bill"), Trait("Tur", "Entegrasyon")]
    public async Task OpenBillWithClosedAt_IsRejected()
    {
        // Verilen ve Ne zaman: açık adisyona kapanış zamanı yazılınca
        var db = NewDb();
        var bill = OpenBill(TestValues.Table(102));
        bill.ClosedAt = At.AddHours(1);
        db.Bills.Add(bill);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_bills_status_closed_at");
    }

    [Fact(DisplayName = "B3-Bill · Sözleşmede olmayan adisyon durumu yazılamaz")]
    [Trait("Kural", "B3-Bill"), Trait("Tur", "Entegrasyon")]
    public async Task UnknownBillStatus_IsRejected()
    {
        // Verilen ve Ne zaman: durumu Open ya da Closed olmayan adisyon kaydedilince
        var db = NewDb();
        var bill = OpenBill(TestValues.Table(103));
        bill.Status = (BillStatus)99;
        db.Bills.Add(bill);

        // O zaman: durum kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ck_bills_status");
    }

    [Fact(DisplayName = "B3-Bill · Masada ikinci açık adisyon yazılamaz")]
    [Trait("Kural", "B3-Bill"), Trait("Kural", "B4-M1"), Trait("Tur", "Entegrasyon")]
    public async Task SecondOpenBillOnTable_IsRejected()
    {
        // Verilen: Masa 104'te açık bir adisyon
        var table = TestValues.Table(104);
        var db = NewDb();
        db.Bills.Add(OpenBill(table));
        await db.SaveChangesAsync();

        // Ne zaman: aynı masaya ikinci açık adisyon kaydedilince
        db.Bills.Add(OpenBill(table));

        // O zaman: kısmi benzersiz indeks reddeder
        await ConstraintAssert.RejectedByAsync(db, "ux_bills_table_open");
    }

    [Fact(DisplayName = "B3-Bill · Kapanmış adisyonu olan masada yeni açık adisyon yazılır")]
    [Trait("Kural", "B3-Bill"), Trait("Tur", "Entegrasyon")]
    public async Task NewOpenBillAfterClosedBill_IsAccepted()
    {
        // Verilen: Masa 105'in kapanmış bir adisyonu
        var table = TestValues.Table(105);
        var db = NewDb();
        var closed = OpenBill(table);
        closed.Status = BillStatus.Closed;
        closed.ClosedAt = At.AddHours(1);
        db.Bills.Add(closed);
        await db.SaveChangesAsync();

        // Ne zaman: aynı masaya yeni açık adisyon kaydedilince
        db.Bills.Add(OpenBill(table));
        await db.SaveChangesAsync();

        // O zaman: masada biri kapalı, biri açık iki adisyon var
        Assert.Equal(2, NewDb().Bills.Count(b => b.TableId == table.Id));
    }

    // ---------- orders ----------

    [Fact(DisplayName = "B3-Order · Personel alanları boş, onay bekleyen müşteri siparişi yazılır")]
    [Trait("Kural", "B3-Order"), Trait("Tur", "Entegrasyon")]
    public async Task PendingCustomerOrder_IsAccepted()
    {
        // Verilen ve Ne zaman: müşterinin giriş yapmadan gönderdiği sipariş kaydedilince
        var db = NewDb();
        var order = PendingOrder(OpenBill(TestValues.Table(111)), "siparis-111");
        order.CustomerNote = "Çorbalar sıcak olsun.";
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        // O zaman: sipariş "onay bekliyor" durumunda ve karar alanları boş
        var saved = NewDb().Orders.Single(o => o.Id == order.Id);
        Assert.Equal(OrderStatus.PendingApproval, saved.Status);
        Assert.Null(saved.DecidedAt);
        Assert.Null(saved.DecidedByStaffId);
    }

    [Fact(DisplayName = "B3-Order · Karar zamanı dolu, onay bekleyen sipariş yazılamaz")]
    [Trait("Kural", "B3-Order"), Trait("Tur", "Entegrasyon")]
    public async Task PendingOrderWithDecidedAt_IsRejected()
    {
        // Verilen ve Ne zaman: onay bekleyen siparişe karar zamanı yazılınca
        var db = NewDb();
        var order = PendingOrder(OpenBill(TestValues.Table(112)), "siparis-112");
        order.DecidedAt = At.AddMinutes(2);
        order.DecidedBy = Cashier("kasa112");
        db.Orders.Add(order);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_orders_status_decided_at");
    }

    [Fact(DisplayName = "B3-Order · Karar zamanı boş, onaylanmış sipariş yazılamaz")]
    [Trait("Kural", "B3-Order"), Trait("Tur", "Entegrasyon")]
    public async Task ApprovedOrderWithoutDecidedAt_IsRejected()
    {
        // Verilen ve Ne zaman: onaylanmış ama karar zamanı unutulmuş sipariş kaydedilince
        var db = NewDb();
        var order = ApprovedOrder(OpenBill(TestValues.Table(113)), Cashier("kasa113"), "siparis-113");
        order.DecidedAt = null;
        order.DecidedBy = null;
        db.Orders.Add(order);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_orders_status_decided_at");
    }

    [Fact(DisplayName = "B3-Order · Karar veren personel boş, onaylanmış sipariş yazılamaz")]
    [Trait("Kural", "B3-Order"), Trait("Tur", "Entegrasyon")]
    public async Task ApprovedOrderWithoutDecidedBy_IsRejected()
    {
        // Verilen ve Ne zaman: onay zamanı yazılmış ama onaylayan personel unutulmuş sipariş kaydedilince
        var db = NewDb();
        var order = ApprovedOrder(OpenBill(TestValues.Table(123)), Cashier("kasa123"), "siparis-123");
        order.DecidedBy = null;
        db.Orders.Add(order);

        // O zaman: karar zamanı ve karar veren eşleşme kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ck_orders_decided_by");
    }

    [Fact(DisplayName = "B3-Order · Karar zamanı ve karar veren personeliyle onaylanmış sipariş yazılır")]
    [Trait("Kural", "B3-Order"), Trait("Tur", "Entegrasyon")]
    public async Task ApprovedOrderWithDecidedBy_IsAccepted()
    {
        // Verilen ve Ne zaman: kasiyerin onayladığı sipariş zamanı ve onaylayanıyla kaydedilince
        var db = NewDb();
        var cashier = Cashier("kasa124");
        var order = ApprovedOrder(OpenBill(TestValues.Table(124)), cashier, "siparis-124");
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        // O zaman: onaylayan personel siparişte yazılı
        var saved = NewDb().Orders.Single(o => o.Id == order.Id);
        Assert.Equal(OrderStatus.Approved, saved.Status);
        Assert.Equal(cashier.Id, saved.DecidedByStaffId);
    }

    [Fact(DisplayName = "B3-Order · Ret nedeni boş, reddedilmiş sipariş yazılamaz")]
    [Trait("Kural", "B3-Order"), Trait("Tur", "Entegrasyon")]
    public async Task RejectedOrderWithoutReason_IsRejected()
    {
        // Verilen ve Ne zaman: nedeni yazılmadan reddedilmiş sipariş kaydedilince
        var db = NewDb();
        var order = ApprovedOrder(OpenBill(TestValues.Table(114)), Cashier("kasa114"), "siparis-114");
        order.Status = OrderStatus.Rejected;
        db.Orders.Add(order);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_orders_status_reject_reason");
    }

    [Fact(DisplayName = "B3-Order · Ret nedeni dolu, onaylanmış sipariş yazılamaz")]
    [Trait("Kural", "B3-Order"), Trait("Tur", "Entegrasyon")]
    public async Task ApprovedOrderWithReason_IsRejected()
    {
        // Verilen ve Ne zaman: onaylanmış siparişe ret nedeni yazılınca
        var db = NewDb();
        var order = ApprovedOrder(OpenBill(TestValues.Table(115)), Cashier("kasa115"), "siparis-115");
        order.RejectReason = "Künefe tükendi.";
        db.Orders.Add(order);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_orders_status_reject_reason");
    }

    [Fact(DisplayName = "B3-Order · Nedeni yazılmış reddedilmiş sipariş yazılır")]
    [Trait("Kural", "B3-Order"), Trait("Tur", "Entegrasyon")]
    public async Task RejectedOrderWithReason_IsAccepted()
    {
        // Verilen ve Ne zaman: nedeniyle birlikte reddedilmiş sipariş kaydedilince
        var db = NewDb();
        var order = ApprovedOrder(OpenBill(TestValues.Table(116)), Cashier("kasa116"), "siparis-116");
        order.Status = OrderStatus.Rejected;
        order.RejectReason = "Künefe tükendi.";
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        // O zaman
        Assert.True(NewDb().Orders.Any(o => o.Id == order.Id && o.Status == OrderStatus.Rejected));
    }

    [Fact(DisplayName = "B3-Order · İptal zamanı boş, iptal edilmiş sipariş yazılamaz")]
    [Trait("Kural", "B3-Order"), Trait("Kural", "B4-M35"), Trait("Tur", "Entegrasyon")]
    public async Task CancelledOrderWithoutCancelledAt_IsRejected()
    {
        // Verilen ve Ne zaman: iptal zamanı ve iptal eden yazılmadan iptal edilmiş sipariş kaydedilince
        var db = NewDb();
        var order = ApprovedOrder(OpenBill(TestValues.Table(117)), Cashier("kasa117"), "siparis-117");
        order.Status = OrderStatus.Cancelled;
        db.Orders.Add(order);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_orders_status_cancelled_at");
    }

    [Fact(DisplayName = "B3-Order · İptal zamanı dolu, onaylanmış sipariş yazılamaz")]
    [Trait("Kural", "B3-Order"), Trait("Kural", "B4-M35"), Trait("Tur", "Entegrasyon")]
    public async Task ApprovedOrderWithCancelledAt_IsRejected()
    {
        // Verilen ve Ne zaman: başka masada satırı kaldığı için Approved kalan siparişe iptal zamanı yazılınca
        var db = NewDb();
        var cashier = Cashier("kasa118");
        var order = ApprovedOrder(OpenBill(TestValues.Table(118)), cashier, "siparis-118");
        order.CancelledAt = At.AddMinutes(30);
        order.CancelledBy = cashier;
        db.Orders.Add(order);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_orders_status_cancelled_at");
    }

    [Fact(DisplayName = "B3-Order · İptal eden personel boş, iptal edilmiş sipariş yazılamaz")]
    [Trait("Kural", "B3-Order"), Trait("Kural", "B4-M35"), Trait("Tur", "Entegrasyon")]
    public async Task CancelledOrderWithoutCancelledBy_IsRejected()
    {
        // Verilen ve Ne zaman: iptal zamanı yazılmış ama iptal eden unutulmuş sipariş kaydedilince
        var db = NewDb();
        var order = ApprovedOrder(OpenBill(TestValues.Table(119)), Cashier("kasa119"), "siparis-119");
        order.Status = OrderStatus.Cancelled;
        order.CancelledAt = At.AddMinutes(30);
        db.Orders.Add(order);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_orders_cancelled_by");
    }

    [Fact(DisplayName = "B3-Order · İptal zamanı ve iptal edeniyle iptal edilmiş sipariş yazılır; karar zamanı korunur")]
    [Trait("Kural", "B3-Order"), Trait("Kural", "B4-M35"), Trait("Tur", "Entegrasyon")]
    public async Task CancelledOrderWithAllFields_IsAccepted()
    {
        // Verilen ve Ne zaman: onaylanmış sipariş iptal edilip iptal alanlarıyla kaydedilince
        var db = NewDb();
        var cashier = Cashier("kasa120");
        var order = ApprovedOrder(OpenBill(TestValues.Table(120)), cashier, "siparis-120");
        order.Status = OrderStatus.Cancelled;
        order.CancelledAt = At.AddMinutes(30);
        order.CancelledBy = cashier;
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        // O zaman: sipariş iptal edilmiş, onay zamanı yerinde duruyor
        var saved = NewDb().Orders.Single(o => o.Id == order.Id);
        Assert.Equal(OrderStatus.Cancelled, saved.Status);
        Assert.Equal(At.AddMinutes(2), saved.DecidedAt);
        Assert.Equal(cashier.Id, saved.CancelledByStaffId);
    }

    [Fact(DisplayName = "B3-Order · Sözleşmede olmayan sipariş durumu yazılamaz")]
    [Trait("Kural", "B3-Order"), Trait("Tur", "Entegrasyon")]
    public async Task UnknownOrderStatus_IsRejected()
    {
        // Verilen ve Ne zaman: durumu sözleşmedeki dört değerden biri olmayan sipariş kaydedilince
        var db = NewDb();
        var order = ApprovedOrder(OpenBill(TestValues.Table(121)), Cashier("kasa121"), "siparis-121");
        order.Status = (OrderStatus)99;
        db.Orders.Add(order);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_orders_status");
    }

    [Fact(DisplayName = "B3-Order · Aynı istek anahtarıyla ikinci sipariş yazılamaz")]
    [Trait("Kural", "B3-Order"), Trait("Kural", "B4-M12"), Trait("Tur", "Entegrasyon")]
    public async Task DuplicateIdempotencyKey_IsRejected()
    {
        // Verilen: "siparis-122" anahtarıyla kaydedilmiş bir sipariş
        var bill = OpenBill(TestValues.Table(122));
        var db = NewDb();
        db.Orders.Add(PendingOrder(bill, "siparis-122"));
        await db.SaveChangesAsync();

        // Ne zaman: aynı anahtarla ikinci sipariş kaydedilince
        db.Orders.Add(PendingOrder(bill, "siparis-122"));

        // O zaman: benzersiz indeks reddeder
        await ConstraintAssert.RejectedByAsync(db, "ux_orders_idempotency_key");
    }
}
