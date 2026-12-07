using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Payments;

/// <summary>
/// Adisyondaki bir satır: siparişin durumu, birim fiyatı, adedi ve iptal edilip edilmediği.
/// </summary>
public record BillLine(OrderStatus OrderStatus, decimal UnitPrice, int Quantity, bool IsCancelled);

/// <summary>
/// Adisyonun toplam, ödenen ve kalan tutarını hesaplar (docs/CONTRACT.md Bölüm 4, madde 2–4).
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
}