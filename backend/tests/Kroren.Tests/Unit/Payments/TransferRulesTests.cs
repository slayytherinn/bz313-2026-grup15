using Kroren.Api.Features.Payments;
using Kroren.Api.Shared.Contract;

namespace Kroren.Tests.Unit.Payments;

public class TransferRulesTests
{
    private const int SourceBillId = 10;

    private static readonly Dictionary<int, TransferableItem> Items = new()
    {
        [1] = new TransferableItem(1, SourceBillId, OrderStatus.Approved, IsCancelled: false, Quantity: 2),
        [2] = new TransferableItem(2, SourceBillId, OrderStatus.PendingApproval, IsCancelled: false, Quantity: 1),
        [3] = new TransferableItem(3, SourceBillId, OrderStatus.Approved, IsCancelled: true, Quantity: 1),
        [4] = new TransferableItem(4, 99, OrderStatus.Approved, IsCancelled: false, Quantity: 1),
    };

    [Theory(DisplayName = "B4-M20 · Yalnızca kaynak adisyondaki onaylı, iptal edilmemiş satırlar adedi kadar aktarılabilir")]
    [Trait("Hikaye", "H17"), Trait("Kural", "B4-M20"), Trait("Tur", "Birim")]
    [InlineData(1, 2, null)]                               // satırın tamamı
    [InlineData(1, 1, null)]                               // satırın bir kısmı
    [InlineData(1, 3, TransferRules.QuantityTooLarge)]     // adetten fazla
    [InlineData(2, 1, TransferRules.NotApproved)]          // onay bekleyen siparişin satırı
    [InlineData(3, 1, TransferRules.Cancelled)]            // iptal edilmiş satır
    [InlineData(4, 1, TransferRules.NotInBill)]            // başka adisyonun satırı
    [InlineData(5, 1, TransferRules.NotInBill)]            // olmayan satır
    public void FindProblems_ReturnsReason(int orderItemId, int quantity, string? expectedReason)
    {
        // Verilen / Ne zaman
        var problems = TransferRules.FindProblems(SourceBillId, [new TransferLine(orderItemId, quantity)], Items);

        // O zaman
        if (expectedReason is null)
            Assert.Empty(problems);
        else
            Assert.Equal(new TransferProblem(orderItemId, expectedReason), Assert.Single(problems));
    }

    [Theory(DisplayName = "B4-M22 · Satırın tamamı aktarılırsa satır bölünmez, bir kısmı aktarılırsa bölünür")]
    [Trait("Hikaye", "H17"), Trait("Kural", "B4-M22"), Trait("Tur", "Birim")]
    [InlineData(2, 2, true)]
    [InlineData(1, 2, false)]
    public void MovesWholeLine(int transferQuantity, int lineQuantity, bool expected)
    {
        Assert.Equal(expected, TransferRules.MovesWholeLine(transferQuantity, lineQuantity));
    }
}
