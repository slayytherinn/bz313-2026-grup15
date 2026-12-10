using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Data.Entities;

/// <summary>
/// Adisyon. Toplam, ödenen ve kalan saklanmaz; her seferinde hesaplanır.
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.5 alanları). Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class Bill
{
    public int Id { get; set; }
    public int TableId { get; set; }
    public BillStatus Status { get; set; } = BillStatus.Open;
    public DateTimeOffset OpenedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }

    public DiningTable Table { get; set; } = null!;
    public List<Order> Orders { get; } = [];

    /// <summary>Bu adisyona şu an yazılı satırlar (OrderItem.BillId); aktarmada değişir.</summary>
    public List<OrderItem> Items { get; } = [];
    public List<Payment> Payments { get; } = [];
}
