using System.Text.Json;
using System.Text.Json.Serialization;

namespace Kroren.Printer.Receipts;

/// <summary>Fiş türü. Adlar ve sıra backend'deki Shared/Contract/Enums.cs ile aynıdır (CONTRACT Bölüm 8.1).</summary>
public enum PrintJobType
{
    New,
    Update,
    Cancel,
    Transfer,
}

/// <summary>
/// Sunucudan gelen fiş işi. Alanlar CONTRACT Bölüm 8'deki JSON örneğiyle birebir aynıdır.
/// <see cref="OrderId"/> aktarma (<see cref="PrintJobType.Transfer"/>) fişinde boştur: aktarma fişi
/// birden fazla siparişin satırlarını taşıyabilir (CONTRACT 0.6).
/// </summary>
public sealed record PrintJob(
    int Id,
    PrintJobType Type,
    int? OrderId,
    int TableNo,
    int? PreviousTableNo,
    DateTimeOffset CreatedAt,
    IReadOnlyList<PrintJobLine> Lines,
    string? Note);

/// <summary>Fişin bir satırı. Ürün adları yalnızca Türkçe gelir.</summary>
public sealed record PrintJobLine(
    string Name,
    int Quantity,
    int? PreviousQuantity,
    IReadOnlyList<string> RemovedIngredients,
    IReadOnlyList<BundleItem> BundleItems);

/// <summary>Paket menünün içindeki ürün.</summary>
public sealed record BundleItem(string Name, int Quantity);

/// <summary>Sunucunun JSON biçimi: alan adları camelCase, enum'lar metin ("New").</summary>
public static class PrintJobJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };
}
