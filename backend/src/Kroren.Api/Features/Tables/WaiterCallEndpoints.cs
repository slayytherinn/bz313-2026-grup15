using System.Security.Claims;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Tables;

public sealed record WaiterCallDto(
    int Id,
    int TableId,
    int TableNo,
    WaiterCallStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ClosedAt,
    int? ClosedByStaffId);

public static class WaiterCallEndpoints
{
    public static IEndpointRouteBuilder MapWaiterCallEndpoints(this IEndpointRouteBuilder api)
    {
        // POST /api/public/waiter-calls (TableSession)
        api.MapPost("/public/waiter-calls", CreateAsync)
            .RequireAuthorization(AuthPolicies.TableSession);

        // GET /api/waiter-calls?status=Open & POST /api/waiter-calls/{id}/close (Manager, Cashier, Waiter)
        var calls = api.MapGroup("/waiter-calls").RequireAuthorization(AuthPolicies.AnyStaff);
        calls.MapGet("/", ListAsync);
        calls.MapPost("/{id:int}/close", CloseAsync);

        return api;
    }

    public static async Task<IResult> CreateAsync(
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider timeProvider,
        IRestaurantNotifier notifier,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var tableIdRaw = user.FindFirstValue("table_id");
        if (!int.TryParse(tableIdRaw, out var tableId))
        {
            return ApiProblems.Create(
                StatusCodes.Status401Unauthorized,
                ErrorCodes.TableSessionRequired,
                "Masa oturumu geçersiz.");
        }

        var table = await db.Tables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == tableId, ct);
        if (table is null)
        {
            return ApiProblems.Create(
                StatusCodes.Status404NotFound,
                ErrorCodes.NotFound,
                "Masa bulunamadı.");
        }

        // Açık çağrı varsa 200 ile mevcut olanı döndür
        var existing = await db.WaiterCalls
            .AsNoTracking()
            .FirstOrDefaultAsync(w => w.TableId == tableId && w.Status == WaiterCallStatus.Open, ct);

        if (existing is not null)
        {
            return Results.Ok(ToDto(existing, table.No));
        }

        var now = timeProvider.GetUtcNow();
        var call = new WaiterCall
        {
            TableId = tableId,
            Status = WaiterCallStatus.Open,
            CreatedAt = now,
        };

        db.WaiterCalls.Add(call);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Eşzamanlı ikinci istek: kısmi benzersiz indeks yakalandı, açık olanı 200 ile döndür
            db.Entry(call).State = EntityState.Detached;
            var concurrent = await db.WaiterCalls
                .AsNoTracking()
                .FirstOrDefaultAsync(w => w.TableId == tableId && w.Status == WaiterCallStatus.Open, ct);

            if (concurrent is not null)
            {
                return Results.Ok(ToDto(concurrent, table.No));
            }

            throw;
        }

        var logger = loggerFactory.CreateLogger("WaiterCallEndpoints");
        try
        {
            await notifier.WaiterCalledAsync(new WaiterCalledPayload(call.Id, table.No, call.CreatedAt));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "WaiterCalled olayı gönderilemedi. CallId={CallId}", call.Id);
        }

        try
        {
            await TableEvents.PublishAsync(db, notifier, tableId, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "TableStatusChanged olayı gönderilemedi. TableId={TableId}", tableId);
        }

        return Results.Created($"/api/waiter-calls/{call.Id}", ToDto(call, table.No));
    }

    public static async Task<IResult> ListAsync(
        WaiterCallStatus? status,
        AppDbContext db,
        CancellationToken ct)
    {
        var query = db.WaiterCalls.AsNoTracking();
        if (status.HasValue)
        {
            query = query.Where(w => w.Status == status.Value);
        }

        var items = await query
            .OrderBy(w => w.CreatedAt)
            .Join(
                db.Tables.AsNoTracking(),
                w => w.TableId,
                t => t.Id,
                (w, t) => new WaiterCallDto(
                    w.Id,
                    w.TableId,
                    t.No,
                    w.Status,
                    w.CreatedAt,
                    w.ClosedAt,
                    w.ClosedByStaffId))
            .ToListAsync(ct);

        return Results.Ok(items);
    }

    public static async Task<IResult> CloseAsync(
        int id,
        ClaimsPrincipal user,
        AppDbContext db,
        TimeProvider timeProvider,
        IRestaurantNotifier notifier,
        ILoggerFactory loggerFactory,
        CancellationToken ct)
    {
        var call = await db.WaiterCalls.FirstOrDefaultAsync(w => w.Id == id, ct);
        if (call is null)
        {
            return ApiProblems.Create(
                StatusCodes.Status404NotFound,
                ErrorCodes.NotFound,
                "Garson çağrısı bulunamadı.");
        }

        var table = await db.Tables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == call.TableId, ct);
        var tableNo = table?.No ?? 0;

        if (call.Status == WaiterCallStatus.Open)
        {
            int? staffId = int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var parsedId)
                ? parsedId
                : null;

            call.Status = WaiterCallStatus.Closed;
            call.ClosedAt = timeProvider.GetUtcNow();
            call.ClosedByStaffId = staffId;

            await db.SaveChangesAsync(ct);

            var logger = loggerFactory.CreateLogger("WaiterCallEndpoints");
            try
            {
                await TableEvents.PublishAsync(db, notifier, call.TableId, ct);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "TableStatusChanged olayı gönderilemedi. TableId={TableId}", call.TableId);
            }
        }

        return Results.Ok(ToDto(call, tableNo));
    }

    private static WaiterCallDto ToDto(WaiterCall w, int tableNo) =>
        new(w.Id, w.TableId, tableNo, w.Status, w.CreatedAt, w.ClosedAt, w.ClosedByStaffId);
}
