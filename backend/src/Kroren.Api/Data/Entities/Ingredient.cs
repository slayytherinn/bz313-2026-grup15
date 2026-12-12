namespace Kroren.Api.Data.Entities;

/// <summary>
/// Malzeme. Silinmez; IsActive = false yapılır.
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.5 alanları). Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class Ingredient
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public required LocalizedText Name { get; set; }
    public bool IsRemovable { get; set; } = true;
    public bool IsActive { get; set; } = true;

    public Product Product { get; set; } = null!;
}
