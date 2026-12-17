using System.Security.Claims;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Features.Orders;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Kroren.Api.Features.Tables;

namespace Kroren.Api.Features.Payments;

/// <summary>POST /api/bills/{id}/transfer isteği: seçilen satırlar ya da bütün satırlar (CONTRACT Bölüm 5.3).</summary>
public record TransferRequest(int? TargetTableId, IReadOnlyList<TransferLine>? Items, bool? AllItems);

public record TransferResponse(BillDto SourceBill, BillDto TargetBill);

/// <summary>
/// Masa aktarma (H17). CONTRACT Bölüm 4, madde 20–27.
/// </summary>
public static class TransferEndpoint
{
    public static async Task<IResult> HandleAsync(
        int id,
        TransferRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider time,
        IRestaurantNotifier notifier,
        ILoggerFactory loggers,
        CancellationToken ct)
    {
        // 1) İstek biçimi: hedef masa zorunlu; "items" ile "allItems" birlikte ya da hiç gönderilmez.
        var allItems = request.AllItems == true;
        if (request.TargetTableId is not { } targetTableId)
            return Invalid("Hedef masa zorunludur.");
        if (allItems == (request.Items is not null))
            return Invalid("Ya aktarılacak satırları (items) ya da bütün satırları (allItems) gönderin.");
        if (request.Items is { } requested
            && (requested.Count == 0
                || requested.Any(l => l.Quantity < 1)
                || requested.Select(l => l.OrderItemId).Distinct().Count() != requested.Count))
            return Invalid("Her satır bir kez seçilmeli ve aktarılan adet en az 1 olmalı.");

        var sourceTableId = await db.Bills.Where(b => b.Id == id).Select(b => (int?)b.TableId).FirstOrDefaultAsync(ct);
        if (sourceTableId is null)
            return ApiProblems.Create(404, ErrorCodes.NotFound, "Adisyon bulunamadı.");
        if (sourceTableId == targetTableId)
            return Invalid("Kaynak ve hedef aynı masa olamaz.");

        var staffId = int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var now = time.GetUtcNow();

        // 2) Tek işlem (madde 25). İki masa her zaman küçük numaralı önce kilitlenir: aynı anda
        //    3→5 ve 5→3 aktarması gelirse birbirini beklemeleri kilitlenmeye (deadlock) dönüşmez.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var tables = await db.DiningTables
            .FromSql($"SELECT * FROM dining_tables WHERE id IN ({sourceTableId.Value}, {targetTableId}) ORDER BY id FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(ct);
        var sourceTable = tables.Single(t => t.Id == sourceTableId.Value);
        var targetTable = tables.SingleOrDefault(t => t.Id == targetTableId);
        if (targetTable is null)
            return ApiProblems.Create(404, ErrorCodes.NotFound, "Hedef masa bulunamadı.");
        if (!targetTable.IsActive)
            return ApiProblems.Create(409, ErrorCodes.TableInactive, "Hedef masa pasif.");

        var source = await db.Bills.FromSql($"SELECT * FROM bills WHERE id = {id} FOR UPDATE").FirstAsync(ct);
        if (source.Status == BillStatus.Closed)
            return ApiProblems.Create(409, ErrorCodes.BillClosed, "Adisyon kapanmış.");
        if (await db.Orders.AnyAsync(o => o.BillId == id && o.Status == OrderStatus.PendingApproval, ct))
            return ApiProblems.Create(409, ErrorCodes.BillHasPendingOrders,
                "Onay bekleyen sipariş var; önce onaylayın ya da reddedin.");
        if (await db.Payments.AnyAsync(p => p.BillId == id && p.CancelledAt == null, ct))
            return ApiProblems.Create(409, ErrorCodes.BillHasPayments, "Ödeme alınmış adisyonun ürünleri aktarılamaz.");

        // 3) Kaynaktaki satırlar (fiş için çıkarılan malzemeler ve paket içeriğiyle birlikte).
        var sourceItems = await db.OrderItems
            .AsSplitQuery()
            .Include(i => i.Order)
            .Include(i => i.Product).ThenInclude(p => p.BundleItems).ThenInclude(b => b.Product)
            .Include(i => i.RemovedIngredients).ThenInclude(r => r.Ingredient)
            .Where(i => i.BillId == id)
            .ToListAsync(ct);
        var transferable = sourceItems.Where(i => i.Order.Status == OrderStatus.Approved && !i.IsCancelled).ToList();

        List<TransferLine> lines;
        if (allItems)
        {
            lines = transferable.Select(i => new TransferLine(i.Id, i.Quantity)).ToList();
            if (lines.Count == 0)
                return Invalid("Adisyonda aktarılacak ürün yok.");
        }
        else
        {
            lines = request.Items!.ToList();
            var requestedIds = lines.Select(l => l.OrderItemId).ToList();
            var candidates = await db.OrderItems
                .Where(i => requestedIds.Contains(i.Id))
                .Select(i => new TransferableItem(i.Id, i.BillId, i.Order.Status, i.IsCancelled, i.Quantity))
                .ToDictionaryAsync(i => i.OrderItemId, ct);

            var problems = TransferRules.FindProblems(id, lines, candidates);
            if (problems.Count > 0)
                return ApiProblems.Create(409, ErrorCodes.OrderItemNotTransferable, "Seçilen satırlardan bazıları aktarılamaz.",
                    problems.Select(p => new { orderItemId = p.OrderItemId, reason = p.Reason }).ToList());
        }

        // 4) Hedef masanın açık adisyonu yoksa açılır (madde 23).
        var target = await db.Bills
            .FromSql($"SELECT * FROM bills WHERE table_id = {targetTableId} AND status = 'Open' FOR UPDATE")
            .FirstOrDefaultAsync(ct);
        if (target is null)
        {
            target = new Bill { TableId = targetTableId, OpenedAt = now };
            db.Bills.Add(target);
        }

        // 5) Satırların taşınması: tamamı aktarılıyorsa yalnızca adisyonu değişir, değilse satır bölünür (madde 22).
        var moved = new List<(OrderItem Item, int Quantity)>();
        foreach (var line in lines)
        {
            var item = transferable.Single(i => i.Id == line.OrderItemId);
            if (TransferRules.MovesWholeLine(line.Quantity, item.Quantity))
            {
                item.Bill = target;
            }
            else
            {
                item.Quantity -= line.Quantity;
                var split = new OrderItem
                {
                    OrderId = item.OrderId,
                    Bill = target,
                    ProductId = item.ProductId,
                    ProductNameTr = item.ProductNameTr,
                    UnitPrice = item.UnitPrice,
                    Quantity = line.Quantity,
                    TransferredFromItemId = item.Id,
                };
                foreach (var removed in item.RemovedIngredients)
                    split.RemovedIngredients.Add(new OrderItemRemovedIngredient { IngredientId = removed.IngredientId });
                db.OrderItems.Add(split);
            }
            moved.Add((item, line.Quantity));
        }

        // 6) Kaynakta satır kalmadıysa adisyon kapanır, masanın oturumları biter (madde 24, 19).
        var sourceIsEmpty = transferable.All(i => i.Bill == target);
        if (sourceIsEmpty)
        {
            source.Status = BillStatus.Closed;
            source.ClosedAt = now;
            await db.TableSessions
                .Where(s => s.TableId == source.TableId && s.RevokedAt == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.RevokedAt, now)
                    .SetProperty(x => x.RevokeReason, SessionEndReason.ItemsTransferred), ct);
        }

        // 7) Değişiklik kaydı ve "Transfer" fiş işi (madde 26). Fiş kendi numarasını taşıdığı için numara alındıktan sonra yazılır.
        var printJob = new PrintJob { Type = PrintJobType.Transfer, Payload = PrintJobPayloads.ToJson(new { }), CreatedAt = now };
        db.PrintJobs.Add(printJob);
        await db.SaveChangesAsync(ct);

        db.AuditLogs.Add(new AuditLog
        {
            At = now,
            StaffId = staffId,
            EntityType = nameof(Bill),
            EntityId = id,
            Action = AuditAction.ItemsTransferred,
            NewValue = JsonSerializer.SerializeToDocument(new
            {
                fromTableNo = sourceTable.No,
                toTableNo = targetTable.No,
                targetBillId = target.Id,
                lines = moved.Select(m => new { orderItemId = m.Item.Id, name = m.Item.ProductNameTr, quantity = m.Quantity }),
                amount = moved.Sum(m => m.Item.UnitPrice * m.Quantity),
            }, JsonSerializerOptions.Web),
        });

        var printPayload = PrintJobPayloads.Transfer(printJob.Id, sourceTable.No, targetTable.No, now, moved);
        printJob.Payload = PrintJobPayloads.ToJson(printPayload);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        // 8) Olaylar kayıttan sonra; iki masa için TableStatusChanged (madde 26).
        try
        {
            await notifier.PrintJobCreatedAsync(printPayload, ct);
            if (sourceIsEmpty)
                await notifier.SessionEndedAsync(source.TableId,
                    new SessionEndedPayload(sourceTable.No, SessionEndReason.ItemsTransferred), ct);
        }
        catch (Exception ex)
        {
            loggers.CreateLogger("Kroren.Payments").LogWarning(ex, "Aktarma (adisyon {BillId}) için olay gönderilemedi.", id);
        }
        await TableEvents.PublishAsync(db, notifier, loggers, [sourceTable.Id, targetTable!.Id], ct);

        return Results.Ok(new TransferResponse(
            (await BillMapper.LoadAsync(db, id, ct))!,
            (await BillMapper.LoadAsync(db, target.Id, ct))!));
    }

    private static IResult Invalid(string title) =>
        ApiProblems.Create(400, ErrorCodes.ValidationFailed, title);
}
