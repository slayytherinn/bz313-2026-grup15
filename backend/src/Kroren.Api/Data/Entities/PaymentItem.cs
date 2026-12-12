namespace Kroren.Api.Data.Entities;

/// <summary>
/// Ürün bazlı ödemenin hangi satırdan kaç adet ödediği ("2 ramenden 1'i ödendi").
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.6). Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class PaymentItem
{
    public int PaymentId { get; set; }
    public int OrderItemId { get; set; }
    public int Quantity { get; set; }

    public Payment Payment { get; set; } = null!;
    public OrderItem OrderItem { get; set; } = null!;
}
