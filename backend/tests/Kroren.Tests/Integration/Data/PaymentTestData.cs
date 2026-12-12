using System.Text.Json;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using static Kroren.Tests.Integration.Data.OrderTestData;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Ödeme, değişiklik kaydı ve fiş testleri için örnek kayıtlar (docs/CONTRACT.md Bölüm 9: Masa 7'de 215,00 TL'lik adisyona 100,00 TL nakit).
/// Her çağrı yeni nesne verir; testler masa numarasını ve kullanıcı adını kendisi seçer.
/// </summary>
internal static class PaymentTestData
{
    /// <summary>Kasiyerin kaydettiği nakit ödeme (tutar bazlı).</summary>
    public static Payment CashPayment(Bill bill, Staff cashier, decimal amount, string? idempotencyKey) => new()
    {
        Bill = bill,
        Method = PaymentMethod.Cash,
        Amount = amount,
        RecordedAt = At.AddMinutes(30),
        RecordedBy = cashier,
        IdempotencyKey = idempotencyKey,
    };

    public static Staff Manager(string username) => new()
    {
        Username = username,
        FullName = "Mehmet Yönetici",
        Role = StaffRole.Manager,
        PasswordHash = "test-ozet",
    };

    /// <summary>Ödemeyi kasiyerin başlattığı, yöneticinin PIN'iyle onayladığı iptal (dört alan birlikte).</summary>
    public static void Cancel(Payment payment, Staff cashier, Staff manager)
    {
        payment.CancelledAt = At.AddMinutes(40);
        payment.CancelledBy = cashier;
        payment.CancelApprovedBy = manager;
        payment.CancelReason = "Yanlışlıkla kart girildi";
    }

    /// <summary>Onaylanan siparişin mutfak fişi ("New"), basılmayı bekliyor.</summary>
    public static PrintJob NewReceipt(Order order) => new()
    {
        Order = order,
        Type = PrintJobType.New,
        Payload = JsonDocument.Parse("""{ "tableNo": 7, "lines": [ { "name": "Mercimek Çorbası", "quantity": 2 } ] }"""),
        CreatedAt = At.AddMinutes(2),
    };

    /// <summary>Masa aktarma fişi: birden çok siparişe ait olduğu için siparişe bağlanmaz.</summary>
    public static PrintJob TransferReceipt() => new()
    {
        Type = PrintJobType.Transfer,
        Payload = JsonDocument.Parse("""{ "fromTableNo": 3, "toTableNo": 5, "lines": [ { "name": "Ayran", "quantity": 1 } ] }"""),
        CreatedAt = At.AddMinutes(5),
    };
}
