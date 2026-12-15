using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Orders;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Payments;

/// <summary>
/// Adisyonu Bill nesnesine (CONTRACT Bölüm 5.5) çevirir. Toplam, ödenen ve kalan her istekte hesaplanır (madde 2–4).
/// </summary>
public static class BillMapper
{
    public static async Task<BillDto?> LoadAsync(AppDbContext db, int billId, CancellationToken ct)
    {
        var bill = await db.Bills.AsNoTracking().Include(b => b.Table).FirstOrDefaultAsync(b => b.Id == billId, ct);
        if (bill is null)
            return null;

        // Adisyona yazılmış satırlar: BillId bu adisyon, sipariş onaylı, satır iptal edilmemiş (madde 2).
        var items = await db.OrderItems
            .AsNoTracking()
            .AsSplitQuery()
            .Include(i => i.Product)
            .Include(i => i.Order).ThenInclude(o => o.Bill).ThenInclude(b => b.Table)
            .Include(i => i.TransferredFrom).ThenInclude(t => t!.Bill).ThenInclude(b => b.Table)
            .Where(i => i.BillId == billId && i.Order.Status == OrderStatus.Approved && !i.IsCancelled)
            .OrderBy(i => i.Id)
            .ToListAsync(ct);

        // İptal edilen ödemeler de listede kalır; ödenen tutara yalnızca iptal edilmemişler girer (madde 3).
        var payments = await db.Payments
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.RecordedBy)
            .Include(p => p.CancelledBy)
            .Include(p => p.CancelApprovedBy)
            .Include(p => p.Items)
            .Where(p => p.BillId == billId)
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

        var activePayments = payments.Where(p => p.CancelledAt is null).ToList();
        var paidQuantities = activePayments
            .SelectMany(p => p.Items)
            .GroupBy(i => i.OrderItemId)
            .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));

        var pendingOrderIds = await db.Orders
            .Where(o => o.BillId == billId && o.Status == OrderStatus.PendingApproval)
            .OrderBy(o => o.CreatedAt)
            .Select(o => o.Id)
            .ToListAsync(ct);
        var pendingOrders = new List<OrderDto>();
        foreach (var orderId in pendingOrderIds)
            pendingOrders.Add((await OrderMapper.LoadAsync(db, orderId, ct))!);

        var total = BillCalculator.Total(items.Select(i => new BillLine(i.Order.Status, i.UnitPrice, i.Quantity, i.IsCancelled)));
        var paid = BillCalculator.Paid(activePayments.Select(p => p.Amount));

        return new BillDto(
            bill.Id,
            bill.Table.No,
            bill.Status,
            bill.OpenedAt,
            bill.ClosedAt,
            items.Select(i => new BillItemDto(
                i.Id,
                i.OrderId,
                i.Product.Name with { Tr = i.ProductNameTr },
                i.UnitPrice,
                i.Quantity,
                i.UnitPrice * i.Quantity,
                paidQuantities.GetValueOrDefault(i.Id),
                TransferredFromTableNo(i)))
                .ToList(),
            pendingOrders,
            payments.Select(ToDto).ToList(),
            total,
            paid,
            BillCalculator.Remaining(total, paid));
    }

    public static PaymentDto ToDto(Payment p) => new(
        p.Id,
        p.Method,
        p.Amount,
        p.RecordedAt,
        new StaffRefDto(p.RecordedBy.Id, p.RecordedBy.FullName),
        p.Items.OrderBy(i => i.OrderItemId).Select(i => new PaymentItemDto(i.OrderItemId, i.Quantity)).ToList(),
        p.CorrectedFromPaymentId,
        p.CancelledAt,
        p.CancelledBy is null ? null : new StaffRefDto(p.CancelledBy.Id, p.CancelledBy.FullName),
        p.CancelApprovedBy is null ? null : new StaffRefDto(p.CancelApprovedBy.Id, p.CancelApprovedBy.FullName),
        p.CancelReason);

    /// <summary>
    /// Satır başka masadan geldiyse kaynak masanın numarası: bölünerek aktarılan satır kaynak satırı gösterir,
    /// bütünüyle aktarılan satırın ise yalnızca adisyonu değişmiştir (madde 22).
    /// </summary>
    private static int? TransferredFromTableNo(OrderItem item) =>
        item.TransferredFrom is not null ? item.TransferredFrom.Bill.Table.No
        : item.BillId != item.Order.BillId ? item.Order.Bill.Table.No
        : (int?)null;
}
