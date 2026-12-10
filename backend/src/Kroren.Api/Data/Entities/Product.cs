namespace Kroren.Api.Data.Entities;

/// <summary>
/// Ürün. Silinmez; IsOnMenu = false yapılır. IsBundle = true ise paket menüdür (BundleItems).
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.5 alanları). Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class Product
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public required LocalizedText Name { get; set; }
    public LocalizedText Description { get; set; } = new();
    public decimal Price { get; set; }
    public bool IsSoldOut { get; set; }
    public bool IsBundle { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsOnMenu { get; set; } = true;
    public bool IsFeatured { get; set; }
    public string[] Allergens { get; set; } = [];

    public Category Category { get; set; } = null!;
    public List<Ingredient> Ingredients { get; } = [];

    /// <summary>Paket menünün içeriği (bu ürün paketse).</summary>
    public List<BundleItem> BundleItems { get; } = [];
}
