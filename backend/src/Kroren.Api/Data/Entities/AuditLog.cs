using System.Text.Json;
using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Data.Entities;

/// <summary>
/// Değişiklik kaydı. Yalnızca eklenir; güncellenmez, silinmez.
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.5 alanları). Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class AuditLog
{
    public long Id { get; set; }
    public DateTimeOffset At { get; set; }
    public int StaffId { get; set; }
    public required string EntityType { get; set; }
    public int EntityId { get; set; }
    public AuditAction Action { get; set; }
    public JsonDocument? OldValue { get; set; }
    public JsonDocument? NewValue { get; set; }
    public string? Note { get; set; }

    public Staff Staff { get; set; } = null!;
}
