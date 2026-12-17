using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Tables;

public sealed record CreateSessionRequest(string? QrKey);

/// <summary>Ön yüzün beklediği biçim (frontend/src/features/menu/session.ts).</summary>
public sealed record CreateSessionResponse(string TableSessionToken, int TableId, int TableNo, DateTimeOffset ExpiresAt);

/// <summary>
/// POST /api/public/sessions: müşteri masadaki QR'ı okutunca masa oturumu açılır ve token verilir.
/// CONTRACT Bölüm 1.4, Bölüm 4 madde 15 (3 saat), Bölüm 5.1. Token olmadan sipariş gönderilemez.
/// İlk sürüm: Esra Acar (#166).
/// </summary>
public static class TableSessionEndpoint
{
    public static async Task<IResult> CreateAsync(
        CreateSessionRequest request, AppDbContext db, TokenService tokens, TimeProvider time, CancellationToken ct)
    {
        var qrKey = request.QrKey?.Trim();
        if (string.IsNullOrEmpty(qrKey))
            return ApiProblems.Create(400, ErrorCodes.ValidationFailed, "QR anahtarı zorunludur.");

        // Pasif masanın QR'ı da geçersizdir (madde 18).
        var table = await db.DiningTables.AsNoTracking()
            .FirstOrDefaultAsync(t => t.QrKey == qrKey && t.IsActive, ct);
        if (table is null)
            return ApiProblems.Create(404, ErrorCodes.TableNotFound, "Masa bulunamadı.");

        var session = new TableSession { Id = Guid.NewGuid(), TableId = table.Id, CreatedAt = time.GetUtcNow() };
        var token = tokens.CreateTableSessionToken(session.Id, table.Id, table.No);
        session.ExpiresAt = token.ExpiresAt;

        db.TableSessions.Add(session);
        await db.SaveChangesAsync(ct);

        return Results.Ok(new CreateSessionResponse(token.Token, table.Id, table.No, token.ExpiresAt));
    }
}
