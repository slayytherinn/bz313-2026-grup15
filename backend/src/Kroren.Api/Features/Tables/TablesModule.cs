

using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Tables;

public sealed record CreateSessionRequest(string QrKey);

public sealed record CreateSessionResponse(
    Guid SessionId,
    int TableId,
    int TableNo,
    DateTimeOffset ExpiresAt,
    string? AccessToken
);

/// <summary>
/// Masa oturumu (QR + PIN), masa listesi ve garson çağrıları.
/// Sahibi: B · Arka uç
/// Uç noktalar ve kurallar: docs/CONTRACT.md Bölüm 5.1 (oturum, garson çağrısı), Bölüm 5.3 (masalar)
/// </summary>
public static class TablesModule
{
    private static readonly TimeSpan SessionDuration = TimeSpan.FromHours(3);

    public static IServiceCollection AddTablesFeature(this IServiceCollection services)
    {
        // Bu özelliğin servis kayıtları buraya eklenir.
        return services;
    }

    public static IEndpointRouteBuilder MapTablesEndpoints(this IEndpointRouteBuilder api)
    {
        // "api" grubu zaten /api önekiyle gelir, o yüzden sadece /public/sessions yazıyoruz.
        var publicSessions = api.MapGroup("/public/sessions");

        publicSessions.MapPost("/", async (
            CreateSessionRequest request,
            AppDbContext db,
            TimeProvider timeProvider,
            CancellationToken ct) =>
        {
            if (string.IsNullOrWhiteSpace(request.QrKey))
            {
                return Results.Problem(
                    title: "Geçersiz QR anahtarı.",
                    statusCode: StatusCodes.Status400BadRequest,
                    extensions: new Dictionary<string, object?> { ["code"] = "VALIDATION_FAILED" });
            }

            var table = await db.Set<DiningTable>()
                .FirstOrDefaultAsync(t => t.QrKey == request.QrKey && t.IsActive, ct);

            if (table is null)
            {
                return Results.Problem(
                    title: "Masa bulunamadı veya aktif değil.",
                    statusCode: StatusCodes.Status404NotFound,
                    extensions: new Dictionary<string, object?> { ["code"] = "TABLE_NOT_FOUND" });
            }

            var now = timeProvider.GetUtcNow();
            var session = new TableSession
            {
                Id = Guid.NewGuid(),
                TableId = table.Id,
                CreatedAt = now,
                ExpiresAt = now.Add(SessionDuration)
            };

            db.Set<TableSession>().Add(session);
            await db.SaveChangesAsync(ct);

            // NOT: PR #50 (TokenService) main'e birleşince burada
            // tokenService.CreateTableSessionToken(session.Id, table.Id, table.No) çağrılacak.
            var response = new CreateSessionResponse(
                SessionId: session.Id,
                TableId: table.Id,
                TableNo: table.No,
                ExpiresAt: session.ExpiresAt,
                AccessToken: null
            );

            return Results.Created($"/api/public/sessions/{session.Id}", response);
        });

        return api;
    }
}
