using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Menu;

/// <summary>GET /api/public/menu yanıtı (CONTRACT Bölüm 5.1).</summary>
public sealed record MenuResponse(IReadOnlyList<MenuCategoryDto> Categories);

public sealed record MenuCategoryDto(int Id, LocalizedText Name, int SortOrder, IReadOnlyList<MenuProductDto> Products);

public sealed record MenuProductDto(
    int Id,
    LocalizedText Name,
    LocalizedText Description,
    decimal Price,
    string? ImageUrl,
    bool IsAvailable,
    bool IsFeatured,
    bool IsBundle,
    IReadOnlyList<MenuBundleItemDto> BundleItems,
    IReadOnlyList<string> Allergens,
    IReadOnlyList<MenuIngredientDto> Ingredients);

public sealed record MenuBundleItemDto(int ProductId, LocalizedText Name, int Quantity);

public sealed record MenuIngredientDto(int Id, LocalizedText Name, bool IsRemovable);

/// <summary>
/// Müşteri menüsü (H1). Yalnızca menüdeki ürünler (IsOnMenu) ve aktif malzemeler gelir; kategoriler SortOrder sırasıyla.
/// Tükenmiş ürün ya da içinde tükenmiş ürün olan paket isAvailable = false gelir; sipariş gönderme de aynı kuralı uygular.
/// İlk sürüm: Esra Acar (#168).
/// </summary>
public static class PublicMenuEndpoint
{
    public static async Task<IResult> GetAsync(AppDbContext db, CancellationToken ct)
    {
        var categories = await db.Categories
            .AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Products.Where(p => p.IsOnMenu))
                .ThenInclude(p => p.Ingredients.Where(i => i.IsActive))
            .Include(c => c.Products.Where(p => p.IsOnMenu))
                .ThenInclude(p => p.BundleItems).ThenInclude(b => b.Product)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
            .ToListAsync(ct);

        var response = new MenuResponse(categories.Select(c => new MenuCategoryDto(
            c.Id, c.Name, c.SortOrder, c.Products.OrderBy(p => p.Id).Select(ToDto).ToList())).ToList());
        return Results.Ok(response);
    }

    private static MenuProductDto ToDto(Product p) => new(
        p.Id,
        p.Name,
        p.Description,
        p.Price,
        p.ImageUrl,
        IsAvailable(p),
        p.IsFeatured,
        p.IsBundle,
        p.BundleItems.OrderBy(b => b.ProductId).Select(b => new MenuBundleItemDto(b.ProductId, b.Product.Name, b.Quantity)).ToList(),
        p.Allergens,
        // Paketlerde malzeme çıkarma yoktur (madde 30).
        p.IsBundle ? [] : p.Ingredients.OrderBy(i => i.Id).Select(i => new MenuIngredientDto(i.Id, i.Name, i.IsRemovable)).ToList());

    /// <summary>Sipariş gönderme ile aynı kural: tükenmemiş; paketse içindeki her ürün menüde ve tükenmemiş.</summary>
    private static bool IsAvailable(Product p) =>
        !p.IsSoldOut && (!p.IsBundle || p.BundleItems.All(b => b.Product.IsOnMenu && !b.Product.IsSoldOut));
}
