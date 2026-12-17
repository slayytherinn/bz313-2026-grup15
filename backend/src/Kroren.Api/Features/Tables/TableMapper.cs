using Kroren.Api.Data;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Tables;

/// <summary>Table nesnesi (CONTRACT Bölüm 5.5): GET /api/tables öğesi ve TableStatusChanged olayının yükü.</summary>
public sealed record TableDto(
    int Id, int No, TableStatus Status, int? OpenBillId, decimal Total, decimal Remaining, bool HasOpenWaiterCall,
    bool IsActive);

/// <summary>
/// Masaların durumunu hesaplar; durum saklanmaz (Bölüm 2, TableStatus). Açık adisyon yoksa Empty; onay bekleyen
/// sipariş varsa HasPendingOrder; yoksa Occupied. Toplam ve kalan adisyondaki gibi hesaplanır (Bölüm 4, madde 2–4).
/// </summary>
public static class TableMapper
{
    public static async Task<List<TableDto>> LoadAsync(AppDbContext db, bool includeInactive, CancellationToken ct, int? tableId = null)
    {
        var tables = await db.DiningTables.AsNoTracking()
            .Where(t => includeInactive || t.IsActive)
            .Where(t => tableId == null || t.Id == tableId)
            .OrderBy(t => t.No)
            .Select(t => new { t.Id, t.No, t.IsActive })
            .ToListAsync(ct);
        var tableIds = tables.Select(t => t.Id).ToList();

        var openBills = await db.Bills.AsNoTracking()
            .Where(b => b.Status == BillStatus.Open && tableIds.Contains(b.TableId))
            .Select(b => new { b.Id, b.TableId })
            .ToDictionaryAsync(b => b.TableId, b => b.Id, ct);
        var billIds = openBills.Values.ToList();

        // Toplam: adisyona yazılmış, onaylı siparişlerin iptal edilmemiş satırları (madde 2).
        var totals = await db.OrderItems.AsNoTracking()
            .Where(i => billIds.Contains(i.BillId) && i.Order.Status == OrderStatus.Approved && !i.IsCancelled)
            .GroupBy(i => i.BillId)
            .Select(g => new { BillId = g.Key, Total = g.Sum(i => i.UnitPrice * i.Quantity) })
            .ToDictionaryAsync(x => x.BillId, x => x.Total, ct);

        // Ödenen: iptal edilmemiş ödemeler (madde 3).
        var paid = await db.Payments.AsNoTracking()
            .Where(p => billIds.Contains(p.BillId) && p.CancelledAt == null)
            .GroupBy(p => p.BillId)
            .Select(g => new { BillId = g.Key, Paid = g.Sum(p => p.Amount) })
            .ToDictionaryAsync(x => x.BillId, x => x.Paid, ct);

        var pendingBills = (await db.Orders.AsNoTracking()
            .Where(o => billIds.Contains(o.BillId) && o.Status == OrderStatus.PendingApproval)
            .Select(o => o.BillId)
            .Distinct()
            .ToListAsync(ct)).ToHashSet();

        var calledTables = (await db.WaiterCalls.AsNoTracking()
            .Where(c => tableIds.Contains(c.TableId) && c.Status == WaiterCallStatus.Open)
            .Select(c => c.TableId)
            .Distinct()
            .ToListAsync(ct)).ToHashSet();

        return tables.Select(t =>
        {
            if (!openBills.TryGetValue(t.Id, out var billId))
                return new TableDto(t.Id, t.No, TableStatus.Empty, null, 0.00m, 0.00m, calledTables.Contains(t.Id), t.IsActive);

            var total = totals.GetValueOrDefault(billId);
            var remaining = total - paid.GetValueOrDefault(billId);
            var status = pendingBills.Contains(billId) ? TableStatus.HasPendingOrder : TableStatus.Occupied;
            return new TableDto(t.Id, t.No, status, billId, total, remaining, calledTables.Contains(t.Id), t.IsActive);
        }).ToList();
    }
}
