using Kroren.Api.Data.Entities;

namespace Kroren.Api.Features.Menu;

/// <summary>Paket menüye konacak bir ürün: kendisi paket mi.</summary>
public sealed record BundleCandidate(int ProductId, bool IsBundle);

/// <summary>
/// Ürün ekleme ve düzenleme kuralları (CONTRACT Bölüm 1.3, Bölüm 4 madde 28–30). Veritabanına dokunmaz.
/// </summary>
public static class ProductRules
{
    public const int NameMaxLength = 100;
    public const int DescriptionMaxLength = 500;
    public const decimal MinPrice = 0.01m;
    public const decimal MaxPrice = 99_999.99m;

    /// <summary>Fiyat 0,01–99.999,99 ve en fazla 2 ondalık. Sorun yoksa null.</summary>
    public static string? CheckPrice(decimal? price) =>
        price is null || price < MinPrice || price > MaxPrice || decimal.Round(price.Value, 2) != price
            ? "Fiyat 0,01 ile 99.999,99 arasında olmalı ve en fazla 2 ondalık içermeli."
            : null;

    /// <summary>Açıklama: her dil en fazla 500 karakter. Sorun yoksa null.</summary>
    public static string? CheckDescription(LocalizedText? description) =>
        description is not null && new[] { description.Tr, description.En, description.Zh }.Any(t => (t?.Trim().Length ?? 0) > DescriptionMaxLength)
            ? $"Her dildeki açıklama en fazla {DescriptionMaxLength} karakter olabilir."
            : null;

    /// <summary>
    /// Paket içeriği: 2–10 farklı ürün, her biri 1–10 adet; paketin içinde paket ve paketin kendisi olamaz (madde 30).
    /// Paket olmayan üründe içerik boş olmalı. Ürünler bulunamadıysa <paramref name="found"/>'da yer almaz.
    /// </summary>
    public static string? CheckBundle(
        bool isBundle, IReadOnlyList<(int ProductId, int Quantity)> items, IReadOnlyList<BundleCandidate> found, int? selfId)
    {
        if (!isBundle)
            return items.Count == 0 ? null : "Paket olmayan üründe paket içeriği olamaz.";
        if (items.Count is < 2 or > 10)
            return "Paket menüde 2–10 ürün olmalı.";
        if (items.Select(i => i.ProductId).Distinct().Count() != items.Count)
            return "Paket menüde aynı ürün iki kez yer alamaz.";
        if (items.Any(i => i.Quantity is < 1 or > 10))
            return "Paketteki her ürünün adedi 1–10 olmalı.";
        if (selfId is not null && items.Any(i => i.ProductId == selfId))
            return "Paket kendi içinde yer alamaz.";
        if (items.Any(i => found.All(f => f.ProductId != i.ProductId)))
            return "Paketteki ürünlerden biri bulunamadı.";
        if (found.Any(f => f.IsBundle))
            return "Paketin içinde başka paket olamaz.";
        return null;
    }
}
