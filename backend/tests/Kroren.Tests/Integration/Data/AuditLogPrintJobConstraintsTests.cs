using System.Text.Json;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using static Kroren.Tests.Integration.Data.OrderTestData;
using static Kroren.Tests.Integration.Data.PaymentTestData;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Değişiklik kaydı (audit_logs) ve fiş işi (print_jobs) tablolarının kısıtları (docs/CONTRACT.md Bölüm 3 ve Bölüm 8).
/// Testler aynı veritabanını paylaşır; her test kendi masasını (601–699) ve personelini oluşturur.
/// </summary>
public class AuditLogPrintJobConstraintsTests(KrorenApiFactory factory) : DataTestBase(factory)
{
    // ---------- audit_logs ----------

    [Fact(DisplayName = "B3-AuditLog · Sipariş onayının değişiklik kaydı eski ve yeni değeriyle yazılır")]
    [Trait("Kural", "B3-AuditLog"), Trait("Kural", "B4-M13"), Trait("Tur", "Entegrasyon")]
    public async Task OrderApprovedLog_IsSaved()
    {
        // Verilen ve Ne zaman: kasiyer 42 numaralı siparişi onaylayınca kayıt yazılır
        var db = NewDb();
        var log = new AuditLog
        {
            At = At,
            Staff = Cashier("kasa601"),
            EntityType = "Order",
            EntityId = 42,
            Action = AuditAction.OrderApproved,
            OldValue = JsonDocument.Parse("""{ "status": "PendingApproval" }"""),
            NewValue = JsonDocument.Parse("""{ "status": "Approved" }"""),
        };
        db.AuditLogs.Add(log);
        await db.SaveChangesAsync();

        // O zaman: işlem metin olarak, değerler jsonb olarak geri okunur
        var saved = NewDb().AuditLogs.Single(a => a.Id == log.Id);
        Assert.Equal(AuditAction.OrderApproved, saved.Action);
        Assert.Equal("Approved", saved.NewValue!.RootElement.GetProperty("status").GetString());
    }

    [Fact(DisplayName = "B3-AuditLog · Listede olmayan işlem türü yazılamaz")]
    [Trait("Kural", "B3-AuditLog"), Trait("Tur", "Entegrasyon")]
    public async Task UnknownAction_IsRejected()
    {
        // Verilen: personel
        var db = NewDb();
        var cashier = Cashier("kasa602");
        db.Staff.Add(cashier);
        await db.SaveChangesAsync();

        // Ne zaman ve O zaman: EF Core'u atlayıp 'OrderDeleted' işlemiyle yazılınca reddedilir
        await ConstraintAssert.SqlRejectedByAsync(db,
            $"INSERT INTO audit_logs (at, staff_id, entity_type, entity_id, action) VALUES ({At}, {cashier.Id}, 'Order', 42, 'OrderDeleted')",
            "ck_audit_logs_action");
    }

    // ---------- print_jobs ----------

    [Fact(DisplayName = "B3-PrintJob · Onaylanan siparişin fişi basılmayı bekleyen iş olarak yazılır")]
    [Trait("Kural", "B3-PrintJob"), Trait("Kural", "B4-M11"), Trait("Tur", "Entegrasyon")]
    public async Task NewReceipt_IsSavedAsPending()
    {
        // Verilen ve Ne zaman: onaylanan siparişin "New" fişi kaydedilince
        var db = NewDb();
        var job = NewReceipt(ApprovedOrder(OpenBill(TestValues.Table(603)), Cashier("kasa603"), "siparis-603"));
        db.PrintJobs.Add(job);
        await db.SaveChangesAsync();

        // O zaman: bekliyor durumunda, deneme sayısı 0
        var saved = NewDb().PrintJobs.Single(j => j.Id == job.Id);
        Assert.Equal(PrintJobStatus.Pending, saved.Status);
        Assert.Equal(0, saved.Attempts);
        Assert.Null(saved.PrintedAt);
    }

    [Fact(DisplayName = "B3-PrintJob · Masa aktarma fişi siparişe bağlanmadan yazılır")]
    [Trait("Kural", "B3-PrintJob"), Trait("Tur", "Entegrasyon")]
    public async Task TransferReceiptWithoutOrder_IsAccepted()
    {
        // Verilen ve Ne zaman: Masa 3 → Masa 5 aktarma fişi kaydedilince
        var db = NewDb();
        var job = TransferReceipt();
        db.PrintJobs.Add(job);
        await db.SaveChangesAsync();

        // O zaman
        Assert.Null(NewDb().PrintJobs.Single(j => j.Id == job.Id).OrderId);
    }

    [Fact(DisplayName = "B3-PrintJob · Siparişe bağlı aktarma fişi yazılamaz")]
    [Trait("Kural", "B3-PrintJob"), Trait("Tur", "Entegrasyon")]
    public async Task TransferReceiptWithOrder_IsRejected()
    {
        // Verilen ve Ne zaman: aktarma fişine sipariş yazılınca
        var db = NewDb();
        var job = NewReceipt(ApprovedOrder(OpenBill(TestValues.Table(604)), Cashier("kasa604"), "siparis-604"));
        job.Type = PrintJobType.Transfer;
        db.PrintJobs.Add(job);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_print_jobs_type_order_id");
    }

