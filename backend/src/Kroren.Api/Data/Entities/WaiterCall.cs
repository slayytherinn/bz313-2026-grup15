using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Data.Entities;

/// <summary>
/// Garson çağrısı (Could).
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.5 alanları). Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class WaiterCall
{
    public int Id { get; set; }
    public int TableId { get; set; }
    public WaiterCallStatus Status { get; set; } = WaiterCallStatus.Open;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public int? ClosedByStaffId { get; set; }

    public DiningTable Table { get; set; } = null!;
    public Staff? ClosedBy { get; set; }
}
