using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Data.Entities;

/// <summary>
/// Personel. Silinmez; IsActive = false yapılır. Parola yalnızca özet olarak saklanır. Sipariş, ödeme ve kayıt listeleri burada yazılmaz (Data/README.md, gezinme kuralı).
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.6 alanları). Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class Staff
{
    public int Id { get; set; }
    public required string Username { get; set; }
    public required string FullName { get; set; }
    public StaffRole Role { get; set; }
    public required string PasswordHash { get; set; }

        /// <summary>Yönetici onay PIN'inin özeti (sözleşme 0.6). Yalnızca Manager rolünde dolu olabilir.</summary>
    public string? ApprovalPinHash { get; set; }
    public bool IsActive { get; set; } = true;
}
