using System.Security.Claims;
using Kroren.Api.Data;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Orders;

/// <summary>
/// GET /api/public/orders: müşteri masasının açık adisyonundaki siparişleri ve durumlarını görür (H13).
/// CONTRACT Bölüm 5.1. Eskiden yeniye Order listesi; reddedilen ve iptal edilenler de gelir. Açık adisyon yoksa boş liste.
/// </summary>
public static class CustomerOrdersEndpoint
{
    public static async Task<IResult> HandleAsync(ClaimsPrincipal user, AppDbContext db, CancellationToken ct)
    {
        if (!int.TryParse(user.FindFirstValue(AuthClaims.TableId), out var tableId))
            return Results.Unauthorized();

        var orders = db.Orders
            .Where(o => o.Bill.TableId == tableId && o.Bill.Status == BillStatus.Open)
            .OrderBy(o => o.CreatedAt).ThenBy(o => o.Id);

        return Results.Ok(await OrderMapper.LoadManyAsync(db, orders, ct));
    }
}
