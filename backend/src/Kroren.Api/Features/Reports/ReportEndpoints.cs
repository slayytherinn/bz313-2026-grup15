using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Nodes;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Features.Common;
using Kroren.Api.Features.Orders;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Kroren.Api.Features.Reports;

public sealed record BusinessDayRangeDto(DateTime Start, DateTime End);
public sealed record OrderCountsDto(int Approved, int Rejected, int Cancelled);
public sealed record ProductSaleDto(int ProductId, string Name, int Quantity, decimal Revenue);

/// <summary>GET /api/reports/daily yanıtı; günü kapatınca DailyReport.Payload olarak da saklanır.</summary>
public sealed record DailyReportDto(
    string Date,
    BusinessDayRangeDto BusinessDay,
    decimal CashTotal,
    decimal CardTotal,
    decimal GrandTotal,
    OrderCountsDto OrderCounts,
    ProductSaleDto? TopProduct,
    List<ProductSaleDto> Products)
{
    public bool IsClosed { get; init; }
    public DateTime? ClosedAt { get; init; }
    public StaffRefDto? ClosedBy { get; init; }
}

public sealed record CancelledItemDto(string Name, int Quantity, decimal UnitPrice);
public sealed record CancelledOrderDto(
    int OrderId, int BillId, int TableNo, decimal Amount, DateTime CreatedAt, DateTime CancelledAt,
    StaffRefDto? CancelledBy, string? Reason, List<CancelledItemDto> Items);
public sealed record CancelledPaymentDto(
    int PaymentId, int BillId, int TableNo, string Method, decimal Amount, DateTime RecordedAt, StaffRefDto RecordedBy,
    DateTime CancelledAt, StaffRefDto CancelledBy, StaffRefDto CancelApprovedBy, string CancelReason,
    List<int> CorrectedByPaymentIds);
public sealed record CancellationTotalsDto(
    int OrderCount, decimal OrderAmount, int PaymentCount, decimal PaymentAmount, int CorrectionCount, decimal CorrectionAmount);
public sealed record CancellationsReportDto(
    string Date, BusinessDayRangeDto BusinessDay, List<CancelledOrderDto> Orders, List<CancelledPaymentDto> Payments,
    CancellationTotalsDto Totals);

