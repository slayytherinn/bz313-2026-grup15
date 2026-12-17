using System.Security.Cryptography;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Kroren.Api.Features.Tables;

public sealed record CreateTableRequest(int? No);

/// <summary>PUT gövdesi; iki alan da isteğe bağlı.</summary>
public sealed record UpdateTableRequest(int? No, bool? IsActive);

public sealed record TableQrDto(int TableNo, string QrUrl);

/// <summary>
/// Masa yönetimi (yalnızca Manager; CONTRACT Bölüm 1, 1.3, 4 madde 17–19, 5.4). Masa silinmez, pasifleştirilir.
/// QR anahtarı sunucuda üretilir: tahmin edilemez, 24 karakter. QR adresi: App:PublicBaseUrl + /masa/{qrKey}.
/// </summary>
public static class TableAdminEndpoints
{
    public const int MinNo = 1;
    public const int MaxNo = 999;

    public static async Task<IResult> CreateAsync(CreateTableRequest request, AppDbContext db, CancellationToken ct)
    {
        if (CheckNo(request.No) is { } invalid)
            return invalid;
        if (await db.DiningTables.AnyAsync(t => t.No == request.No, ct))
            return Duplicate();

        var table = new DiningTable { No = request.No!.Value, QrKey = NewQrKey() };
        db.DiningTables.Add(table);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Duplicate();
        }

        var dto = (await TableMapper.LoadAsync(db, includeInactive: true, ct, table.Id)).Single();
        return Results.Created($"/api/tables/{table.Id}", dto);
    }

    public static async Task<IResult> UpdateAsync(
        int id, UpdateTableRequest request, AppDbContext db, TimeProvider time, IRestaurantNotifier notifier,
        ILoggerFactory loggers, CancellationToken ct)
    {
        var table = await db.DiningTables.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (table is null)
            return NotFound();

        if (request.No is { } no && no != table.No)
        {
            if (CheckNo(no) is { } invalid)
                return invalid;
            if (await db.DiningTables.AnyAsync(t => t.No == no && t.Id != id, ct))
                return Duplicate();
            table.No = no;
        }

        var deactivated = false;
        if (request.IsActive is { } isActive && isActive != table.IsActive)
        {
            // Açık adisyonu olan masa pasifleştirilemez (madde 18).
            if (!isActive && await db.Bills.AnyAsync(b => b.TableId == id && b.Status == BillStatus.Open, ct))
                return ApiProblems.Create(409, ErrorCodes.TableHasOpenBill, "Masada açık adisyon var; pasifleştirilemez.");
            table.IsActive = isActive;
            deactivated = !isActive;
        }

        var revoked = deactivated && await RevokeSessionsAsync(db, id, SessionEndReason.TableDeactivated, time.GetUtcNow(), ct);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return Duplicate();
        }

        if (revoked)
            await SessionEndedAsync(notifier, loggers, table, SessionEndReason.TableDeactivated, ct);

        return Results.Ok((await TableMapper.LoadAsync(db, includeInactive: true, ct, id)).Single());
    }

    /// <summary>Yeni QR anahtarı; eski anahtar ve onunla açılmış oturumlar geçersiz olur (madde 17, 19).</summary>
    public static async Task<IResult> RenewQrAsync(
        int id, AppDbContext db, TimeProvider time, IConfiguration config, IRestaurantNotifier notifier,
        ILoggerFactory loggers, CancellationToken ct)
    {
        var table = await db.DiningTables.FirstOrDefaultAsync(t => t.Id == id, ct);
        if (table is null)
            return NotFound();

        table.QrKey = NewQrKey();
        var revoked = await RevokeSessionsAsync(db, id, SessionEndReason.QrRenewed, time.GetUtcNow(), ct);
        await db.SaveChangesAsync(ct);

        if (revoked)
            await SessionEndedAsync(notifier, loggers, table, SessionEndReason.QrRenewed, ct);

        return Results.Ok(Qr(table, config));
    }

    public static async Task<IResult> GetQrAsync(int id, AppDbContext db, IConfiguration config, CancellationToken ct)
    {
        var table = await db.DiningTables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id, ct);
        return table is null ? NotFound() : Results.Ok(Qr(table, config));
    }

    /// <summary>18 rastgele bayt → 24 karakterlik URL'de güvenli anahtar (Bölüm 3: en az 22 karakter).</summary>
    public static string NewQrKey() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(18)).Replace('+', '-').Replace('/', '_');

    private static TableQrDto Qr(DiningTable table, IConfiguration config) =>
        new(table.No, $"{(config["App:PublicBaseUrl"] ?? "").TrimEnd('/')}/masa/{table.QrKey}");

    private static async Task<bool> RevokeSessionsAsync(AppDbContext db, int tableId, SessionEndReason reason, DateTimeOffset now, CancellationToken ct)
    {
        var sessions = await db.TableSessions.Where(s => s.TableId == tableId && s.RevokedAt == null).ToListAsync(ct);
        foreach (var session in sessions)
        {
            session.RevokedAt = now;
            session.RevokeReason = reason;
        }
        return sessions.Count > 0;
    }

    private static async Task SessionEndedAsync(
        IRestaurantNotifier notifier, ILoggerFactory loggers, DiningTable table, SessionEndReason reason, CancellationToken ct)
    {
        try
        {
            await notifier.SessionEndedAsync(table.Id, new SessionEndedPayload(table.No, reason), ct);
        }
        catch (Exception ex)
        {
            loggers.CreateLogger("Kroren.Tables").LogWarning(ex, "Masa {TableId} için SessionEnded gönderilemedi.", table.Id);
        }
    }

    private static IResult? CheckNo(int? no) =>
        no is null or < MinNo or > MaxNo
            ? ApiProblems.Create(400, ErrorCodes.ValidationFailed, "İstek geçersiz.", detail: $"Masa numarası {MinNo}–{MaxNo} olmalı.")
            : null;

    private static IResult Duplicate() =>
        ApiProblems.Create(409, ErrorCodes.DuplicateValue, "Bu masa numarası kullanılıyor.");

    private static IResult NotFound() =>
        ApiProblems.Create(404, ErrorCodes.NotFound, "Masa bulunamadı.");
}
