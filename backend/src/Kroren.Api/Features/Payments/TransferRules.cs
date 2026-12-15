using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Payments;

/// <summary>Aktarılmak istenen satır ve adedi.</summary>
public record TransferLine(int OrderItemId, int Quantity);

/// <summary>Aktarma kararı için gereken satır bilgisi.</summary>
public record TransferableItem(int OrderItemId, int BillId, OrderStatus OrderStatus, bool IsCancelled, int Quantity);

/// <summary>Aktarılamayan satır ve nedeni (ORDER_ITEM_NOT_TRANSFERABLE ayrıntısı).</summary>
public record TransferProblem(int OrderItemId, string Reason);

/// <summary>
/// Masa aktarma kuralları (CONTRACT Bölüm 4, madde 20 ve 22). Veritabanına dokunmaz.
/// </summary>
public static class TransferRules
{
    public const string NotApproved = "NotApproved";
    public const string Cancelled = "Cancelled";
    public const string NotInBill = "NotInBill";
    public const string QuantityTooLarge = "QuantityTooLarge";

    /// <summary>Seçilen satırlardan aktarılamayanları nedenleriyle döner; hepsi aktarılabiliyorsa liste boştur.</summary>
    public static IReadOnlyList<TransferProblem> FindProblems(
        int sourceBillId, IEnumerable<TransferLine> lines, IReadOnlyDictionary<int, TransferableItem> items)
    {
        var problems = new List<TransferProblem>();
        foreach (var line in lines)
        {
            if (!items.TryGetValue(line.OrderItemId, out var item) || item.BillId != sourceBillId)
                problems.Add(new TransferProblem(line.OrderItemId, NotInBill));
            else if (item.OrderStatus != OrderStatus.Approved)
                problems.Add(new TransferProblem(line.OrderItemId, NotApproved));
            else if (item.IsCancelled)
                problems.Add(new TransferProblem(line.OrderItemId, Cancelled));
            else if (line.Quantity > item.Quantity)
                problems.Add(new TransferProblem(line.OrderItemId, QuantityTooLarge));
        }
        return problems;
    }

    /// <summary>Satırın tamamı aktarılıyorsa yalnızca BillId değişir; değilse satır ikiye bölünür (madde 22).</summary>
    public static bool MovesWholeLine(int transferQuantity, int lineQuantity) => transferQuantity == lineQuantity;
}
