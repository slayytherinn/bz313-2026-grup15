namespace Kroren.Api.Data.Entities;

/// <summary>
/// Paket menünün içindeki ürün. Birleşik birincil anahtar: (BundleProductId, ProductId).
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.5 alanları). Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class BundleItem
{
    public int BundleProductId { get; set; }
    public int ProductId { get; set; }
    public int Quantity { get; set; }

    public Product BundleProduct { get; set; } = null!;
    public Product Product { get; set; } = null!;
}
