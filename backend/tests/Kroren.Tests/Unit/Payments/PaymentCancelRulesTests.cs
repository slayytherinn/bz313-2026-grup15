using Kroren.Api.Features.Payments;
using Kroren.Api.Shared.Contract;

namespace Kroren.Tests.Unit.Payments;

/// <summary>Ödeme iptali kuralları: onay PIN'inin biçimi ve iş günü sınırı (madde 36, 38).</summary>
public class PaymentCancelRulesTests
{
    private static readonly TimeSpan Istanbul = TimeSpan.FromHours(3);

    [Theory(DisplayName = "B4-M38 · Onay PIN'i tam 4 rakam olmalı")]
    [InlineData("1234", true)]
    [InlineData("0000", true)]
    [InlineData("123", false)]
    [InlineData("12345", false)]
    [InlineData("12a4", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M38"), Trait("Tur", "Birim")]
    public void Pin_MustBeFourDigits(string? pin, bool expected)
    {
        Assert.Equal(expected, PaymentCancelRules.IsWellFormedPin(pin));
    }

    [Fact(DisplayName = "B4-M36 · 04.59'da alınan ödeme 05.00'te iptal edilemez (önceki iş günü)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M36"), Trait("Tur", "Birim")]
    public void PaymentAt0459_CancelAt0500_IsOutsideBusinessDay()
    {
        // Verilen
        var recordedAt = new DateTimeOffset(2026, 12, 6, 4, 59, 0, Istanbul);
        var now = new DateTimeOffset(2026, 12, 6, 5, 0, 0, Istanbul);

        // Ne zaman / O zaman
        Assert.Equal(ErrorCodes.PaymentOutsideBusinessDay, PaymentCancelRules.CheckBusinessDay(recordedAt, now));
    }

    [Fact(DisplayName = "B4-M36 · 05.00'te alınan ödeme ertesi gün 04.59'da iptal edilebilir (aynı iş günü)")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M36"), Trait("Tur", "Birim")]
    public void PaymentAt0500_CancelNextDayAt0459_IsSameBusinessDay()
    {
        var recordedAt = new DateTimeOffset(2026, 12, 5, 5, 0, 0, Istanbul);
        var now = new DateTimeOffset(2026, 12, 6, 4, 59, 0, Istanbul);

        Assert.Null(PaymentCancelRules.CheckBusinessDay(recordedAt, now));
    }

    [Theory(DisplayName = "B4-M37 · Düzeltmede yeni ödemelerin toplamı eski tutara eşit olmalı (215,00)")]
    [InlineData(true, "115.00", "100.00")]
    [InlineData(true, "215.00")]
    [InlineData(false, "115.00", "99.99")]
    [InlineData(false, "115.00", "100.01")]
    [InlineData(false, "215.00", "0.00")]
    [InlineData(false, "214.995", "0.005")]
    [InlineData(false)]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M37"), Trait("Tur", "Birim")]
    public void NewPayments_MustMatchOldAmount(bool valid, params string[] amounts)
    {
        // Verilen / Ne zaman
        var problem = PaymentCancelRules.CheckNewPayments(
            215.00m, amounts.Select(a => decimal.Parse(a, System.Globalization.CultureInfo.InvariantCulture)).ToList());

        // O zaman
        Assert.Equal(valid, problem is null);
    }
}
