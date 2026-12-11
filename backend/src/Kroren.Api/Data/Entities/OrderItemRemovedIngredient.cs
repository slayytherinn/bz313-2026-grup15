namespace Kroren.Api.Data.Entities;

/// <summary>
/// Müşterinin çıkardığı malzeme. Birleşik birincil anahtar: (OrderItemId, IngredientId).
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.5 alanları). Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class OrderItemRemovedIngredient
{
    public int OrderItemId { get; set; }
    public int IngredientId { get; set; }

    public OrderItem OrderItem { get; set; } = null!;
    public Ingredient Ingredient { get; set; } = null!;
}
