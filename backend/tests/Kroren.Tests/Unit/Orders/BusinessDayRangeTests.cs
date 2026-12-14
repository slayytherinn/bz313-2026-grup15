using Kroren.Api.Features.Common;

namespace Kroren.Tests.Unit.Orders;

public class BusinessDayRangeTests
{
    [Fact(DisplayName = "B1-IsGunu · 6 Aralık iş günü 6 Aralık 05.00 – 7 Aralık 05.00 (İstanbul) aralığıdır")]
    [Trait("Kural", "B1-IsGunu"), Trait("Tur", "Birim")]
    public void Range_IsFiveToFive()
    {
        // Verilen / Ne zaman
        var (start, end) = BusinessDay.Range(new DateOnly(2026, 12, 6));

        // O zaman: İstanbul UTC+3, yani 02.00 UTC – ertesi gün 02.00 UTC
        Assert.Equal(new DateTimeOffset(2026, 12, 6, 2, 0, 0, TimeSpan.Zero), start.ToUniversalTime());
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 2, 0, 0, TimeSpan.Zero), end.ToUniversalTime());
    }
}
