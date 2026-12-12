using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Data.Entities;

/// <summary>
/// Ödeme. Tutar kayıttan sonra değişmez.
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.5 alanları). Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class Payment
{
    public int Id { get; set; }
    public int BillId { get; set; }
    public PaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public int RecordedByStaffId { get; set; }
    public required string IdempotencyKey { get; set; }

    public Bill Bill { get; set; } = null!;
    public Staff RecordedBy { get; set; } = null!;
}
