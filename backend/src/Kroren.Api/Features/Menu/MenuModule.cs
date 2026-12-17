using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Menu;

public sealed record MenuProductResponse(
    int Id,
    int CategoryId,
    LocalizedText Name,
    LocalizedText Description,
    decimal Price,
    bool IsSoldOut,
    bool IsBundle,
    string? ImageUrl,
    bool IsFeatured,
    string[] Allergens
);

public sealed record MenuCategoryResponse(
    int Id,
    LocalizedText Name,
    int SortOrder,
    List<MenuProductResponse> Products
);

/// <summary>
/// Müşteri menüsü ve menü yönetimi uç noktaları.
/// </summary>
public static class MenuModule
{
    public static IServiceCollection AddMenuFeature(this IServiceCollection services)
    {
        return services;
    }

    public static IEndpointRouteBuilder MapMenuEndpoints(this IEndpointRouteBuilder api)
    {
        // "api" grubu zaten /api önekiyle gelir, o yüzden /public/menu yazıyoruz.
        var publicMenu = api.MapGroup("/public/menu");

        publicMenu.MapGet("/", async (AppDbContext db, CancellationToken ct) =>
        {
            var categories = await db.Set<Category>()
                .AsNoTracking()
                .OrderBy(c => c.SortOrder)
                .Select(c => new MenuCategoryResponse(
                    c.Id,
                    c.Name,
                    c.SortOrder,
                    c.Products
                        .Where(p => p.IsOnMenu)
                        .Select(p => new MenuProductResponse(
                            p.Id,
                            p.CategoryId,
                            p.Name,
                            p.Description,
                            p.Price,
                            p.IsSoldOut,
                            p.IsBundle,
                            p.ImageUrl,
                            p.IsFeatured,
                            p.Allergens
                        ))
                        .ToList()
                ))
                .ToListAsync(ct);

            return Results.Ok(categories);
        });
        // NOT: PR #50 (AuthPolicies) main'e birleşince yukarıdaki endpoint'e
        // .RequireAuthorization(AuthPolicies.TableSession) eklenecek.

        return api;
    }
}
