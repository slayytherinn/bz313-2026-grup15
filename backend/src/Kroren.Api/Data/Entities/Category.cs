namespace Kroren.Api.Data.Entities;

/// <summary>
/// Kategori.
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.5 alanları). Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class Category
{
    public int Id { get; set; }
    public required LocalizedText Name { get; set; }
    public int SortOrder { get; set; }

    public List<Product> Products { get; } = [];
}
