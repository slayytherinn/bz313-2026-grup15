using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Menu;

public sealed record CreateIngredientRequest(LocalizedText? Name, bool? IsRemovable);
public sealed record UpdateIngredientRequest(LocalizedText? Name, bool? IsRemovable, bool? IsActive);
public sealed record IngredientDto(int Id, int ProductId, LocalizedText Name, bool IsRemovable, bool IsActive);

/// <summary>
/// Malzeme yönetimi (yalnızca Manager; CONTRACT Bölüm 5.4, madde 30).
/// Malzeme silinmez, IsActive = false yapılır. Paket menüye malzeme eklenmez.
/// </summary>
public static class IngredientEndpoints
{
    private const int MaxNameLength = 100;

    public static IEndpointRouteBuilder MapIngredientEndpoints(this IEndpointRouteBuilder api)
    {
        // "api" grubu zaten /api önekiyle geldiği için burada /products/... ve /ingredients/... yazıyoruz.
        api.MapPost("/products/{id:int}/ingredients", CreateAsync).RequireAuthorization(AuthPolicies.ManagerOnly);
        api.MapPut("/ingredients/{id:int}", UpdateAsync).RequireAuthorization(AuthPolicies.ManagerOnly);
        return api;
    }

    private static async Task<IResult> CreateAsync(
        int id, CreateIngredientRequest? request, AppDbContext db, CancellationToken ct)
    {
        if (request is null || !TryCleanName(request.Name, out var name))
            return InvalidName();

        var product = await db.Set<Product>().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
            return ApiProblems.Create(StatusCodes.Status404NotFound, ErrorCodes.NotFound,
                "Ürün bulunamadı.", detail: $"ID {id} olan ürün bulunamadı.");

        if (product.IsBundle)
            return ApiProblems.Create(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed,
                "Paket menüye malzeme eklenemez.", detail: "Paket menülerde malzeme çıkarma yoktur.");

        var ingredient = new Ingredient
        {
            ProductId = product.Id,
            Name = name!,
            IsRemovable = request.IsRemovable ?? true,
        };
        db.Set<Ingredient>().Add(ingredient);
        await db.SaveChangesAsync(ct);

        return Results.Json(ToDto(ingredient), statusCode: StatusCodes.Status201Created);
    }

    private static async Task<IResult> UpdateAsync(
        int id, UpdateIngredientRequest? request, AppDbContext db, CancellationToken ct)
    {
        if (request is null || (request.Name is null && request.IsRemovable is null && request.IsActive is null))
            return ApiProblems.Create(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed,
                "Değiştirilecek alan yok.", detail: "name, isRemovable veya isActive alanlarından en az biri gönderilmelidir.");

        LocalizedText? name = null;
        if (request.Name is not null && !TryCleanName(request.Name, out name))
            return InvalidName();

        var ingredient = await db.Set<Ingredient>().FirstOrDefaultAsync(i => i.Id == id, ct);
        if (ingredient is null)
            return ApiProblems.Create(StatusCodes.Status404NotFound, ErrorCodes.NotFound,
                "Malzeme bulunamadı.", detail: $"ID {id} olan malzeme bulunamadı.");

        if (name is not null) ingredient.Name = name;
        if (request.IsRemovable is not null) ingredient.IsRemovable = request.IsRemovable.Value;
        if (request.IsActive is not null) ingredient.IsActive = request.IsActive.Value;
        await db.SaveChangesAsync(ct);

        return Results.Ok(ToDto(ingredient));
    }

    /// <summary>tr zorunlu; her dil en fazla 100 karakter (CONTRACT 1.3, ürün ve kategori adıyla aynı).</summary>
    private static bool TryCleanName(LocalizedText? name, out LocalizedText? cleaned)
    {
        cleaned = null;
        if (name is null || string.IsNullOrWhiteSpace(name.Tr))
            return false;

        var tr = name.Tr.Trim();
        var en = (name.En ?? "").Trim();
        var zh = (name.Zh ?? "").Trim();
        if (tr.Length > MaxNameLength || en.Length > MaxNameLength || zh.Length > MaxNameLength)
            return false;

        cleaned = new LocalizedText { Tr = tr, En = en, Zh = zh };
        return true;
    }

    private static IResult InvalidName() =>
        ApiProblems.Create(StatusCodes.Status400BadRequest, ErrorCodes.ValidationFailed,
            "Malzeme adı geçersiz.", detail: "name.tr zorunludur; her dildeki ad en fazla 100 karakter olabilir.");

    private static IngredientDto ToDto(Ingredient i) => new(i.Id, i.ProductId, i.Name, i.IsRemovable, i.IsActive);
}