namespace Kroren.Api.Data.Entities;

/// <summary>
/// Masa. Silinmez; IsActive = false yapılır. Adisyon, oturum ve çağrı listeleri burada yazılmaz (Data/README.md, gezinme kuralı).
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.5 alanları). Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class DiningTable
{
    public int Id { get; set; }
    public int No { get; set; }
    public required string QrKey { get; set; }
    public bool IsActive { get; set; } = true;
}
