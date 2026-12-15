using System.Text.Json;
using Kroren.Api.Features.Orders;
using Kroren.Api.Shared.Contract;

namespace Kroren.Tests.Unit.Orders;

/// <summary>Değişiklik kaydının okunur cümleye çevrilmesi (H10).</summary>
public class OrderHistoryTextTests
{
    private static JsonDocument Items(params (int Id, string Name, int Quantity)[] items) =>
        JsonSerializer.SerializeToDocument(
            new { items = items.Select(i => new { orderItemId = i.Id, name = i.Name, quantity = i.Quantity }) },
            JsonSerializerOptions.Web);

    [Fact(DisplayName = "H10 · Satır iptali \"1 × Ayran çıkarıldı\" olarak yazılır")]
    [Trait("Hikaye", "H10"), Trait("Kural", "B4-M10"), Trait("Tur", "Birim")]
    public void LineCancelled_IsRemoved()
    {
        // Verilen / Ne zaman
        var text = OrderHistoryText.Describe(AuditAction.OrderItemsChanged, Items((1, "Ayran", 1)), Items((1, "Ayran", 0)));

        // O zaman
        Assert.Equal("1 × Ayran çıkarıldı", text);
    }

    [Fact(DisplayName = "H10 · Adet azalınca fark çıkarıldı, artınca eklendi olarak yazılır")]
    [Trait("Hikaye", "H10"), Trait("Kural", "B4-M10"), Trait("Tur", "Birim")]
    public void QuantityChanges_AreDescribedAsDifference()
    {
        var text = OrderHistoryText.Describe(AuditAction.OrderItemsChanged,
            Items((1, "Mercimek Çorbası", 2), (2, "Ayran", 1)),
            Items((1, "Mercimek Çorbası", 1), (2, "Ayran", 3)));

        Assert.Equal("1 × Mercimek Çorbası çıkarıldı, 2 × Ayran eklendi", text);
    }

    [Fact(DisplayName = "H10 · Siparişin bir kısmı iptal edilince (aktarılmış satır kalınca) ayrı cümle yazılır")]
    [Trait("Hikaye", "H10"), Trait("Kural", "B4-M35"), Trait("Tur", "Birim")]
    public void PartialCancel_HasOwnText()
    {
        var newValue = JsonSerializer.SerializeToDocument(
            new { status = "Approved", items = new[] { new { orderItemId = 1, name = "Mercimek Çorbası", quantity = 2 } } },
            JsonSerializerOptions.Web);

        var text = OrderHistoryText.Describe(AuditAction.OrderCancelled, null, newValue);

        Assert.Equal("Siparişin ürünleri iptal edildi: 2 × Mercimek Çorbası", text);
    }

    [Fact(DisplayName = "H10 · Tutar değişikliği yoksa amountChange 0,00 olur")]
    [Trait("Hikaye", "H10"), Trait("Kural", "B4-M13"), Trait("Tur", "Birim")]
    public void MissingAmountChange_IsZero()
    {
        Assert.Equal(0.00m, OrderHistoryText.AmountChange(Items((1, "Ayran", 0))));
        Assert.Equal(0.00m, OrderHistoryText.AmountChange(null));
    }
}
