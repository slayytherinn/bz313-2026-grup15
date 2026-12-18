using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Features.Common;
using Kroren.Api.Shared.Contract;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Menu;

public static class ProductImageEndpoints
{
    private const long MaxFileSizeBytes = 2 * 1024 * 1024; // 2 MB

    private static readonly byte[] JpegSignature = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public static IEndpointRouteBuilder MapProductImageEndpoints(this IEndpointRouteBuilder api)
    {
        // "api" grubu zaten /api önekiyle geldiği için burada /products/... yazıyoruz.
        api.MapPost("/products/{id:int}/image", UploadImageAsync)
            .RequireAuthorization(AuthPolicies.ManagerOnly)
            .DisableAntiforgery();

        return api;
    }

    private static async Task<IResult> UploadImageAsync(
        int id,
        IFormFile? file,
        AppDbContext db,
        IWebHostEnvironment env,
        CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return ApiProblems.Create(
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidationFailed,
                "Geçersiz dosya.",
                detail: "Görsel dosyası (file) zorunludur ve boş olamaz.");
        }

        if (file.Length > MaxFileSizeBytes)
        {
            return ApiProblems.Create(
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidationFailed,
                "Dosya boyutu sınırı aşıldı.",
                detail: "Ürün görseli en fazla 2 MB olabilir.");
        }

        var extension = await DetectImageExtensionAsync(file, ct);
        if (extension is null)
        {
            return ApiProblems.Create(
                StatusCodes.Status400BadRequest,
                ErrorCodes.ValidationFailed,
                "Desteklenmeyen dosya türü.",
                detail: "Yalnızca JPEG veya PNG görseller kabul edilir.");
        }

        var product = await db.Set<Product>().FirstOrDefaultAsync(p => p.Id == id, ct);
        if (product is null)
        {
            return ApiProblems.Create(
                StatusCodes.Status404NotFound,
                ErrorCodes.NotFound,
                "Ürün bulunamadı.",
                detail: $"ID {id} olan ürün bulunamadı.");
        }

        var webRoot = env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot");
        var targetDir = Path.Combine(webRoot, "images", "products");
        Directory.CreateDirectory(targetDir);

        var fileName = $"{id}{extension}";
        var filePath = Path.Combine(targetDir, fileName);

        await using (var stream = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(stream, ct);
        }

        var imageUrl = $"/images/products/{fileName}";
        product.ImageUrl = imageUrl;
        await db.SaveChangesAsync(ct);

        return Results.Ok(new ProductImageResponse(imageUrl));
    }

    private static async Task<string?> DetectImageExtensionAsync(IFormFile file, CancellationToken ct)
    {
        var header = new byte[8];
        await using var stream = file.OpenReadStream();
        var bytesRead = await stream.ReadAsync(header, ct);

        if (bytesRead >= JpegSignature.Length && header.AsSpan(0, JpegSignature.Length).SequenceEqual(JpegSignature))
        {
            return ".jpg";
        }

        if (bytesRead >= PngSignature.Length && header.AsSpan(0, PngSignature.Length).SequenceEqual(PngSignature))
        {
            return ".png";
        }

        return null;
    }
}

public sealed record ProductImageResponse(string ImageUrl);