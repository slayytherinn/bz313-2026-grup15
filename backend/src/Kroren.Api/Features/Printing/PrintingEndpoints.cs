using Kroren.Api.Data;
using Kroren.Api.Shared.Contract;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Printing;

/// <summary>
/// Fiş uç noktaları. CONTRACT.md Bölüm 8, Bölüm 5.3.
/// Sahibi: D · Haberleşme ve donanım.
/// </summary>
public static class PrintingEndpoints
{
    /// <summary>
    /// GET /api/print-jobs?status=Pending
    /// Fiş programı açılınca veya yeniden bağlanınca bekleyen işleri alır.
    /// CONTRACT.md Bölüm 8.3.
    /// </summary>
    public static async Task<IResult> GetPendingJobsAsync(
        [FromQuery] string? status,
        AppDbContext db,
        CancellationToken ct)
    {
        // Yalnızca Pending filtresi desteklenir (CONTRACT Bölüm 8.3).
        if (status is not null && status != nameof(PrintJobStatus.Pending))
            return Results.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Geçersiz durum filtresi. Yalnızca 'Pending' kabul edilir.",
                Extensions = { ["code"] = "INVALID_STATUS_FILTER" },
            });

        var jobs = await db.PrintJobs
            .AsNoTracking()
            .Where(j => j.Status == PrintJobStatus.Pending)
            .OrderBy(j => j.Id)
            .Select(j => new
            {
                j.Id,
                j.OrderId,
                type = j.Type.ToString(),
                status = j.Status.ToString(),
                payload = j.Payload,
                j.CreatedAt,
                j.Attempts,
            })
            .ToListAsync(ct);

        return Results.Ok(jobs);
    }

    /// <summary>
    /// GET /api/print-jobs/failed
    /// Durumu Failed olan fiş işlerini listeler. Kasiyer ekranı kapalıyken
    /// basılamayan fişleri göstermek için kullanılır. CONTRACT.md Bölüm 8.2.
    /// </summary>
    public static async Task<IResult> GetFailedJobsAsync(
        AppDbContext db,
        CancellationToken ct)
    {
        var jobs = await db.PrintJobs
            .AsNoTracking()
            .Include(j => j.Order!.Bill.Table)
            .Where(j => j.Status == PrintJobStatus.Failed)
            .OrderBy(j => j.Id)
            .ToListAsync(ct);

        var result = jobs.Select(j => new PrintJobStatusChangedPayload(
            j.Id, j.OrderId, GetTableNo(j), j.Status, j.LastError));

        return Results.Ok(result);
    }

    /// <summary>
    /// POST /api/print-jobs/{id}/result
    /// Fiş programı basım sonucunu bildirir. CONTRACT.md Bölüm 8.2.
    /// </summary>
    public static async Task<IResult> ReportResultAsync(
        int id,
        PrintJobResultRequest body,
        AppDbContext db,
        IRestaurantNotifier notifier,
        TimeProvider time,
        CancellationToken ct)
    {
        var job = await db.PrintJobs
            .Include(j => j.Order!.Bill.Table)
            .FirstOrDefaultAsync(j => j.Id == id, ct);

        if (job is null)
            return Results.NotFound();

        var transition = PrintJobStateMachine.ApplyResult(job.Status, body.Success, body.Error, time);

        if (transition.IsConflict)
            return Results.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Fiş işi durumu bu sonuçla uyumsuz.",
                Extensions = { ["code"] = transition.ConflictCode! },
            });

        // Idempotent: hiçbir şey değişmez, olay yayınlanmaz.
        if (transition.IsNoChange)
            return Results.Ok();

        // Durumu güncelle.
        job.Status = transition.NewStatus!.Value;
        if (transition.IncrementAttempts) job.Attempts++;
        if (transition.PrintedAt.HasValue) job.PrintedAt = transition.PrintedAt;
        if (!transition.KeepLastError) job.LastError = transition.LastError;

        await db.SaveChangesAsync(ct);

        // Olay SaveChangesAsync sonrası yayınlanır (CONTRACT Bölüm 7.1).
        if (transition.PublishStatusChanged)
        {
            await notifier.PrintJobStatusChangedAsync(new PrintJobStatusChangedPayload(
                job.Id, job.OrderId, GetTableNo(job), job.Status, job.LastError), ct);
        }

        return Results.Ok();
    }

    /// <summary>
    /// POST /api/print-jobs/{id}/retry
    /// Başarısız fiş işini yeniden gönderir. CONTRACT.md Bölüm 8.2.
    /// </summary>
    public static async Task<IResult> RetryAsync(
        int id,
        AppDbContext db,
        IRestaurantNotifier notifier,
        CancellationToken ct)
    {
        var job = await db.PrintJobs
            .Include(j => j.Order!.Bill.Table)
            .FirstOrDefaultAsync(j => j.Id == id, ct);

        if (job is null)
            return Results.NotFound();

        var transition = PrintJobStateMachine.ApplyRetry(job.Status);

        if (transition.IsConflict)
            return Results.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Yalnızca Failed durumundaki fiş işi yeniden gönderilebilir.",
                Extensions = { ["code"] = transition.ConflictCode! },
            });

        // Failed → Pending; Attempts değişmez, LastError korunur (CONTRACT Bölüm 8.2).
        job.Status = transition.NewStatus!.Value;

        await db.SaveChangesAsync(ct);

        // İki olay: önce StatusChanged, sonra JobCreated (printer yeniden basmak için bekler).
        await notifier.PrintJobStatusChangedAsync(new PrintJobStatusChangedPayload(
            job.Id, job.OrderId, GetTableNo(job), job.Status, job.LastError), ct);

        // PrintJobCreated: aynı nesne printer grubuna yeniden gönderilir.
        await notifier.PrintJobCreatedAsync(new
        {
            job.Id,
            job.OrderId,
            type = job.Type.ToString(),
            status = job.Status.ToString(),
            payload = job.Payload,
            job.CreatedAt,
            job.Attempts,
        }, ct);

        return Results.Ok();
    }

    /// <summary>
    /// Masa numarasını döner. Sipariş fişlerinde Order.Bill.Table.No'dan,
    /// aktarma fişlerinde (OrderId null) Payload içindeki tableNo alanından alır.
    /// CONTRACT.md Bölüm 8.1: Transfer fişinde OrderId boştur.
    /// </summary>
    private static int GetTableNo(Kroren.Api.Data.Entities.PrintJob job)
    {
        if (job.Order is not null)
            return job.Order.Bill.Table.No;

        // Aktarma fişi: Payload'dan tableNo oku.
        try
        {
            return job.Payload.RootElement.GetProperty("tableNo").GetInt32();
        }
        catch
        {
            return 0;
        }
    }
}
