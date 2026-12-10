using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Data.Entities;

/// <summary>
/// Masa oturumu. Id, masa oturumu token'ının sub değeridir.
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.5 alanları). Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class TableSession
{
    public Guid Id { get; set; }
    public int TableId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
    public SessionEndReason? RevokeReason { get; set; }

    public DiningTable Table { get; set; } = null!;
}
