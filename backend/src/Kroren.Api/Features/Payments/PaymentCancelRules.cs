using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Payments;

/// <summary>
/// Ödeme iptali ve düzeltmesi kuralları (CONTRACT Bölüm 4, madde 36–38). Veritabanına dokunmaz.
/// </summary>
public static class PaymentCancelRules
{
    /// <summary>Onay PIN'i tam 4 rakamdır (Bölüm 1.3).</summary>
    public static bool IsWellFormedPin(string? pin) =>
        pin is { Length: 4 } && pin.All(char.IsAsciiDigit);

    /// <summary>
    /// Ödeme yalnızca kaydedildiği iş günü içinde iptal edilir ya da düzeltilir (madde 36).
    /// İş günü İstanbul saatiyle 05.00'te başlar.
    /// </summary>
    public static string? CheckBusinessDay(DateTimeOffset recordedAt, DateTimeOffset now) =>
        BusinessDay.Of(recordedAt) == BusinessDay.Of(now) ? null : ErrorCodes.PaymentOutsideBusinessDay;
}
