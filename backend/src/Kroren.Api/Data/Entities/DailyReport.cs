using System.Text.Json;

namespace Kroren.Api.Data.Entities;

/// <summary>
/// Kapatılmış iş gününün gün sonu raporu. Bir kez yazılır; güncellenmez, silinmez.
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.6) ve Bölüm 4, madde 44–46. Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public class DailyReport
{
    /// <summary>İş gününün başladığı takvim günü ("6 Aralık" = 6 Aralık 05.00 – 7 Aralık 05.00). Birincil anahtar.</summary>
    public DateOnly BusinessDate { get; set; }
    public DateTimeOffset ClosedAt { get; set; }
    public int ClosedByStaffId { get; set; }

    /// <summary>Raporun kapatma anındaki hâli (GET /api/reports/daily yanıtıyla aynı biçim).</summary>
    public required JsonDocument Payload { get; set; }

    public Staff ClosedBy { get; set; } = null!;
}
