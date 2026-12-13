using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Orders;

/// <summary>
/// Siparişi veritabanından okuyup Order nesnesine (CONTRACT Bölüm 5.5) çevirir.
/// Müşteri ve kasa uç noktaları aynı biçimi kullanır.
/// </summary>
public static class OrderMapper
{
    public static async Task<OrderDto?> LoadAsync(AppDbContext db, int orderId, CancellationToken ct)
    {
        var order = await db.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.Bill).ThenInclude(b => b.Table)
            .Include(o => o.DecidedBy)
            .Include(o => o.CancelledBy)
            .Include(o => o.Items).ThenInclude(i => i.Product)
            .Include(o => o.Items).ThenInclude(i => i.RemovedIngredients).ThenInclude(r => r.Ingredient)
            .FirstOrDefaultAsync(o => o.Id == orderId, ct);

        if (order is null)
            return null;

        // printStatus: siparişin son fiş işinin durumu; onaylanmadıysa fiş işi yoktur ve null döner.
        var printStatus = await db.PrintJobs
            .Where(p => p.OrderId == orderId)
            .OrderByDescending(p => p.Id)
            .Select(p => (PrintJobStatus?)p.Status)
            .FirstOrDefaultAsync(ct);

        return ToDto(order, printStatus);
    }

    public static OrderDto ToDto(Order order, PrintJobStatus? printStatus)
    {
        var items = order.Items
            .OrderBy(i => i.Id)
            .Select(i => new OrderItemDto(
                i.Id,
                i.ProductId,
                // Türkçe ad sipariş anındaki addır (madde 6); diğer diller üründen gelir.
                i.Product.Name with { Tr = i.ProductNameTr },
                i.BillId,
                i.UnitPrice,
                i.Quantity,
                i.UnitPrice * i.Quantity,
                i.IsCancelled,
                i.RemovedIngredients
                    .OrderBy(r => r.IngredientId)
                    .Select(r => new IngredientRefDto(r.IngredientId, r.Ingredient.Name))
                    .ToList()))
            .ToList();

        return new OrderDto(
            order.Id,
            order.Bill.Table.No,
            order.BillId,
            order.Status,
            order.CreatedAt,
            order.DecidedAt,
            StaffRef(order.DecidedBy),
            order.RejectReason,
            order.CancelledAt,
            StaffRef(order.CancelledBy),
            order.CustomerNote,
            printStatus,
            items,
            items.Where(i => !i.IsCancelled).Sum(i => i.LineTotal));
    }

    private static StaffRefDto? StaffRef(Staff? staff) =>
        staff is null ? null : new StaffRefDto(staff.Id, staff.FullName);
}
