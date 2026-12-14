using System.Text.Json;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Orders;

/// <summary>
/// Fiş işinin basılacak hâli: PrintJob nesnesi (CONTRACT Bölüm 8, 8.1). Fiş Türkçe basılır; fiyat yazmaz.
/// Fiş programı bu nesneyi PrintJobCreated olayıyla ve GET /api/print-jobs ile alır.
/// </summary>
public static class PrintJobPayloads
{
    /// <summary>Onaylanan siparişin "New" fişi: iptal edilmemiş bütün satırlar.</summary>
    public static object NewOrder(int printJobId, Order order, int tableNo, DateTimeOffset createdAt) => new
    {
        id = printJobId,
        type = nameof(PrintJobType.New),
        orderId = order.Id,
        tableNo,
        previousTableNo = (int?)null,
        createdAt = createdAt.UtcDateTime, // örnek senaryodaki gibi "Z" ile yazılır
        lines = order.Items
            .Where(i => !i.IsCancelled)
            .OrderBy(i => i.Id)
            .Select(i => new
            {
                name = i.ProductNameTr,
                quantity = i.Quantity,
                previousQuantity = (int?)null,
                removedIngredients = i.RemovedIngredients.Select(r => r.Ingredient.Name.Tr).ToArray(),
                bundleItems = i.Product.BundleItems
                    .Select(b => new { name = b.Product.Name.Tr, quantity = b.Quantity })
                    .ToArray(),
            })
            .ToArray(),
        note = order.CustomerNote,
    };

    /// <summary>
    /// Masa aktarma fişi: "MASA DEĞİŞİKLİĞİ: Masa 3 → Masa 5". Siparişe bağlı değildir (orderId = null);
    /// satırlar aktarılan adetlerdir (Bölüm 8.1).
    /// </summary>
    public static object Transfer(
        int printJobId, int fromTableNo, int toTableNo, DateTimeOffset createdAt,
        IEnumerable<(OrderItem Item, int Quantity)> lines) => new
    {
        id = printJobId,
        type = nameof(PrintJobType.Transfer),
        orderId = (int?)null,
        tableNo = toTableNo,
        previousTableNo = fromTableNo,
        createdAt = createdAt.UtcDateTime,
        lines = lines
            .OrderBy(l => l.Item.Id)
            .Select(l => new
            {
                name = l.Item.ProductNameTr,
                quantity = l.Quantity,
                previousQuantity = (int?)null,
                removedIngredients = l.Item.RemovedIngredients.Select(r => r.Ingredient.Name.Tr).ToArray(),
                bundleItems = l.Item.Product.BundleItems
                    .Select(b => new { name = b.Product.Name.Tr, quantity = b.Quantity })
                    .ToArray(),
            })
            .ToArray(),
        note = (string?)null,
    };

    public static JsonDocument ToJson(object payload) =>
        JsonSerializer.SerializeToDocument(payload, JsonSerializerOptions.Web);
}
