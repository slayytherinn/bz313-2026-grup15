using System.Security.Claims;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Kroren.Api.Features.Tables;

namespace Kroren.Api.Features.Orders;

/// <summary>
/// Kasa: sipariş listesi, tek sipariş, onay ve ret (H3). CONTRACT Bölüm 5.3, Bölüm 4.
/// </summary>
public static class CashierOrderEndpoints
{
    public record RejectRequest(string? Reason);

    /// <summary>GET /api/orders?status=&amp;date=&amp;tableNo= — yeniden eskiye; date verilmezse bugünün iş günü.</summary>
    public static async Task<IResult> ListAsync(
        OrderStatus? status, DateOnly? date, int? tableNo, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var (start, end) = BusinessDay.Range(date ?? BusinessDay.Of(time.GetUtcNow()));

        var query = db.Orders.Where(o => o.CreatedAt >= start && o.CreatedAt < end);
        if (status is not null)
            query = query.Where(o => o.Status == status);
        if (tableNo is not null)
            query = query.Where(o => o.Bill.Table.No == tableNo);

        var orders = await OrderMapper.LoadManyAsync(
            db, query.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id), ct);
        return Results.Ok(orders);
    }

    /// <summary>GET /api/orders/{id}</summary>
    public static async Task<IResult> GetAsync(int id, AppDbContext db, CancellationToken ct)
    {
        var order = await OrderMapper.LoadAsync(db, id, ct);
        return order is null ? NotFound() : Results.Ok(order);
    }

    /// <summary>POST /api/orders/{id}/approve — satılabilirlik denetlenir, "New" fiş işi oluşur (madde 8, 11, 13).</summary>
    public static async Task<IResult> ApproveAsync(
        int id, ClaimsPrincipal user, AppDbContext db, TimeProvider time, IRestaurantNotifier notifier,
        ILoggerFactory loggers, CancellationToken ct)
    {
        var order = await LoadForApprovalAsync(db, id, ct);
        if (order is null)
            return NotFound();

        if (OrderRules.CanApprove(order.Status) is { } notPending)
            return ApiProblems.Create(409, notPending, "Sipariş onay beklemiyor.");

        // Gönderildikten sonra tükenen ürün varsa onaylanmaz; kasiyer düzeltir ya da reddeder (madde 8).
        var unavailable = order.Items
            .Where(i => !i.IsCancelled && !IsAvailable(i.Product))
            .Select(i => new { productId = i.ProductId, productName = i.ProductNameTr })
            .Distinct()
            .ToList();
        if (unavailable.Count > 0)
            return ApiProblems.Create(409, ErrorCodes.ProductUnavailable, "Siparişte şu an satılamayan ürün var.", unavailable);

        var staffId = StaffId(user);
        var now = time.GetUtcNow();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Yalnızca hâlâ onay bekliyorsa güncellenir: iki kasiyer aynı anda onaylarsa ikincisi 409 alır, fiş bir kez oluşur.
        var updated = await db.Orders
            .Where(o => o.Id == id && o.Status == OrderStatus.PendingApproval)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Approved)
                .SetProperty(o => o.DecidedAt, now)
                .SetProperty(o => o.DecidedByStaffId, staffId), ct);
        if (updated == 0)
            return ApiProblems.Create(409, ErrorCodes.OrderNotPending, "Sipariş onay beklemiyor.");

        // Güncelleme, aynı anda süren bir düzeltmenin bitmesini bekler. Fiş eski kopyadan değil,
        // düzeltmeden sonraki hâlinden basılsın diye sipariş yeniden okunur.
        order = (await LoadForApprovalAsync(db, id, ct))!;

        db.AuditLogs.Add(StatusLog(id, staffId, now, AuditAction.OrderApproved, OrderStatus.Approved, note: null));

        // Fişin basılacak hâli kendi numarasını taşıdığı için numara alındıktan sonra yazılır (Bölüm 8).
        var printJob = new PrintJob { OrderId = id, Type = PrintJobType.New, Payload = PrintJobPayloads.ToJson(new { }), CreatedAt = now };
        db.PrintJobs.Add(printJob);
        await db.SaveChangesAsync(ct);

        var printPayload = PrintJobPayloads.NewOrder(printJob.Id, order, order.Bill.Table.No, now);
        printJob.Payload = PrintJobPayloads.ToJson(printPayload);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await NotifyAsync(loggers, id, async () =>
        {
            await notifier.OrderStatusChangedAsync(order.Bill.TableId,
                new OrderStatusChangedPayload(id, order.Bill.Table.No, OrderStatus.Approved, PrintJobStatus.Pending), ct);
            await notifier.PrintJobCreatedAsync(printPayload, ct);
        });
        await TableEvents.PublishAsync(db, notifier, loggers, [order.Bill.TableId], ct);

        return Results.Ok(await OrderMapper.LoadAsync(db, id, ct));
    }

    /// <summary>POST /api/orders/{id}/reject — neden zorunlu; adisyon boş kalırsa kapanır (madde 33).</summary>
    public static async Task<IResult> RejectAsync(
        int id, RejectRequest request, ClaimsPrincipal user, AppDbContext db, TimeProvider time,
        IRestaurantNotifier notifier, ILoggerFactory loggers, CancellationToken ct)
    {
        if (OrderRules.CheckReason(request.Reason) is { } invalid)
            return ApiProblems.Create(400, invalid, "Ret nedeni 3–200 karakter olmalı.");

        var order = await db.Orders
            .AsNoTracking()
            .Include(o => o.Bill).ThenInclude(b => b.Table)
            .FirstOrDefaultAsync(o => o.Id == id, ct);
        if (order is null)
            return NotFound();

        var staffId = StaffId(user);
        var now = time.GetUtcNow();
        var reason = request.Reason!.Trim();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Adisyon satırı kilitlenir: ret sırasında aynı masadan yeni sipariş gelirse adisyonun
        // "boş" sanılıp kapatılmaması için (madde 33). Yeni sipariş bu işlem bitene kadar bekler.
        await db.Bills
            .FromSql($"SELECT * FROM bills WHERE id = {order.BillId} FOR UPDATE")
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);

        var updated = await db.Orders
            .Where(o => o.Id == id && o.Status == OrderStatus.PendingApproval)
            .ExecuteUpdateAsync(s => s
                .SetProperty(o => o.Status, OrderStatus.Rejected)
                .SetProperty(o => o.DecidedAt, now)
                .SetProperty(o => o.DecidedByStaffId, staffId)
                .SetProperty(o => o.RejectReason, reason), ct);
        if (updated == 0)
            return ApiProblems.Create(409, ErrorCodes.OrderNotPending, "Sipariş onay beklemiyor.");

        db.AuditLogs.Add(StatusLog(id, staffId, now, AuditAction.OrderRejected, OrderStatus.Rejected, reason));
        await db.SaveChangesAsync(ct);

        // Adisyonda onaylı satır ve onay bekleyen sipariş kalmadıysa adisyon kapanır; oturumlar iptal edilmez (madde 33).
        var billIsEmpty =
            !await db.OrderItems.AnyAsync(i => i.BillId == order.BillId && !i.IsCancelled && i.Order.Status == OrderStatus.Approved, ct)
            && !await db.Orders.AnyAsync(o => o.BillId == order.BillId && o.Status == OrderStatus.PendingApproval, ct);
        if (billIsEmpty)
        {
            await db.Bills
                .Where(b => b.Id == order.BillId && b.Status == BillStatus.Open)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.Status, BillStatus.Closed)
                    .SetProperty(b => b.ClosedAt, now), ct);
        }

        await transaction.CommitAsync(ct);

        await NotifyAsync(loggers, id, () => notifier.OrderStatusChangedAsync(order.Bill.TableId,
            new OrderStatusChangedPayload(id, order.Bill.Table.No, OrderStatus.Rejected, null), ct));
        await TableEvents.PublishAsync(db, notifier, loggers, [order.Bill.TableId], ct);

        return Results.Ok(await OrderMapper.LoadAsync(db, id, ct));
    }

    private static bool IsAvailable(Product product) =>
        product.IsOnMenu
        && !product.IsSoldOut
        && (!product.IsBundle || product.BundleItems.All(b => b.Product.IsOnMenu && !b.Product.IsSoldOut));

    private static int StaffId(ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static AuditLog StatusLog(int orderId, int staffId, DateTimeOffset at, AuditAction action, OrderStatus newStatus, string? note) => new()
    {
        At = at,
        StaffId = staffId,
        EntityType = nameof(Order),
        EntityId = orderId,
        Action = action,
        OldValue = PrintJobPayloads.ToJson(new { status = nameof(OrderStatus.PendingApproval) }),
        NewValue = PrintJobPayloads.ToJson(new { status = newStatus.ToString() }),
        Note = note,
    };

    /// <summary>Onay ve fiş için sipariş; satırlar, ürünler, paket içerikleri ve çıkarılan malzemelerle.</summary>
    private static Task<Order?> LoadForApprovalAsync(AppDbContext db, int id, CancellationToken ct) =>
        db.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.Bill).ThenInclude(b => b.Table)
            .Include(o => o.Items).ThenInclude(i => i.Product).ThenInclude(p => p.BundleItems).ThenInclude(b => b.Product)
            .Include(o => o.Items).ThenInclude(i => i.RemovedIngredients).ThenInclude(r => r.Ingredient)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

    private static IResult NotFound() =>
        ApiProblems.Create(404, ErrorCodes.NotFound, "Sipariş bulunamadı.");

    /// <summary>Olay gönderilemezse işlem geri alınmaz; hata günlüğe yazılır (Bölüm 7.1).</summary>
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
