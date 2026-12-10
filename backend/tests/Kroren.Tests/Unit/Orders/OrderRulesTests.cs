using Kroren.Api.Features.Orders;
using Kroren.Api.Shared.Contract;

namespace Kroren.Tests.Unit.Orders;

public class OrderRulesTests
{
    // ---------- Yeni sipariş sınırları (Bölüm 1.3) ----------

    [Fact(DisplayName = "B1.3 · Boş sepetle sipariş gönderilemez")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void Empty_cart_is_rejected()
    {
        // Verilen
        var quantities = Array.Empty<int>();

        // Ne zaman
        var error = OrderRules.CheckNewOrder(quantities, customerNote: null);

        // O zaman
        Assert.Equal(ErrorCodes.EmptyCart, error);
    }

    [Theory(DisplayName = "B1.3 · Sınır değer: 1 ve 20 adet kabul edilir")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    [InlineData(1)]
    [InlineData(20)]
    public void Quantity_at_limits_is_accepted(int quantity)
    {
        // Verilen
        var quantities = new[] { quantity };

        // Ne zaman
        var error = OrderRules.CheckNewOrder(quantities, customerNote: null);

        // O zaman
        Assert.Null(error);
    }

    [Theory(DisplayName = "B1.3 · Sınır dışı: 0 ve 21 adet geçersizdir")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    [InlineData(0)]
    [InlineData(21)]
    public void Quantity_outside_limits_is_invalid(int quantity)
    {
        // Verilen
        var quantities = new[] { quantity };

        // Ne zaman
        var error = OrderRules.CheckNewOrder(quantities, customerNote: null);

        // O zaman
        Assert.Equal(ErrorCodes.ValidationFailed, error);
    }

    [Fact(DisplayName = "B1.3 · Sınır değer: 30 satırlı sipariş kabul edilir")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void Thirty_lines_are_accepted()
    {
        // Verilen
        var quantities = Enumerable.Repeat(1, 30).ToArray();

        // Ne zaman
        var error = OrderRules.CheckNewOrder(quantities, customerNote: null);

        // O zaman
        Assert.Null(error);
    }

    [Fact(DisplayName = "B1.3 · Sınır dışı: 31 satırlı sipariş geçersizdir")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void Thirty_one_lines_are_invalid()
    {
        // Verilen
        var quantities = Enumerable.Repeat(1, 31).ToArray();

        // Ne zaman
        var error = OrderRules.CheckNewOrder(quantities, customerNote: null);

        // O zaman
        Assert.Equal(ErrorCodes.ValidationFailed, error);
    }

    [Fact(DisplayName = "B1.3 · Sınır değer: 200 karakterlik müşteri notu kabul edilir")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void Note_of_200_characters_is_accepted()
    {
        // Verilen
        var note = new string('a', 200);

        // Ne zaman
        var error = OrderRules.CheckNewOrder(new[] { 1 }, note);

        // O zaman
        Assert.Null(error);
    }

    [Fact(DisplayName = "B1.3 · Sınır dışı: 201 karakterlik müşteri notu geçersizdir")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void Note_of_201_characters_is_invalid()
    {
        // Verilen
        var note = new string('a', 201);

        // Ne zaman
        var error = OrderRules.CheckNewOrder(new[] { 1 }, note);

        // O zaman
        Assert.Equal(ErrorCodes.ValidationFailed, error);
    }

    // ---------- Düzeltme adetleri (Bölüm 4, madde 10) ----------

    [Theory(DisplayName = "B4-M10 · Düzeltmede 0 (satır iptali) ile 20 arası adet kabul edilir")]
    [Trait("Kural", "B4-M10"), Trait("Tur", "Birim")]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(20)]
    public void Edit_quantity_within_limits_is_accepted(int quantity)
    {
        // Verilen
        var quantities = new[] { quantity };

        // Ne zaman
        var error = OrderRules.CheckEditQuantities(quantities);

        // O zaman
        Assert.Null(error);
    }

    [Theory(DisplayName = "B4-M10 · Düzeltmede eksi adet ve 21 geçersizdir")]
    [Trait("Kural", "B4-M10"), Trait("Tur", "Birim")]
    [InlineData(-1)]
    [InlineData(21)]
    public void Edit_quantity_outside_limits_is_invalid(int quantity)
    {
        // Verilen
        var quantities = new[] { quantity };

        // Ne zaman
        var error = OrderRules.CheckEditQuantities(quantities);

        // O zaman
        Assert.Equal(ErrorCodes.ValidationFailed, error);
    }

    [Fact(DisplayName = "B4-M10 · Hiç satır içermeyen düzeltme geçersizdir")]
    [Trait("Kural", "B4-M10"), Trait("Tur", "Birim")]
    public void Edit_without_lines_is_invalid()
    {
        // Verilen
        var quantities = Array.Empty<int>();

        // Ne zaman
        var error = OrderRules.CheckEditQuantities(quantities);

        // O zaman
        Assert.Equal(ErrorCodes.ValidationFailed, error);
    }

    // ---------- Gerekçe (Bölüm 1.3) ----------

    [Theory(DisplayName = "B1.3 · Sınır değer: 3 ve 200 karakterlik gerekçe kabul edilir")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    [InlineData(3)]
    [InlineData(200)]
    public void Reason_at_limits_is_accepted(int length)
    {
        // Verilen
        var reason = new string('a', length);

        // Ne zaman
        var error = OrderRules.CheckReason(reason);

        // O zaman
        Assert.Null(error);
    }

    [Theory(DisplayName = "B1.3 · Gerekçe boş, çok kısa, çok uzun ya da yalnızca boşluksa geçersizdir")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ab")]
    [InlineData("   ab   ")]
    public void Missing_or_short_reason_is_invalid(string? reason)
    {
        // Ne zaman
        var error = OrderRules.CheckReason(reason);

        // O zaman
        Assert.Equal(ErrorCodes.ValidationFailed, error);
    }

    [Fact(DisplayName = "B1.3 · Sınır dışı: 201 karakterlik gerekçe geçersizdir")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void Reason_of_201_characters_is_invalid()
    {
        // Verilen
        var reason = new string('a', 201);

        // Ne zaman
        var error = OrderRules.CheckReason(reason);

        // O zaman
        Assert.Equal(ErrorCodes.ValidationFailed, error);
    }

    // ---------- Durum geçişleri (Bölüm 2.2) ----------

    [Fact(DisplayName = "H3 AC1 · Onay bekleyen sipariş onaylanabilir ve reddedilebilir")]
    [Trait("Hikaye", "H3"), Trait("AC", "AC1"), Trait("Tur", "Birim")]
    public void Pending_order_can_be_approved_and_rejected()
    {
        // Verilen
        var status = OrderStatus.PendingApproval;

        // Ne zaman ve O zaman
        Assert.Null(OrderRules.CanApprove(status));
        Assert.Null(OrderRules.CanReject(status));
    }

    [Theory(DisplayName = "H3 AC2 · Onay bekleyen dışındaki sipariş onaylanamaz ve reddedilemez")]
    [Trait("Hikaye", "H3"), Trait("AC", "AC2"), Trait("Tur", "Birim")]
    [InlineData(OrderStatus.Approved)]
    [InlineData(OrderStatus.Rejected)]
    [InlineData(OrderStatus.Cancelled)]
    public void Non_pending_order_cannot_be_approved_or_rejected(OrderStatus status)
    {
        // Ne zaman ve O zaman
        Assert.Equal(ErrorCodes.OrderNotPending, OrderRules.CanApprove(status));
        Assert.Equal(ErrorCodes.OrderNotPending, OrderRules.CanReject(status));
    }

    [Theory(DisplayName = "B4-M10 · Onay bekleyen ve onaylanmış sipariş düzeltilebilir")]
    [Trait("Kural", "B4-M10"), Trait("Tur", "Birim")]
    [InlineData(OrderStatus.PendingApproval)]
    [InlineData(OrderStatus.Approved)]
    public void Pending_or_approved_order_can_be_edited(OrderStatus status)
    {
        // Ne zaman
        var error = OrderRules.CanEdit(status);

        // O zaman
        Assert.Null(error);
    }

    [Theory(DisplayName = "B4-M10 · Reddedilmiş ve iptal edilmiş sipariş düzeltilemez")]
    [Trait("Kural", "B4-M10"), Trait("Tur", "Birim")]
    [InlineData(OrderStatus.Rejected)]
    [InlineData(OrderStatus.Cancelled)]
    public void Rejected_or_cancelled_order_cannot_be_edited(OrderStatus status)
    {
        // Ne zaman
        var error = OrderRules.CanEdit(status);

        // O zaman
        Assert.Equal(ErrorCodes.OrderNotEditable, error);
    }

    [Fact(DisplayName = "B2.2 · Onaylanmış sipariş iptal edilebilir")]
    [Trait("Kural", "B2.2"), Trait("Tur", "Birim")]
    public void Approved_order_can_be_cancelled()
    {
        // Ne zaman
        var error = OrderRules.CanCancel(OrderStatus.Approved);

        // O zaman
        Assert.Null(error);
    }

    [Theory(DisplayName = "B2.2 · Onaylanmamış, reddedilmiş ya da zaten iptal edilmiş sipariş iptal edilemez")]
    [Trait("Kural", "B2.2"), Trait("Tur", "Birim")]
    [InlineData(OrderStatus.PendingApproval)]
    [InlineData(OrderStatus.Rejected)]
    [InlineData(OrderStatus.Cancelled)]
    public void Only_approved_order_can_be_cancelled(OrderStatus status)
    {
        // Ne zaman
        var error = OrderRules.CanCancel(status);

        // O zaman
        Assert.Equal(ErrorCodes.OrderNotEditable, error);
    }
}