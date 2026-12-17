using System.Security.Claims;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Menu;

/// <summary>PATCH /api/products/{id}/menu gövdesi.</summary>
public sealed record ProductMenuRequest(bool? IsOnMenu);

/// <summary>PATCH /api/products/{id}/sold-out gövdesi.</summary>
public sealed record ProductSoldOutRequest(bool? IsSoldOut);

/// <summary>
/// Menüden kaldırma ve "tükendi" işareti (yalnızca Manager; CONTRACT Bölüm 5.4, madde 7–8).
/// Değer değişince AuditLog kaydı yazılır ve ürünün kendisi ile onu içeren paketler için
/// ProductAvailabilityChanged gönderilir. Değer zaten istenen durumdaysa hiçbir şey değişmez.
/// </summary>
public static class ProductStatusEndpoints
{
    public static Task<IResult> SetMenuAsync(
        int id, ProductMenuRequest request, ClaimsPrincipal user, AppDbContext db,
        IRestaurantNotifier notifier, ILoggerFactory loggers, TimeProvider time, CancellationToken ct) =>
        ChangeAsync(id, request.IsOnMenu, "isOnMenu", AuditAction.ProductMenuChanged,
            p => p.IsOnMenu, (p, value) => p.IsOnMenu = value,
            user, db, notifier, loggers, time, ct);

    public static Task<IResult> SetSoldOutAsync(
        int id, ProductSoldOutRequest request, ClaimsPrincipal user, AppDbContext db,
        IRestaurantNotifier notifier, ILoggerFactory loggers, TimeProvider time, CancellationToken ct) =>
        ChangeAsync(id, request.IsSoldOut, "isSoldOut", AuditAction.SoldOutChanged,
            p => p.IsSoldOut, (p, value) => p.IsSoldOut = value,
            user, db, notifier, loggers, time, ct);

    /// <summary>Madde 8: menüde ve tükenmemiş; paketse içindeki her ürün de menüde ve tükenmemiş.</summary>
    public static bool IsAvailable(Product p) =>
        p.IsOnMenu
        && !p.IsSoldOut
        && (!p.IsBundle || p.BundleItems.All(b => b.Product.IsOnMenu && !b.Product.IsSoldOut));

    private static async Task<IResult> ChangeAsync(
        int id, bool? value, string field, AuditAction action,
        Func<Product, bool> get, Action<Product, bool> set,
        ClaimsPrincipal user, AppDbContext db, IRestaurantNotifier notifier, ILoggerFactory loggers,
        TimeProvider time, CancellationToken ct)
    {
        if (value is not { } newValue)
            return ApiProblems.Create(400, ErrorCodes.ValidationFailed, "İstek geçersiz.", detail: $"{field} zorunludur.");

        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
            return ApiProblems.Create(404, ErrorCodes.NotFound, "Ürün bulunamadı.");

        var oldValue = get(product);
        if (oldValue != newValue)
        {
            set(product, newValue);
            db.AuditLogs.Add(new AuditLog
            {
                At = time.GetUtcNow(),
                StaffId = int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!),
                EntityType = nameof(Product),
                EntityId = id,
                Action = action,
                OldValue = ProductEndpoints.Json(new Dictionary<string, bool> { [field] = oldValue }),
                NewValue = ProductEndpoints.Json(new Dictionary<string, bool> { [field] = newValue }),
            });
            await db.SaveChangesAsync(ct);
            await PublishAsync(db, notifier, loggers, id, ct);
        }

        return Results.Ok(ProductEndpoints.ToDto(await ProductEndpoints.Query(db).SingleAsync(p => p.Id == id, ct)));
    }

    /// <summary>Kayıttan sonra: ürün ve onu içeren paketler. Gönderilemezse işlem geri alınmaz, günlüğe yazılır.</summary>
    private static async Task PublishAsync(
        AppDbContext db, IRestaurantNotifier notifier, ILoggerFactory loggers, int productId, CancellationToken ct)
    {
        try
        {
            var affected = await db.Products.AsNoTracking()
                .Include(p => p.BundleItems).ThenInclude(b => b.Product)
                .Where(p => p.Id == productId || (p.IsBundle && p.BundleItems.Any(b => b.ProductId == productId)))
                .OrderBy(p => p.Id)
                .ToListAsync(ct);

            foreach (var p in affected)
                await notifier.ProductAvailabilityChangedAsync(new ProductAvailabilityChangedPayload(p.Id, IsAvailable(p)), ct);
        }
        catch (Exception ex)
        {
            loggers.CreateLogger("Kroren.Menu").LogWarning(ex, "Ürün {ProductId} için ProductAvailabilityChanged gönderilemedi.", productId);
        }
    }
}
