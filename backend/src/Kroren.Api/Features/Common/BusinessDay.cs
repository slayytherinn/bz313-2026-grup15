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

    /// <summary>İş gününün başladığı ve bittiği anlar: [05.00, ertesi gün 05.00).</summary>
    public static (DateTimeOffset Start, DateTimeOffset End) Range(DateOnly day)
    {
        var localStart = day.ToDateTime(new TimeOnly(5, 0));
        var start = new DateTimeOffset(localStart, Istanbul.GetUtcOffset(localStart));
        var localEnd = localStart.AddDays(1);
        var end = new DateTimeOffset(localEnd, Istanbul.GetUtcOffset(localEnd));
        // Veritabanı sürücüsü (Npgsql) timestamptz için yalnızca UTC kabul eder.
        return (start.ToUniversalTime(), end.ToUniversalTime());
    }
}
