using System.Security.Claims;
using Kroren.Api.Data;
using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Tables;

/// <summary>
/// GET /api/tables: masalar, durumları ve açık adisyon özetleri (CONTRACT Bölüm 5.3). Masa numarasına göre sıralı.
/// Yönetici pasif masaları da görür; diğer roller yalnızca aktif masaları (Bölüm 5.4).
/// </summary>
public static class TableListEndpoint
{
    public static async Task<IResult> ListAsync(ClaimsPrincipal user, AppDbContext db, CancellationToken ct) =>
        Results.Ok(await TableMapper.LoadAsync(db, includeInactive: user.IsInRole(nameof(StaffRole.Manager)), ct));
}
