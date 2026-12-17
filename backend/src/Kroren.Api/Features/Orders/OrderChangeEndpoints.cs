using System.Security.Claims;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Features.Payments;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Kroren.Api.Features.Tables;

namespace Kroren.Api.Features.Orders;

/// <summary>PUT /api/orders/{id}/items isteği: değişen satırlar ve yeni adetleri (0 = satır iptali) ile neden.</summary>
public record EditOrderRequest(IReadOnlyList<EditOrderLine>? Items, string? Reason);

public record EditOrderLine(int OrderItemId, int Quantity);

/// <summary>POST /api/orders/{id}/cancel isteği.</summary>
public record CancelOrderRequest(string? Reason);

/// <summary>
/// Sipariş düzeltme ve iptali. CONTRACT Bölüm 4 (madde 10, 33–35), Bölüm 5.3, Bölüm 8.1.
/// </summary>
public static class OrderChangeEndpoints
{
    /// <summary>
    /// PUT /api/orders/{id}/items — satır adetlerini düzeltir. Adet 0, satır iptalidir: veritabanında adet değişmez,
    /// IsCancelled = true olur (madde 10). Onaylanmış siparişte değişiklik kaydı ve "Update" fişi üretir.
    /// </summary>
    public static async Task<IResult> EditAsync(
        int id, EditOrderRequest request, ClaimsPrincipal user, AppDbContext db, TimeProvider time,
        IRestaurantNotifier notifier, ILoggerFactory loggers, CancellationToken ct)
    {
        if (OrderRules.CheckReason(request.Reason) is not null)
            return Invalid("Düzeltme nedeni 3–200 karakter olmalı.");
        var lines = request.Items ?? [];
        if (OrderRules.CheckEditQuantities(lines.Select(l => l.Quantity).ToList()) is not null
            || lines.Select(l => l.OrderItemId).Distinct().Count() != lines.Count)
            return Invalid("En az bir satır seçin; her satır bir kez seçilmeli ve adet 0–20 olmalı (0 = iptal).");

        var reason = request.Reason!.Trim();
        var status = await db.Orders.Where(o => o.Id == id).Select(o => (OrderStatus?)o.Status).FirstOrDefaultAsync(ct);
        if (status is null)
            return NotFound();
        if (OrderRules.CanEdit(status.Value) is not null)
            return NotEditable();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await LockAndLoadAsync(db, id, ct);

        // Kilitten sonra durum yeniden denetlenir: bu arada iptal ya da ret edilmiş olabilir.
        if (OrderRules.CanEdit(order.Status) is not null)
            return NotEditable();

        var changes = new List<(OrderItem Item, int Quantity, int PreviousQuantity)>();
        foreach (var line in lines)
        {
            var item = order.Items.SingleOrDefault(i => i.Id == line.OrderItemId);
            if (item is null)
                return Invalid($"{line.OrderItemId} numaralı satır bu siparişte değil.");
            if (item.IsCancelled)
                return Invalid($"{item.ProductNameTr} satırı zaten iptal edilmiş.");
            if (line.Quantity != item.Quantity)
                changes.Add((item, line.Quantity, item.Quantity));
        }

        if (changes.Count == 0)
            return Results.Ok(await OrderMapper.LoadAsync(db, id, ct));

        if (order.Items.Where(i => !i.IsCancelled).All(i => changes.Any(c => c.Item == i && c.Quantity == 0)))
            return Invalid(order.Status == OrderStatus.Approved
                ? "Bütün satırları iptal etmek için siparişi iptal edin."
                : "Bütün satırları iptal etmek için siparişi reddedin.");

        var amountChange = 0m;
        foreach (var (item, quantity, previous) in changes)
        {
            // Satır iptalinde adet değişmez, IsCancelled işaretlenir (madde 10).
            if (quantity == 0)
                item.IsCancelled = true;
            else
                item.Quantity = quantity;
            amountChange += (quantity - previous) * item.UnitPrice;
        }

        var affectedBillIds = changes.Select(c => c.Item.BillId).Append(order.BillId).Distinct().ToList();
        if (order.Status == OrderStatus.Approved && await BelowPaidAsync(db, affectedBillIds, ct))
            return TotalBelowPaid();

        var now = time.GetUtcNow();
        var staffId = StaffId(user);
        object? printPayload = null;

        if (order.Status == OrderStatus.Approved)
        {
            db.AuditLogs.Add(new AuditLog
            {
                At = now,
                StaffId = staffId,
                EntityType = nameof(Order),
                EntityId = id,
                Action = AuditAction.OrderItemsChanged,
                OldValue = Json(new { items = changes.Select(c => new { orderItemId = c.Item.Id, name = c.Item.ProductNameTr, quantity = c.PreviousQuantity }) }),
                NewValue = Json(new { items = changes.Select(c => new { orderItemId = c.Item.Id, name = c.Item.ProductNameTr, quantity = c.Quantity }), amountChange }),
                Note = reason,
            });
            printPayload = await AddPrintJobAsync(db, PrintJobType.Update, order, now, reason, changes, ct);
        }

        await CloseEmptyBillsAsync(db, affectedBillIds, now, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        // Bölüm 7.1: düzeltmede OrderStatusChanged da yayınlanır; öbür kasa siparişin yeni hâlini görsün.
        // Onay bekleyen siparişte fiş yoktur (printStatus null); onaylıda yeni DÜZELTME fişi bekliyor.
        await NotifyAsync(loggers, id, async () =>
        {
            await notifier.OrderStatusChangedAsync(order.Bill.TableId,
                new OrderStatusChangedPayload(id, order.Bill.Table.No, order.Status,
                    printPayload is null ? null : PrintJobStatus.Pending), ct);
            if (printPayload is not null)
                await notifier.PrintJobCreatedAsync(printPayload, ct);
        });
        await TableEvents.PublishForBillsAsync(db, notifier, loggers, affectedBillIds, ct);

        return Results.Ok(await OrderMapper.LoadAsync(db, id, ct));
    }

    /// <summary>
    /// POST /api/orders/{id}/cancel — onaylanmış siparişi iptal eder. Yalnızca siparişin kendi adisyonundaki satırlar
    /// iptal edilir; başka masaya aktarılmış satırlar kalırsa sipariş Approved kalır (madde 35).
    /// </summary>
    public static async Task<IResult> CancelAsync(
        int id, CancelOrderRequest request, ClaimsPrincipal user, AppDbContext db, TimeProvider time,
        IRestaurantNotifier notifier, ILoggerFactory loggers, CancellationToken ct)
    {
        if (OrderRules.CheckReason(request.Reason) is not null)
            return Invalid("İptal nedeni 3–200 karakter olmalı.");
        var reason = request.Reason!.Trim();

        var status = await db.Orders.Where(o => o.Id == id).Select(o => (OrderStatus?)o.Status).FirstOrDefaultAsync(ct);
        if (status is null)
            return NotFound();
        if (OrderRules.CanCancel(status.Value) is not null)
            return NotEditable();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var order = await LockAndLoadAsync(db, id, ct);
        if (OrderRules.CanCancel(order.Status) is not null)
            return NotEditable();

        var cancelled = order.Items
            .Where(i => i.BillId == order.BillId && !i.IsCancelled)
            .Select(i => (Item: i, Quantity: 0, PreviousQuantity: i.Quantity))
            .ToList();
        if (cancelled.Count == 0)
            return NotEditable();

        foreach (var line in cancelled)
            line.Item.IsCancelled = true;

        if (await BelowPaidAsync(db, [order.BillId], ct))
            return TotalBelowPaid();

        var now = time.GetUtcNow();
        var staffId = StaffId(user);

        // Siparişin iptal edilmemiş satırı kalmadıysa (aktarılanlar dahil) sipariş Cancelled olur (madde 35).
        var statusChanged = order.Items.All(i => i.IsCancelled);
        if (statusChanged)
        {
            order.Status = OrderStatus.Cancelled;
            order.CancelledAt = now;
            order.CancelledByStaffId = staffId;
        }

        db.AuditLogs.Add(new AuditLog
        {
            At = now,
            StaffId = staffId,
            EntityType = nameof(Order),
            EntityId = id,
            Action = AuditAction.OrderCancelled,
            OldValue = Json(new { status = nameof(OrderStatus.Approved) }),
            NewValue = Json(new
            {
                status = order.Status.ToString(),
                items = cancelled.Select(c => new { orderItemId = c.Item.Id, name = c.Item.ProductNameTr, quantity = c.PreviousQuantity }),
                amountChange = -cancelled.Sum(c => c.Item.UnitPrice * c.PreviousQuantity),
            }),
            Note = reason,
        });
        var printPayload = await AddPrintJobAsync(db, PrintJobType.Cancel, order, now, reason, cancelled, ct);

        await CloseEmptyBillsAsync(db, [order.BillId], now, ct);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await NotifyAsync(loggers, id, async () =>
        {
            // Aktarılmış satır yüzünden sipariş Approved kalsa da (kısmi iptal) olay gönderilir (Bölüm 7.1).
            await notifier.OrderStatusChangedAsync(order.Bill.TableId,
                new OrderStatusChangedPayload(id, order.Bill.Table.No, order.Status, PrintJobStatus.Pending), ct);
            await notifier.PrintJobCreatedAsync(printPayload, ct);
        });
        await TableEvents.PublishForBillsAsync(db, notifier, loggers, [order.BillId], ct);

        return Results.Ok(await OrderMapper.LoadAsync(db, id, ct));
    }

    /// <summary>
    /// Siparişin satırlarının yazıldığı adisyonlar küçük numaralı önce kilitlenir (ödeme ve aktarmayla çakışmasın diye),
    /// sonra sipariş satırları, fiş için gereken bilgilerle birlikte okunur.
    /// </summary>
    private static async Task<Order> LockAndLoadAsync(AppDbContext db, int orderId, CancellationToken ct)
    {
        var billIds = await db.OrderItems.Where(i => i.OrderId == orderId).Select(i => i.BillId)
            .Union(db.Orders.Where(o => o.Id == orderId).Select(o => o.BillId))
            .ToArrayAsync(ct);
        await db.Bills
            .FromSql($"SELECT * FROM bills WHERE id = ANY({billIds}) ORDER BY id FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(ct);

        // Siparişin satırı da kilitlenir: aynı anda gelen onay bu kilidi bekler, düzeltme de onayın bitmesini bekler.
        // Kilitten sonra okunan sipariş en son durumu gösterir (onaylandıysa kayıt ve DÜZELTME fişi yazılır).
        await db.Orders
            .FromSql($"SELECT * FROM orders WHERE id = {orderId} FOR UPDATE")
            .AsNoTracking()
            .ToListAsync(ct);

        return await db.Orders
            .AsSplitQuery()
            .Include(o => o.Bill).ThenInclude(b => b.Table)
            .Include(o => o.Items).ThenInclude(i => i.Product).ThenInclude(p => p.BundleItems).ThenInclude(b => b.Product)
            .Include(o => o.Items).ThenInclude(i => i.RemovedIngredients).ThenInclude(r => r.Ingredient)
            .SingleAsync(o => o.Id == orderId, ct);
    }

    /// <summary>Değişiklikten sonra adisyonlardan birinin toplamı ödenen tutarın altına düşüyor mu (madde 34)?</summary>
    private static async Task<bool> BelowPaidAsync(AppDbContext db, IReadOnlyList<int> billIds, CancellationToken ct)
    {
        // Satırlar izlenen nesnelerden okunur; henüz kaydedilmemiş değişiklikler de hesaba girer.
        var items = await db.OrderItems.Include(i => i.Order).Where(i => billIds.Contains(i.BillId)).ToListAsync(ct);
        foreach (var billId in billIds)
        {
            var total = BillCalculator.Total(items
                .Where(i => i.BillId == billId)
                .Select(i => new BillLine(i.Order.Status, i.UnitPrice, i.Quantity, i.IsCancelled)));
            var paid = BillCalculator.Paid(await db.Payments
                .Where(p => p.BillId == billId && p.CancelledAt == null)
                .Select(p => p.Amount)
                .ToListAsync(ct));
            if (total < paid)
                return true;
        }
        return false;
    }

    /// <summary>Onaylı satırı ve onay bekleyen siparişi kalmayan açık adisyon kapanır; oturumlar iptal edilmez (madde 33).</summary>
    private static async Task CloseEmptyBillsAsync(AppDbContext db, IReadOnlyList<int> billIds, DateTimeOffset now, CancellationToken ct)
    {
        var items = await db.OrderItems.Include(i => i.Order).Where(i => billIds.Contains(i.BillId)).ToListAsync(ct);
        foreach (var billId in billIds)
        {
            var hasActiveLine = items.Any(i => i.BillId == billId && !i.IsCancelled && i.Order.Status == OrderStatus.Approved);
            var hasPending = await db.Orders.AnyAsync(o => o.BillId == billId && o.Status == OrderStatus.PendingApproval, ct);
            if (hasActiveLine || hasPending)
                continue;

            var bill = await db.Bills.SingleAsync(b => b.Id == billId, ct);
            if (bill.Status == BillStatus.Open)
            {
                bill.Status = BillStatus.Closed;
                bill.ClosedAt = now;
            }
        }
    }

    /// <summary>Fiş işi kendi numarasını taşıdığı için numara alındıktan sonra yazılır (Bölüm 8).</summary>
    private static async Task<object> AddPrintJobAsync(
        AppDbContext db, PrintJobType type, Order order, DateTimeOffset now, string reason,
        List<(OrderItem Item, int Quantity, int PreviousQuantity)> lines, CancellationToken ct)
    {
        var job = new PrintJob { OrderId = order.Id, Type = type, Payload = Json(new { }), CreatedAt = now };
        db.PrintJobs.Add(job);
        await db.SaveChangesAsync(ct);

        var payload = PrintJobPayloads.OrderChange(job.Id, type, order, order.Bill.Table.No, now, reason, lines);
        job.Payload = PrintJobPayloads.ToJson(payload);
        return payload;
    }

    private static JsonDocument Json(object value) => JsonSerializer.SerializeToDocument(value, JsonSerializerOptions.Web);

    private static int StaffId(ClaimsPrincipal user) => int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static IResult Invalid(string title) => ApiProblems.Create(400, ErrorCodes.ValidationFailed, title);

    private static IResult NotFound() => ApiProblems.Create(404, ErrorCodes.NotFound, "Sipariş bulunamadı.");

    private static IResult NotEditable() =>
        ApiProblems.Create(409, ErrorCodes.OrderNotEditable, "Sipariş bu durumda düzeltilemez veya iptal edilemez.");

    private static IResult TotalBelowPaid() =>
        ApiProblems.Create(409, ErrorCodes.TotalBelowPaid,
            "Bu değişiklik adisyon toplamını ödenen tutarın altına düşürür. Önce ödemeyi iptal edin.");

    private static async Task NotifyAsync(ILoggerFactory loggers, int orderId, Func<Task> send)
    {
        try
        {
            await send();
        }
        catch (Exception ex)
        {
            loggers.CreateLogger("Kroren.Orders").LogWarning(ex, "Sipariş {OrderId} için olay gönderilemedi.", orderId);
        }
    }
}
