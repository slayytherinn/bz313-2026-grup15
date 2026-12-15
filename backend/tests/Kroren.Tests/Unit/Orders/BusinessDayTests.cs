using System.Globalization;
using Kroren.Api.Features.Common;

namespace Kroren.Tests.Unit.Orders;

public class BusinessDayTests
{
    [Theory(DisplayName = "B1-IsGunu · İş günü İstanbul saatiyle 05.00'te başlar, ertesi gün 05.00'te biter")]
    [Trait("Kural", "B1-IsGunu"), Trait("Tur", "Birim")]
    [InlineData("2026-12-06T01:59:00Z", "2026-12-05")] // 6 Aralık 04.59 İstanbul: hâlâ 5 Aralık iş günü
    [InlineData("2026-12-06T02:00:00Z", "2026-12-06")] // 6 Aralık 05.00 İstanbul: 6 Aralık iş günü başlar
    [InlineData("2026-12-06T23:00:00Z", "2026-12-06")] // 7 Aralık 02.00 İstanbul: hâlâ 6 Aralık iş günü
    public void BusinessDay_StartsAtFiveInIstanbul(string instantUtc, string expectedDate)
    {
        // Verilen
        var instant = DateTimeOffset.Parse(instantUtc, CultureInfo.InvariantCulture);

        // Ne zaman
        var day = BusinessDay.Of(instant);

        // O zaman
        Assert.Equal(DateOnly.Parse(expectedDate, CultureInfo.InvariantCulture), day);
    }
}
