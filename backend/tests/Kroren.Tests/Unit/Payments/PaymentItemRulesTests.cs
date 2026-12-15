using Kroren.Api.Features.Payments;
using Kroren.Api.Shared.Contract;

namespace Kroren.Tests.Unit.Payments;

public class PaymentItemRulesTests
{
    private const int BillId = 10;

    // 1: 2 Mercimek (90), 1'i ödenmiş · 2: 1 Ayran (35) · 3: onay bekleyen · 4: iptal edilmiş · 5: başka adisyon
    private static readonly Dictionary<int, PayableItem> Items = new()
    {
        [1] = new PayableItem(1, BillId, OrderStatus.Approved, IsCancelled: false, Quantity: 2, PaidQuantity: 1, UnitPrice: 90.00m),
        [2] = new PayableItem(2, BillId, OrderStatus.Approved, IsCancelled: false, Quantity: 1, PaidQuantity: 0, UnitPrice: 35.00m),
        [3] = new PayableItem(3, BillId, OrderStatus.PendingApproval, IsCancelled: false, Quantity: 1, PaidQuantity: 0, UnitPrice: 35.00m),
        [4] = new PayableItem(4, BillId, OrderStatus.Approved, IsCancelled: true, Quantity: 1, PaidQuantity: 0, UnitPrice: 35.00m),
        [5] = new PayableItem(5, 99, OrderStatus.Approved, IsCancelled: false, Quantity: 1, PaidQuantity: 0, UnitPrice: 35.00m),
    };

    [Theory(DisplayName = "B4-M41 · Yalnızca bu adisyonun onaylı, iptal edilmemiş satırlarının ödenmemiş adedi ödenebilir")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M41"), Trait("Tur", "Birim")]
    [InlineData(1, 1, null)]                                   // 2'den 1'i ödenmiş, kalan 1 ödenebilir
    [InlineData(1, 2, PaymentItemRules.QuantityTooLarge)]      // ödenmiş adedi yeniden ödeme
    [InlineData(2, 1, null)]
    [InlineData(3, 1, PaymentItemRules.NotApproved)]
    [InlineData(4, 1, PaymentItemRules.Cancelled)]
    [InlineData(5, 1, PaymentItemRules.NotInBill)]
    [InlineData(6, 1, PaymentItemRules.NotInBill)]             // olmayan satır
    public void FindProblems_ReturnsReason(int orderItemId, int quantity, string? expectedReason)
    {
        // Verilen / Ne zaman
        var problems = PaymentItemRules.FindProblems(BillId, [new PaymentItemDto(orderItemId, quantity)], Items);

        // O zaman
        if (expectedReason is null)
            Assert.Empty(problems);
        else
            Assert.Equal(new PaymentItemProblem(orderItemId, expectedReason), Assert.Single(problems));
    }

    [Fact(DisplayName = "B4-M40 · Ürün bazlı ödemenin tutarı satırlara yazılmış fiyatlardan hesaplanır: 1 Mercimek + 1 Ayran = 125,00")]
    [Trait("Hikaye", "H4"), Trait("Kural", "B4-M40"), Trait("Tur", "Birim")]
    public void Amount_UsesLinePrices()
    {
        var amount = PaymentItemRules.Amount([new PaymentItemDto(1, 1), new PaymentItemDto(2, 1)], Items);

        Assert.Equal(125.00m, amount);
    }
}