    [Fact(DisplayName = "B3-PrintJob · Siparişi olmayan yeni sipariş fişi yazılamaz")]
    [Trait("Kural", "B3-PrintJob"), Trait("Tur", "Entegrasyon")]
    public async Task NewReceiptWithoutOrder_IsRejected()
    {
        // Verilen ve Ne zaman: "New" fişi siparişsiz kaydedilince
        var db = NewDb();
        var job = TransferReceipt();
        job.Type = PrintJobType.New;
        db.PrintJobs.Add(job);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_print_jobs_type_order_id");
    }

    [Fact(DisplayName = "B3-PrintJob · Basılma zamanı olmayan basılmış fiş yazılamaz")]
    [Trait("Kural", "B3-PrintJob"), Trait("Tur", "Entegrasyon")]
    public async Task PrintedWithoutPrintedAt_IsRejected()
    {
        // Verilen ve Ne zaman: durumu Printed ama basılma zamanı boş fiş kaydedilince
        var db = NewDb();
        var job = TransferReceipt();
        job.Status = PrintJobStatus.Printed;
        db.PrintJobs.Add(job);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_print_jobs_status_printed_at");
    }

    [Fact(DisplayName = "B3-PrintJob · Basılma zamanı dolu bekleyen fiş yazılamaz")]
    [Trait("Kural", "B3-PrintJob"), Trait("Tur", "Entegrasyon")]
    public async Task PendingWithPrintedAt_IsRejected()
    {
        // Verilen ve Ne zaman: bekleyen fişe basılma zamanı yazılınca
        var db = NewDb();
        var job = TransferReceipt();
        job.PrintedAt = At.AddMinutes(6);
        db.PrintJobs.Add(job);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_print_jobs_status_printed_at");
    }

    [Fact(DisplayName = "B3-PrintJob · Basılmış fiş basılma zamanı ve deneme sayısıyla yazılır")]
    [Trait("Kural", "B3-PrintJob"), Trait("Tur", "Entegrasyon")]
    public async Task PrintedWithPrintedAt_IsAccepted()
    {
        // Verilen ve Ne zaman: fiş ilk denemede basılınca
        var db = NewDb();
        var job = TransferReceipt();
        job.Status = PrintJobStatus.Printed;
        job.PrintedAt = At.AddMinutes(6);
        job.Attempts = 1;
        db.PrintJobs.Add(job);
        await db.SaveChangesAsync();

        // O zaman
        Assert.Equal(PrintJobStatus.Printed, NewDb().PrintJobs.Single(j => j.Id == job.Id).Status);
    }

    [Fact(DisplayName = "B3-PrintJob · Sınır: deneme sayısı -1 olan fiş yazılamaz")]
    [Trait("Kural", "B3-PrintJob"), Trait("Tur", "Entegrasyon")]
    public async Task NegativeAttempts_IsRejected()
    {
        // Verilen ve Ne zaman: deneme sayısı -1 olan fiş kaydedilince
        var db = NewDb();
        var job = TransferReceipt();
        job.Attempts = -1;
        db.PrintJobs.Add(job);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_print_jobs_attempts_non_negative");
    }

    [Fact(DisplayName = "B3-PrintJob · Listede olmayan fiş türü yazılamaz")]
    [Trait("Kural", "B3-PrintJob"), Trait("Tur", "Entegrasyon")]
    public async Task UnknownType_IsRejected()
    {
        // Verilen: onaylanmış sipariş (kayıt yalnızca tür kuralını bozsun diye fiş siparişe bağlanır)
        var db = NewDb();
        var order = ApprovedOrder(OpenBill(TestValues.Table(605)), Cashier("kasa605"), "siparis-605");
        db.Orders.Add(order);
        await db.SaveChangesAsync();

        // Ne zaman ve O zaman: EF Core'u atlayıp 'Campaign' türüyle yazılınca reddedilir
        await ConstraintAssert.SqlRejectedByAsync(db,
            $"INSERT INTO print_jobs (type, order_id, status, payload, created_at, attempts) VALUES ('Campaign', {order.Id}, 'Pending', '{{}}'::jsonb, {At}, 0)",
            "ck_print_jobs_type");
    }

    [Fact(DisplayName = "B3-PrintJob · Listede olmayan fiş durumu yazılamaz")]
    [Trait("Kural", "B3-PrintJob"), Trait("Tur", "Entegrasyon")]
    public async Task UnknownStatus_IsRejected()
    {
        // Verilen
        var db = NewDb();

        // Ne zaman ve O zaman: EF Core'u atlayıp 'Lost' durumuyla yazılınca reddedilir
        await ConstraintAssert.SqlRejectedByAsync(db,
            $"INSERT INTO print_jobs (type, status, payload, created_at, attempts) VALUES ('Transfer', 'Lost', '{{}}'::jsonb, {At}, 0)",
            "ck_print_jobs_status");
    }
}
