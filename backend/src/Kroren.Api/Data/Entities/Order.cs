using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Data.Entities;

/// <summary>
/// Sipariş. BillId sipariş anındaki adisyondur; aktarmada değişmez.
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.6 alanları). Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class Order
{
    public int Id { get; set; }
    public int BillId { get; set; }
    public OrderStatus Status { get; set; } = OrderStatus.PendingApproval;
    public string? CustomerNote { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DecidedAt { get; set; }
    public int? DecidedByStaffId { get; set; }
    public string? RejectReason { get; set; }
    public required string IdempotencyKey { get; set; }
    /// <summary>İptal zamanı (sözleşme 0.6). Yalnızca Cancelled siparişte dolu.</summary>
    public DateTimeOffset? CancelledAt { get; set; }
    public int? CancelledByStaffId { get; set; }

    public Bill Bill { get; set; } = null!;
    public Staff? DecidedBy { get; set; }
    public Staff? CancelledBy { get; set; }
    public List<OrderItem> Items { get; } = [];
}
