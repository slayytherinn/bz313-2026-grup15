using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Payments;

/// <summary>Ürün seçerek ödeme kararı için gereken satır bilgisi.</summary>
public record PayableItem(
    int OrderItemId, int BillId, OrderStatus OrderStatus, bool IsCancelled, int Quantity, int PaidQuantity, decimal UnitPrice);

/// <summary>Ürün seçilerek ödenemeyen satır ve nedeni (ORDER_ITEM_NOT_PAYABLE ayrıntısı).</summary>
public record PaymentItemProblem(int OrderItemId, string Reason);

/// <summary>
/// Ürün bazlı ödeme kuralları (CONTRACT Bölüm 4, madde 40–41). Veritabanına dokunmaz.
/// </summary>
public static class PaymentItemRules
{
    public const string NotApproved = "NotApproved";
    public const string Cancelled = "Cancelled";
    public const string NotInBill = "NotInBill";
    public const string QuantityTooLarge = "QuantityTooLarge";

    /// <summary>
    /// Ödenemeyen satırları nedenleriyle döner. Bir satırın aynı adedi iki kez ödenemez:
    /// seçilen adet, satırın adedinden daha önce ödenmiş adet çıkarılarak bulunan değeri aşamaz (madde 41).
    /// </summary>
    public static IReadOnlyList<PaymentItemProblem> FindProblems(
        int billId, IEnumerable<PaymentItemDto> lines, IReadOnlyDictionary<int, PayableItem> items)
    {
        var problems = new List<PaymentItemProblem>();
        foreach (var line in lines)
        {
            if (!items.TryGetValue(line.OrderItemId, out var item) || item.BillId != billId)
                problems.Add(new PaymentItemProblem(line.OrderItemId, NotInBill));
            else if (item.OrderStatus != OrderStatus.Approved)
                problems.Add(new PaymentItemProblem(line.OrderItemId, NotApproved));
            else if (item.IsCancelled)
                problems.Add(new PaymentItemProblem(line.OrderItemId, Cancelled));
            else if (line.Quantity > item.Quantity - item.PaidQuantity)
                problems.Add(new PaymentItemProblem(line.OrderItemId, QuantityTooLarge));
        }
        return problems;
    }

    /// <summary>Tutarı satırlara yazılmış fiyatlardan hesaplar; ön yüzün gönderdiği tutar kullanılmaz (madde 40).</summary>
    public static decimal Amount(IEnumerable<PaymentItemDto> lines, IReadOnlyDictionary<int, PayableItem> items) =>
        lines.Sum(line => items[line.OrderItemId].UnitPrice * line.Quantity);
}
