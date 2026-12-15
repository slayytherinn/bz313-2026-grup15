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

    /// <summary>
    /// Düzeltmede girilen yeni ödemeler (madde 37): en az bir ödeme; her tutar 0'dan büyük ve en fazla 2 ondalık;
    /// toplamı eski ödemenin tutarına eşit. Sorun yoksa null, varsa açıklama döner.
    /// </summary>
    public static string? CheckNewPayments(decimal oldAmount, IReadOnlyList<decimal> amounts)
    {
        if (amounts.Count == 0)
            return "En az bir yeni ödeme girilmeli.";
        if (amounts.Any(a => a <= 0 || decimal.Round(a, 2) != a))
            return "Her tutar 0'dan büyük olmalı ve en fazla 2 ondalık içermeli.";
        if (amounts.Sum() != oldAmount)
            return $"Yeni ödemelerin toplamı eski ödemenin tutarına ({oldAmount:0.00}) eşit olmalı.";
        return null;
    }
}
