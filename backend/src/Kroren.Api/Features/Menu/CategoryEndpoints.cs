using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Menu;

/// <summary>GET /api/categories öğesi; POST ve PUT yanıtı.</summary>
public sealed record CategoryDto(int Id, LocalizedText Name, int SortOrder);

/// <summary>POST ve PUT gövdesi: { name: { tr, en, zh }, sortOrder }.</summary>
public sealed record CategoryRequest(LocalizedText? Name, int? SortOrder);

/// <summary>
/// Kategori yönetimi (yalnızca Manager; CONTRACT Bölüm 5.4). Ad: tr zorunlu, her dil en fazla 100 karakter (Bölüm 1.3).
/// Kategori silinmez; menüde görünmesini istemeyen yönetici ürünleri menüden kaldırır.
/// </summary>
public static class CategoryEndpoints
{
    public const int NameMaxLength = 100;

    public static async Task<IResult> ListAsync(AppDbContext db, CancellationToken ct) =>
        Results.Ok(await db.Categories.AsNoTracking()
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
            .Select(c => new CategoryDto(c.Id, c.Name, c.SortOrder))
            .ToListAsync(ct));

    public static async Task<IResult> CreateAsync(CategoryRequest request, AppDbContext db, CancellationToken ct)
    {
        if (Check(request) is { } problem)
            return problem;

        var category = new Category { Name = Clean(request.Name!), SortOrder = request.SortOrder!.Value };
        db.Categories.Add(category);
        await db.SaveChangesAsync(ct);

        var dto = new CategoryDto(category.Id, category.Name, category.SortOrder);
        return Results.Created($"/api/categories/{category.Id}", dto);
    }

    public static async Task<IResult> UpdateAsync(int id, CategoryRequest request, AppDbContext db, CancellationToken ct)
    {
        if (Check(request) is { } problem)
            return problem;

        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (category is null)
            return ApiProblems.Create(404, ErrorCodes.NotFound, "Kategori bulunamadı.");

        category.Name = Clean(request.Name!);
        category.SortOrder = request.SortOrder!.Value;
        await db.SaveChangesAsync(ct);

        return Results.Ok(new CategoryDto(category.Id, category.Name, category.SortOrder));
    }

    /// <summary>Ad ve sıra numarası kuralları; sorun yoksa null.</summary>
    public static IResult? Check(CategoryRequest request)
    {
        if (CheckName(request.Name) is { } message)
            return ApiProblems.Create(400, ErrorCodes.ValidationFailed, "İstek geçersiz.", detail: message);
        if (request.SortOrder is null)
            return ApiProblems.Create(400, ErrorCodes.ValidationFailed, "İstek geçersiz.", detail: "Sıra numarası zorunludur.");
        return null;
    }

    /// <summary>tr zorunlu (boşluk sayılmaz); her dil en fazla 100 karakter. Sorun yoksa null.</summary>
    public static string? CheckName(LocalizedText? name)
    {
        if (name is null || string.IsNullOrWhiteSpace(name.Tr))
            return "Türkçe ad zorunludur.";
        if (new[] { name.Tr, name.En, name.Zh }.Any(t => (t?.Trim().Length ?? 0) > NameMaxLength))
            return $"Her dildeki ad en fazla {NameMaxLength} karakter olabilir.";
        return null;
    }

    private static LocalizedText Clean(LocalizedText name) =>
        new() { Tr = name.Tr.Trim(), En = name.En?.Trim() ?? "", Zh = name.Zh?.Trim() ?? "" };
}
