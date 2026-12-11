using Kroren.Api.Features.Payments;
using Kroren.Api.Shared.Contract;

namespace Kroren.Tests.Unit.Payments;

public class BillCalculatorTests
{
    // ---------- Toplam, ödenen, kalan ----------

    [Fact(DisplayName = "B4-M2 · Toplama yalnızca onaylı siparişlerin iptal edilmemiş satırları girer")]
    [Trait("Kural", "B4-M2"), Trait("Tur", "Birim")]
    public void Total_counts_only_approved_and_not_cancelled_lines()
    {
        // Verilen
        var lines = new[]
        {
            new BillLine(OrderStatus.Approved, 90.00m, 2, IsCancelled: false),         // 180 TL, girer
            new BillLine(OrderStatus.Approved, 35.00m, 1, IsCancelled: false),         // 35 TL, girer
            new BillLine(OrderStatus.Approved, 35.00m, 1, IsCancelled: true),          // iptal, girmez
            new BillLine(OrderStatus.PendingApproval, 260.00m, 1, IsCancelled: false), // onay bekliyor, girmez
            new BillLine(OrderStatus.Rejected, 40.00m, 2, IsCancelled: false),         // reddedildi, girmez
        };

        // Ne zaman
        var total = BillCalculator.Total(lines);

        // O zaman
        Assert.Equal(215.00m, total);
    }

    [Fact(DisplayName = "H4 AC1 · 850 TL'lik hesapta 500 TL ödemeden sonra kalan 350 TL olur")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC1"), Trait("Tur", "Birim")]
    public void Remaining_after_first_payment()
    {
        // Verilen
        var total = 850.00m;
        var payments = new[] { 500.00m };

        // Ne zaman
        var remaining = BillCalculator.Remaining(total, BillCalculator.Paid(payments));

        // O zaman
        Assert.Equal(350.00m, remaining);
    }

    [Fact(DisplayName = "H4 AC1 · 500 TL nakit ve 350 TL kartla kalan 0 TL olur")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC1"), Trait("Tur", "Birim")]
    public void Remaining_is_zero_after_full_payment()
    {
        // Verilen
        var total = 850.00m;
        var payments = new[] { 500.00m, 350.00m };

        // Ne zaman
        var remaining = BillCalculator.Remaining(total, BillCalculator.Paid(payments));

        // O zaman
        Assert.Equal(0.00m, remaining);
    }

    [Fact(DisplayName = "B4-M4 · Kuruşlar kaybolmaz: 0,10 + 0,20 tam olarak 0,30 eder")]
    [Trait("Kural", "B4-M4"), Trait("Tur", "Birim")]
    public void Paid_keeps_cents_exact()
    {
        // Verilen
        var payments = new[] { 0.10m, 0.20m };

        // Ne zaman
        var paid = BillCalculator.Paid(payments);

        // O zaman
        Assert.Equal(0.30m, paid);
    }

    // ---------- Ödeme kontrolü (kapı görevlisi) ----------

    [Fact(DisplayName = "H4 AC2 · Kalan 350 TL iken 400 TL ödeme reddedilir")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC2"), Trait("Tur", "Birim")]
    public void Payment_greater_than_remaining_is_rejected()
    {
        // Verilen
        var remaining = 350.00m;

        // Ne zaman
        var error = BillCalculator.CheckPayment(400.00m, remaining, BillStatus.Open);

        // O zaman
        Assert.Equal(ErrorCodes.AmountExceedsRemaining, error);
    }

    [Fact(DisplayName = "H4 AC1 · Sınır değer: kalan tutarın tamamı (350 TL) ödenebilir")]
    [Trait("Hikaye", "H4"), Trait("AC", "AC1"), Trait("Tur", "Birim")]
    public void Payment_equal_to_remaining_is_accepted()
    {
        // Verilen
        var remaining = 350.00m;

        // Ne zaman
        var error = BillCalculator.CheckPayment(350.00m, remaining, BillStatus.Open);

        // O zaman
        Assert.Null(error);
    }

    [Fact(DisplayName = "B1.3 · 0 TL ödeme geçersizdir")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void Zero_payment_is_invalid()
    {
        // Verilen
        var remaining = 350.00m;

        // Ne zaman
        var error = BillCalculator.CheckPayment(0.00m, remaining, BillStatus.Open);

        // O zaman
        Assert.Equal(ErrorCodes.ValidationFailed, error);
    }

    [Fact(DisplayName = "B1.3 · Eksi tutarlı ödeme geçersizdir")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void Negative_payment_is_invalid()
    {
        // Verilen
        var remaining = 350.00m;

        // Ne zaman
        var error = BillCalculator.CheckPayment(-50.00m, remaining, BillStatus.Open);

        // O zaman
        Assert.Equal(ErrorCodes.ValidationFailed, error);
    }

    [Fact(DisplayName = "B1.3 · 2'den fazla ondalıklı tutar (100,555 TL) geçersizdir")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void Payment_with_more_than_two_decimals_is_invalid()
    {
        // Verilen
        var remaining = 350.00m;

        // Ne zaman
        var error = BillCalculator.CheckPayment(100.555m, remaining, BillStatus.Open);

        // O zaman
        Assert.Equal(ErrorCodes.ValidationFailed, error);
    }

    [Fact(DisplayName = "B4-M5 · Kapanmış adisyona ödeme eklenmez")]
    [Trait("Kural", "B4-M5"), Trait("Tur", "Birim")]
    public void Payment_to_closed_bill_is_rejected()
    {
        // Verilen
        var remaining = 0.00m;

        // Ne zaman
        var error = BillCalculator.CheckPayment(50.00m, remaining, BillStatus.Closed);

        // O zaman
        Assert.Equal(ErrorCodes.BillClosed, error);
    }

    [Fact(DisplayName = "B4-M5 · Kalan 0 olunca adisyon kapanır")]
    [Trait("Kural", "B4-M5"), Trait("Tur", "Birim")]
    public void Bill_closes_when_remaining_is_zero()
    {
        // Verilen
        var remainingAfterPayment = 0.00m;

        // Ne zaman
        var shouldClose = BillCalculator.ShouldClose(remainingAfterPayment);

        // O zaman
        Assert.True(shouldClose);
    }

    [Fact(DisplayName = "B4-M5 · Kalan tutar varken adisyon açık kalır")]
    [Trait("Kural", "B4-M5"), Trait("Tur", "Birim")]
    public void Bill_stays_open_while_amount_remains()
    {
        // Verilen
        var remainingAfterPayment = 350.00m;

        // Ne zaman
        var shouldClose = BillCalculator.ShouldClose(remainingAfterPayment);

        // O zaman
        Assert.False(shouldClose);
    }
}