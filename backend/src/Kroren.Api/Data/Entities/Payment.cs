using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Data.Entities;

/// <summary>
/// Ödeme. Tutar kayıttan sonra değişmez; ödeme silinmez, iptal edilir (Bölüm 4, madde 36).
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.6 alanları). Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class Payment
{
    public int Id { get; set; }
    public int BillId { get; set; }
    public PaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public int RecordedByStaffId { get; set; }

    /// <summary>Boş olabilir; doluysa benzersiz. Düzeltmede yalnızca ilk yeni ödemeye yazılır.</summary>
    public string? IdempotencyKey { get; set; }

    /// <summary>Bu ödeme bir düzeltmeyle girildiyse düzeltilen eski ödeme (madde 37).</summary>
    public int? CorrectedFromPaymentId { get; set; }

    // Dört iptal alanı ya hep dolu ya hep boştur.
    public DateTimeOffset? CancelledAt { get; set; }
    public int? CancelledByStaffId { get; set; }
    public int? CancelApprovedByStaffId { get; set; }
    public string? CancelReason { get; set; }

    public Bill Bill { get; set; } = null!;
    public Staff RecordedBy { get; set; } = null!;
    public Payment? CorrectedFrom { get; set; }
    public Staff? CancelledBy { get; set; }
    public Staff? CancelApprovedBy { get; set; }

    /// <summary>Ürün bazlı ödemenin karşıladığı satırlar; tutar bazlı ödemede boştur (madde 40).</summary>
    public List<PaymentItem> Items { get; } = [];
}
