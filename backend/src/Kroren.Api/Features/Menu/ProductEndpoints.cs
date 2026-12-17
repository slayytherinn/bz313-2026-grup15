using System.Security.Claims;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Menu;

/// <summary>Yönetim ekranındaki ürün: menüde olmayanlar ve pasif malzemeler dahil.</summary>
public sealed record AdminProductDto(
    int Id,
    int CategoryId,
    LocalizedText Name,
    LocalizedText Description,
    decimal Price,
    string? ImageUrl,
    bool IsOnMenu,
    bool IsSoldOut,
    bool IsFeatured,
    bool IsBundle,
    IReadOnlyList<MenuBundleItemDto> BundleItems,
    IReadOnlyList<string> Allergens,
    IReadOnlyList<AdminIngredientDto> Ingredients);

public sealed record AdminIngredientDto(int Id, LocalizedText Name, bool IsRemovable, bool IsActive);

/// <summary>POST ve PUT gövdesi. Görsel ayrı uçla yüklenir; menü ve "tükendi" işareti ayrı PATCH uçlarıyla değişir.</summary>
public sealed record ProductRequest(
    int? CategoryId,
    LocalizedText? Name,
    LocalizedText? Description,
    decimal? Price,
    bool IsFeatured,
    IReadOnlyList<string>? Allergens,
    bool IsBundle,
    IReadOnlyList<BundleItemRequest>? BundleItems);

public sealed record BundleItemRequest(int ProductId, int Quantity);

/// <summary>
/// Ürün yönetimi (yalnızca Manager; CONTRACT Bölüm 5.4). Ürün silinmez, menüden kaldırılır.
/// Fiyat değişikliği PriceChanged kaydı üretir; verilmiş siparişlerin fiyatı değişmez (madde 6).
/// </summary>
public static class ProductEndpoints
{
    public static async Task<IResult> ListAsync(AppDbContext db, CancellationToken ct)
    {
        var products = await Query(db).OrderBy(p => p.CategoryId).ThenBy(p => p.Id).ToListAsync(ct);
        return Results.Ok(products.Select(ToDto).ToList());
    }

    public static async Task<IResult> CreateAsync(ProductRequest request, AppDbContext db, CancellationToken ct)
    {
        if (await CheckAsync(db, request, selfId: null, ct) is { } problem)
            return problem;

        var product = new Product { Name = Clean(request.Name!) };
        Apply(product, request);
        db.Products.Add(product);
        await db.SaveChangesAsync(ct);

        var dto = ToDto(await Query(db).SingleAsync(p => p.Id == product.Id, ct));
        return Results.Created($"/api/products/{product.Id}", dto);
    }

    public static async Task<IResult> UpdateAsync(
        int id, ProductRequest request, ClaimsPrincipal user, AppDbContext db, TimeProvider time, CancellationToken ct)
    {
        var product = await db.Products.Include(p => p.BundleItems).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
            return ApiProblems.Create(404, ErrorCodes.NotFound, "Ürün bulunamadı.");
        if (await CheckAsync(db, request, selfId: id, ct) is { } problem)
            return problem;

        // Başka bir paketin içindeki ürün pakete çevrilemez (madde 30: paketin içinde paket olamaz).
        if (request.IsBundle && !product.IsBundle && await db.Set<BundleItem>().AnyAsync(b => b.ProductId == id, ct))
            return Invalid("Bu ürün bir paket menünün içinde; pakete çevrilemez.");

        var oldPrice = product.Price;
        Apply(product, request);
        if (oldPrice != product.Price)
        {
            db.AuditLogs.Add(new AuditLog
            {
                At = time.GetUtcNow(),
                StaffId = int.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!),
                EntityType = nameof(Product),
                EntityId = id,
                Action = AuditAction.PriceChanged,
                OldValue = Json(new { price = oldPrice }),
                NewValue = Json(new { price = product.Price }),
            });
        }
        await db.SaveChangesAsync(ct);

        return Results.Ok(ToDto(await Query(db).SingleAsync(p => p.Id == id, ct)));
    }

    private static async Task<IResult?> CheckAsync(AppDbContext db, ProductRequest request, int? selfId, CancellationToken ct)
    {
        if (CategoryEndpoints.CheckName(request.Name) is { } nameProblem)
            return Invalid(nameProblem);
        if (ProductRules.CheckDescription(request.Description) is { } descriptionProblem)
            return Invalid(descriptionProblem);
        if (ProductRules.CheckPrice(request.Price) is { } priceProblem)
            return Invalid(priceProblem);
        if (request.CategoryId is not { } categoryId || !await db.Categories.AnyAsync(c => c.Id == categoryId, ct))
            return Invalid("Kategori bulunamadı.");

        var items = (request.BundleItems ?? []).Select(b => (b.ProductId, b.Quantity)).ToList();
        var ids = items.Select(i => i.ProductId).ToList();
        var found = await db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new BundleCandidate(p.Id, p.IsBundle))
            .ToListAsync(ct);
        return ProductRules.CheckBundle(request.IsBundle, items, found, selfId) is { } bundleProblem ? Invalid(bundleProblem) : null;
    }

    private static void Apply(Product product, ProductRequest request)
    {
        product.CategoryId = request.CategoryId!.Value;
        product.Name = Clean(request.Name!);
        product.Description = Clean(request.Description ?? new LocalizedText());
        product.Price = request.Price!.Value;
        product.IsFeatured = request.IsFeatured;
        product.Allergens = (request.Allergens ?? []).Select(a => a.Trim()).Where(a => a.Length > 0).Distinct().ToArray();
        product.IsBundle = request.IsBundle;

        // Paket içeriği güncellenir: aynı ürün varsa adedi değişir, listede olmayan çıkar, yeni olan eklenir.
        var wanted = (request.BundleItems ?? []).ToDictionary(b => b.ProductId, b => b.Quantity);
        product.BundleItems.RemoveAll(b => !wanted.ContainsKey(b.ProductId));
        foreach (var (productId, quantity) in wanted)
        {
            if (product.BundleItems.FirstOrDefault(b => b.ProductId == productId) is { } existing)
                existing.Quantity = quantity;
            else
                product.BundleItems.Add(new BundleItem { ProductId = productId, Quantity = quantity });
        }
    }

    internal static IQueryable<Product> Query(AppDbContext db) =>
        db.Products.AsNoTracking().AsSplitQuery()
            .Include(p => p.Ingredients)
            .Include(p => p.BundleItems).ThenInclude(b => b.Product);

    internal static AdminProductDto ToDto(Product p) => new(
        p.Id, p.CategoryId, p.Name, p.Description, p.Price, p.ImageUrl, p.IsOnMenu, p.IsSoldOut, p.IsFeatured, p.IsBundle,
        p.BundleItems.OrderBy(b => b.ProductId).Select(b => new MenuBundleItemDto(b.ProductId, b.Product.Name, b.Quantity)).ToList(),
        p.Allergens,
        p.Ingredients.OrderBy(i => i.Id).Select(i => new AdminIngredientDto(i.Id, i.Name, i.IsRemovable, i.IsActive)).ToList());

    private static LocalizedText Clean(LocalizedText text) =>
        new() { Tr = text.Tr?.Trim() ?? "", En = text.En?.Trim() ?? "", Zh = text.Zh?.Trim() ?? "" };

    internal static JsonDocument Json(object value) => JsonSerializer.SerializeToDocument(value, JsonSerializerOptions.Web);

    private static IResult Invalid(string detail) =>
        ApiProblems.Create(400, ErrorCodes.ValidationFailed, "İstek geçersiz.", detail: detail);
}
