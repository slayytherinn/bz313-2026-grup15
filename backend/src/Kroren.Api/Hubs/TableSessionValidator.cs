using System.Security.Claims;
using Kroren.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Hubs;

/// <summary>
/// TableSession rolündeki hub bağlantılarında oturumun geçerliliğini doğrular.
/// CONTRACT.md Bölüm 4, madde 19: iptal edilmiş oturum bağlanamaz.
/// Sahibi: D · Haberleşme ve donanım
/// </summary>
public sealed class TableSessionValidator(AppDbContext db)
{
    /// <summary>
    /// TableSession rolü için oturumun iptal edilmediğini doğrular.
    /// Diğer roller için her zaman true döner (kontrol gerekmez).
    /// </summary>
    public async Task<bool> IsValidAsync(ClaimsPrincipal user)
    {
        var role = user.FindFirstValue(ClaimTypes.Role);

        // TableSession rolü değilse kontrol gerekmez.
        if (role != "TableSession")
            return true;

        var subClaim = user.FindFirstValue(ClaimTypes.NameIdentifier);

        if (!Guid.TryParse(subClaim, out var sessionId))
            return false;

        var session = await db.TableSessions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == sessionId);

        // Oturum bulunamadıysa veya iptal edildiyse reddet.
        return session is not null && session.RevokedAt is null;
    }
}
