namespace Kroren.Api.Features.Common;

/// <summary>
/// İş günü: Europe/Istanbul saatiyle 05.00'te başlar, ertesi gün 05.00'te biter (CONTRACT Bölüm 1).
/// "6 Aralık" iş günü = 6 Aralık 05.00 – 7 Aralık 05.00. Raporlar, günü kapatma ve ödeme iptali de bunu kullanır.
/// Sahibi: B · Arka uç
/// </summary>
public static class BusinessDay
{
    private static readonly TimeZoneInfo Istanbul = TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
    private static readonly TimeSpan DayStart = TimeSpan.FromHours(5);

    /// <summary>Verilen anın hangi iş gününe düştüğü.</summary>
    public static DateOnly Of(DateTimeOffset instant)
    {
        var local = TimeZoneInfo.ConvertTime(instant, Istanbul);
        return DateOnly.FromDateTime(local.DateTime - DayStart);
    }
}