/// <summary>
/// Gün sonu raporu, iptal raporu ve günü kapatma (yalnızca Manager; CONTRACT Bölüm 5.4, madde 44–46).
/// Kapatılan günün raporu DailyReport olarak bir kez yazılır; sonradan değişmez.
/// </summary>
public static class ReportEndpoints
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder api)
    {
        // "api" grubu zaten /api önekiyle geldiği için burada /reports/... yazıyoruz.
        api.MapGet("/reports/daily", GetDailyAsync).RequireAuthorization(AuthPolicies.ManagerOnly);
        api.MapGet("/reports/cancellations", GetCancellationsAsync).RequireAuthorization(AuthPolicies.ManagerOnly);
        api.MapPost("/reports/daily/{date}/close", CloseDayAsync).RequireAuthorization(AuthPolicies.ManagerOnly);
        return api;
    }

    private static async Task<IResult> GetDailyAsync(string? date, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var today = BusinessDay.Of(time.GetUtcNow());
        var day = today;
        if (!string.IsNullOrWhiteSpace(date) && !TryParseDate(date, out day))
            return InvalidDate();
        if (day > today)
            return FutureDate();

        // Kapatılmış günün raporu değişmez: kayıtlı hâli döner.
        var closed = await db.Set<DailyReport>().AsNoTracking()
            .Include(r => r.ClosedBy)
            .FirstOrDefaultAsync(r => r.BusinessDate == day, ct);
        if (closed is not null)
            return Results.Ok(ClosedReport(closed, closed.ClosedBy));

        return Results.Ok(await BuildDailyAsync(db, day, ct));
    }

    private static async Task<IResult> GetCancellationsAsync(string? date, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var today = BusinessDay.Of(time.GetUtcNow());
        var day = today;
        if (!string.IsNullOrWhiteSpace(date) && !TryParseDate(date, out day))
            return InvalidDate();
        if (day > today)
            return FutureDate();

        var (start, end) = BusinessDay.Range(day);

        var orders = await BuildCancelledOrdersAsync(db, start, end, ct);
        var payments = await BuildCancelledPaymentsAsync(db, start, end, ct);

        // Düzeltmeyle iptal edilen ödeme kasadan para eksiltmez; düz iptalden ayrı sayılır.
        var plain = payments.Where(p => p.CorrectedByPaymentIds.Count == 0).ToList();
        var corrected = payments.Where(p => p.CorrectedByPaymentIds.Count > 0).ToList();

        var report = new CancellationsReportDto(
            day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            new BusinessDayRangeDto(start.UtcDateTime, end.UtcDateTime),
            orders,
            payments,
            new CancellationTotalsDto(
                orders.Count, orders.Sum(o => o.Amount),
                plain.Count, plain.Sum(p => p.Amount),
                corrected.Count, corrected.Sum(p => p.Amount)));

        return Results.Ok(report);
    }

    /// <summary>İptal edilen siparişler; tutar, neden ve ürünler OrderCancelled kaydından gelir.</summary>
    private static async Task<List<CancelledOrderDto>> BuildCancelledOrdersAsync(
        AppDbContext db, DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        var orders = await db.Set<Order>().AsNoTracking()
            .Where(o => o.Status == OrderStatus.Cancelled && o.CancelledAt >= start && o.CancelledAt < end)
            .OrderBy(o => o.CancelledAt).ThenBy(o => o.Id)
            .Select(o => new
            {
                o.Id,
                o.BillId,
                TableNo = o.Bill.Table.No,
                o.CreatedAt,
                o.CancelledAt,
                CancelledBy = o.CancelledBy == null ? null : new StaffRefDto(o.CancelledBy.Id, o.CancelledBy.FullName),
            })
            .ToListAsync(ct);

        var orderIds = orders.Select(o => o.Id).ToList();
        var logs = await db.Set<AuditLog>().AsNoTracking()
            .Where(l => l.EntityType == nameof(Order) && orderIds.Contains(l.EntityId) && l.Action == AuditAction.OrderCancelled)
            .OrderBy(l => l.At).ThenBy(l => l.Id)
            .ToListAsync(ct);
        // Siparişi Cancelled yapan, son iptal kaydıdır.
        var lastLogs = logs.GroupBy(l => l.EntityId).ToDictionary(g => g.Key, g => g.Last());

        var unitPrices = await db.Set<OrderItem>().AsNoTracking()
            .Where(i => orderIds.Contains(i.OrderId))
            .ToDictionaryAsync(i => i.Id, i => i.UnitPrice, ct);

        return orders.Select(o =>
        {
            var log = lastLogs.GetValueOrDefault(o.Id);
            return new CancelledOrderDto(
                o.Id, o.BillId, o.TableNo,
                -OrderHistoryText.AmountChange(log?.NewValue),
                o.CreatedAt.UtcDateTime, o.CancelledAt!.Value.UtcDateTime,
                o.CancelledBy, log?.Note,
                CancelledItems(log?.NewValue, unitPrices));
        }).ToList();
    }

    private static List<CancelledItemDto> CancelledItems(JsonDocument? newValue, Dictionary<int, decimal> unitPrices)
    {
        if (newValue is null || !newValue.RootElement.TryGetProperty("items", out var items))
            return [];

        return items.EnumerateArray()
            .Select(i => new CancelledItemDto(
                i.GetProperty("name").GetString()!,
                i.GetProperty("quantity").GetInt32(),
                unitPrices[i.GetProperty("orderItemId").GetInt32()]))
            .ToList();
    }

    private static async Task<List<CancelledPaymentDto>> BuildCancelledPaymentsAsync(
        AppDbContext db, DateTimeOffset start, DateTimeOffset end, CancellationToken ct)
    {
        var payments = await db.Set<Payment>().AsNoTracking()
            .Where(p => p.CancelledAt >= start && p.CancelledAt < end)
            .OrderBy(p => p.CancelledAt).ThenBy(p => p.Id)
            .Select(p => new
            {
                p.Id,
                p.BillId,
                TableNo = p.Bill.Table.No,
                p.Method,
                p.Amount,
                p.RecordedAt,
                RecordedBy = new StaffRefDto(p.RecordedBy.Id, p.RecordedBy.FullName),
                p.CancelledAt,
                CancelledBy = new StaffRefDto(p.CancelledBy!.Id, p.CancelledBy.FullName),
                CancelApprovedBy = new StaffRefDto(p.CancelApprovedBy!.Id, p.CancelApprovedBy.FullName),
                p.CancelReason,
            })
            .ToListAsync(ct);

        var paymentIds = payments.Select(p => p.Id).ToList();
        var corrections = (await db.Set<Payment>().AsNoTracking()
                .Where(p => p.CorrectedFromPaymentId != null && paymentIds.Contains(p.CorrectedFromPaymentId.Value))
                .OrderBy(p => p.Id)
                .Select(p => new { p.Id, OldId = p.CorrectedFromPaymentId!.Value })
                .ToListAsync(ct))
            .ToLookup(p => p.OldId, p => p.Id);

        return payments.Select(p => new CancelledPaymentDto(
            p.Id, p.BillId, p.TableNo, p.Method.ToString(), p.Amount, p.RecordedAt.UtcDateTime, p.RecordedBy,
            p.CancelledAt!.Value.UtcDateTime, p.CancelledBy, p.CancelApprovedBy, p.CancelReason!,
            corrections[p.Id].ToList())).ToList();
    }

    private static async Task<IResult> CloseDayAsync(
        string date, ClaimsPrincipal user, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        if (!TryParseDate(date, out var day))
            return InvalidDate();
        var today = BusinessDay.Of(time.GetUtcNow());
        if (day > today)
            return FutureDate();

        if (await db.Set<DailyReport>().AnyAsync(r => r.BusinessDate == day, ct))
            return AlreadyClosed(day);

        // Bugün, iş günü bitmeden kapatılıyor: açık iş kalmamalı (madde 44).
        if (day == today
            && (await db.Set<Bill>().AnyAsync(b => b.Status == BillStatus.Open, ct)
                || await db.Set<Order>().AnyAsync(o => o.Status == OrderStatus.PendingApproval, ct)))
            return ApiProblems.Create(409, ErrorCodes.DayHasOpenBills, "Gün kapatılamadı.",
                detail: "Açık adisyon ya da onay bekleyen sipariş var.");

        var report = await BuildDailyAsync(db, day, ct);
        var entity = new DailyReport
        {
            BusinessDate = day,
            ClosedAt = time.GetUtcNow(),
            ClosedByStaffId = int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!),
            Payload = JsonSerializer.SerializeToDocument(report, JsonOptions),
        };
        db.Set<DailyReport>().Add(entity);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Eşzamanlı iki kapatma isteğinde ikincisi buraya düşer.
            return AlreadyClosed(day);
        }

        var closedBy = await db.Set<Staff>().AsNoTracking().SingleAsync(s => s.Id == entity.ClosedByStaffId, ct);
        return Results.Created($"/api/reports/daily?date={day:yyyy-MM-dd}", ClosedReport(entity, closedBy));
    }

    /// <summary>Kayıtlı rapora kapatma bilgilerini ekler; eski kayıtlarda da bu alanlar gelir.</summary>
    private static JsonObject ClosedReport(DailyReport entity, Staff closedBy)
    {
        var report = JsonObject.Create(entity.Payload.RootElement.Clone())!;
        report["isClosed"] = true;
        report["closedAt"] = entity.ClosedAt.UtcDateTime;
        report["closedBy"] = JsonSerializer.SerializeToNode(new StaffRefDto(closedBy.Id, closedBy.FullName), JsonOptions);
        return report;
    }

    /// <summary>Raporu canlı veriden hesaplar (madde 44–46).</summary>
    internal static async Task<DailyReportDto> BuildDailyAsync(AppDbContext db, DateOnly day, CancellationToken ct)
    {
        var (start, end) = BusinessDay.Range(day);

        // Ödemeler: iş günü içinde kaydedilen, iptal edilmemiş olanlar.
        var payments = await db.Set<Payment>().AsNoTracking()
            .Where(p => p.RecordedAt >= start && p.RecordedAt < end && p.CancelledAt == null)
            .Select(p => new { p.Method, p.Amount })
            .ToListAsync(ct);
        var cash = payments.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Amount);
        var card = payments.Where(p => p.Method == PaymentMethod.Card).Sum(p => p.Amount);

        // Sipariş sayıları.
        var approved = await db.Set<Order>().CountAsync(
            o => o.Status == OrderStatus.Approved && o.DecidedAt >= start && o.DecidedAt < end, ct);
        var rejected = await db.Set<Order>().CountAsync(
            o => o.Status == OrderStatus.Rejected && o.DecidedAt >= start && o.DecidedAt < end, ct);
        var cancelled = await db.Set<Order>().CountAsync(
            o => o.Status == OrderStatus.Cancelled && o.CancelledAt >= start && o.CancelledAt < end, ct);

        // Ürün satışları: iş günü içinde onaylanan siparişlerin iptal edilmemiş satırları.
        var items = await db.Set<OrderItem>().AsNoTracking()
            .Where(i => !i.IsCancelled && db.Set<Order>().Any(o =>
                o.Id == i.OrderId && o.Status == OrderStatus.Approved && o.DecidedAt >= start && o.DecidedAt < end))
            .Select(i => new { i.ProductId, i.ProductNameTr, i.Quantity, i.UnitPrice })
            .ToListAsync(ct);

        var products = items
            .GroupBy(i => i.ProductId)
            .Select(g => new ProductSaleDto(
                g.Key, g.First().ProductNameTr, g.Sum(x => x.Quantity), g.Sum(x => x.UnitPrice * x.Quantity)))
            .OrderByDescending(p => p.Quantity)
            .ThenBy(p => p.ProductId)
            .ToList();

        return new DailyReportDto(
            day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            new BusinessDayRangeDto(start.UtcDateTime, end.UtcDateTime),
            cash, card, cash + card,
            new OrderCountsDto(approved, rejected, cancelled),
            products.FirstOrDefault(),
            products);
    }

    private static bool TryParseDate(string? value, out DateOnly date) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private static IResult InvalidDate() =>
        ApiProblems.Create(400, ErrorCodes.ValidationFailed, "Tarih geçersiz.", detail: "date, YYYY-AA-GG biçiminde olmalıdır.");

    private static IResult FutureDate() =>
        ApiProblems.Create(400, ErrorCodes.ValidationFailed, "Tarih geçersiz.", detail: "date, bugünün iş gününden ileride olamaz.");

    private static IResult AlreadyClosed(DateOnly day) =>
        ApiProblems.Create(409, ErrorCodes.DayAlreadyClosed, "Gün zaten kapatılmış.",
            detail: $"{day:yyyy-MM-dd} iş günü daha önce kapatıldı.");
}