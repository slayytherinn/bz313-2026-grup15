using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Payments;

/// <summary>
/// Adisyondaki bir satır: siparişin durumu, birim fiyatı, adedi ve iptal edilip edilmediği.
/// </summary>
public record BillLine(OrderStatus OrderStatus, decimal UnitPrice, int Quantity, bool IsCancelled);

/// <summary>
/// Adisyonun toplam, ödenen ve kalan tutarını hesaplar ve ödemeyi kontrol eder
/// (docs/CONTRACT.md Bölüm 1.3 ve Bölüm 4, madde 2–5).
/// Veritabanını bilmez; yalnızca kendisine verilen satırlar ve ödemelerle çalışır.
/// </summary>
public static class BillCalculator
{
    // Madde 2: Yalnızca onaylanmış siparişlerin iptal edilmemiş satırları toplama girer.
    public static decimal Total(IEnumerable<BillLine> lines) =>
        lines
            .Where(line => line.OrderStatus == OrderStatus.Approved && !line.IsCancelled)
            .Sum(line => line.UnitPrice * line.Quantity);

    // Madde 3: Ödenen, kaydedilen ödemelerin toplamıdır.
    public static decimal Paid(IEnumerable<decimal> paymentAmounts) => paymentAmounts.Sum();

    // Madde 4: Kalan hiçbir yerde saklanmaz, her seferinde hesaplanır.
    public static decimal Remaining(decimal total, decimal paid) => total - paid;

    // Ödeme kaydedilmeden önceki kontrol (Bölüm 1.3 ve Bölüm 4, madde 5).
    // Ödeme kabul edilirse null, edilmezse sözleşmedeki hata kodunu döner.
    public static string? CheckPayment(decimal amount, decimal remaining, BillStatus billStatus)
    {
        // 1. Tutar 0'dan büyük olmalı ve en fazla 2 ondalık basamak taşımalı.
        if (amount <= 0 || decimal.Round(amount, 2) != amount)
            return ErrorCodes.ValidationFailed;

        // 2. Kapanmış adisyona ödeme eklenmez.
        if (billStatus == BillStatus.Closed)
            return ErrorCodes.BillClosed;

        // 3. Tutar kalandan büyük olamaz (eşit olabilir).
        if (amount > remaining)
            return ErrorCodes.AmountExceedsRemaining;

        return null;
    }

    // Madde 5: Ödemeden sonra kalan 0 olursa adisyon kapanır.
    public static bool ShouldClose(decimal remainingAfterPayment) => remainingAfterPayment == 0m;
}