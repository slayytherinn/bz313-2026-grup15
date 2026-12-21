using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Features.Common;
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
    List<ProductSaleDto> Products);

public sealed record CancelledOrderDto(int OrderId, int? BillId, DateTime CancelledAt, int? CancelledByStaffId);
public sealed record CancelledPaymentDto(
    int PaymentId, int? BillId, string Method, decimal Amount, DateTime CancelledAt, int? CancelledByStaffId, string? Reason);
public sealed record CancellationsReportDto(
    string Date, BusinessDayRangeDto BusinessDay, List<CancelledOrderDto> Orders, List<CancelledPaymentDto> Payments);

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
        var day = BusinessDay.Of(time.GetUtcNow());
        if (!string.IsNullOrWhiteSpace(date) && !TryParseDate(date, out day))
            return InvalidDate();

        // Kapatılmış günün raporu değişmez: kayıtlı hâli döner.
        var closed = await db.Set<DailyReport>().AsNoTracking().FirstOrDefaultAsync(r => r.BusinessDate == day, ct);
        if (closed is not null)
            return Results.Ok(closed.Payload.RootElement.Clone());

        return Results.Ok(await BuildDailyAsync(db, day, ct));
    }

    private static async Task<IResult> GetCancellationsAsync(string? date, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var day = BusinessDay.Of(time.GetUtcNow());
        if (!string.IsNullOrWhiteSpace(date) && !TryParseDate(date, out day))
            return InvalidDate();

        var (start, end) = BusinessDay.Range(day);

        var orders = await db.Set<Order>().AsNoTracking()
            .Where(o => o.Status == OrderStatus.Cancelled && o.CancelledAt >= start && o.CancelledAt < end)
            .OrderBy(o => o.CancelledAt)
            .Select(o => new { o.Id, o.BillId, o.CancelledAt, o.CancelledByStaffId })
            .ToListAsync(ct);

        var payments = await db.Set<Payment>().AsNoTracking()
            .Where(p => p.CancelledAt >= start && p.CancelledAt < end)
            .OrderBy(p => p.CancelledAt)
            .Select(p => new { p.Id, p.BillId, p.Method, p.Amount, p.CancelledAt, p.CancelledByStaffId, p.CancelReason })
            .ToListAsync(ct);

        var report = new CancellationsReportDto(
            day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            new BusinessDayRangeDto(start.UtcDateTime, end.UtcDateTime),
            orders.Select(o => new CancelledOrderDto(o.Id, o.BillId, o.CancelledAt!.Value.UtcDateTime, o.CancelledByStaffId)).ToList(),
            payments.Select(p => new CancelledPaymentDto(
                p.Id, p.BillId, p.Method.ToString(), p.Amount, p.CancelledAt!.Value.UtcDateTime, p.CancelledByStaffId, p.CancelReason)).ToList());

        return Results.Ok(report);
    }

    private static async Task<IResult> CloseDayAsync(
        string date, ClaimsPrincipal user, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        if (!TryParseDate(date, out var day))
            return InvalidDate();

        if (await db.Set<DailyReport>().AnyAsync(r => r.BusinessDate == day, ct))
            return AlreadyClosed(day);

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

        return Results.Created($"/api/reports/daily?date={day:yyyy-MM-dd}", entity.Payload.RootElement.Clone());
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

    private static IResult AlreadyClosed(DateOnly day) =>
        ApiProblems.Create(409, ErrorCodes.DayAlreadyClosed, "Gün zaten kapatılmış.",
            detail: $"{day:yyyy-MM-dd} iş günü daha önce kapatıldı.");
}