namespace Kroren.Api.Data.Entities;

/// <summary>
/// Sipariş satırı. UnitPrice ve ProductNameTr sipariş anında yazılır, sonra değişmez. BillId satırın şu an yazılı olduğu adisyondur.
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.5 alanları). Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int BillId { get; set; }
    public int ProductId { get; set; }
    public required string ProductNameTr { get; set; }
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public bool IsCancelled { get; set; }
    public int? TransferredFromItemId { get; set; }

    public Order Order { get; set; } = null!;
    public Bill Bill { get; set; } = null!;
    public Product Product { get; set; } = null!;
    public OrderItem? TransferredFrom { get; set; }
    public List<OrderItemRemovedIngredient> RemovedIngredients { get; } = [];
}
