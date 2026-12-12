using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Adisyon ve sipariş testleri için örnek kayıtlar (docs/CONTRACT.md Bölüm 9: Masa 7, 2 Mercimek + 1 Ayran = 215,00 TL).
/// Her çağrı yeni nesne verir; testler masa numarasını kendisi seçer, böylece aynı veritabanında çakışmaz.
/// </summary>
internal static class OrderTestData
{
    // Sabit zaman (sözleşme Bölüm 1'deki örnek): 6 Aralık 2026, 16.42 UTC.
    public static readonly DateTimeOffset At = new(2026, 12, 6, 16, 42, 0, TimeSpan.Zero);

    private static LocalizedText Tr(string text) => new() { Tr = text };

    /// <summary>Verilen masada açık adisyon.</summary>
    public static Bill OpenBill(DiningTable table) => new() { Table = table, OpenedAt = At };

    /// <summary>Müşterinin gönderdiği, onay bekleyen sipariş (personel alanları boş).</summary>
    public static Order PendingOrder(Bill bill, string idempotencyKey) => new()
    {
        Bill = bill,
        CreatedAt = At,
        IdempotencyKey = idempotencyKey,
    };

    /// <summary>Kasiyer tarafından onaylanmış sipariş.</summary>
    public static Order ApprovedOrder(Bill bill, Staff cashier, string idempotencyKey) => new()
    {
        Bill = bill,
        Status = OrderStatus.Approved,
        CreatedAt = At,
        DecidedAt = At.AddMinutes(2),
        DecidedBy = cashier,
        IdempotencyKey = idempotencyKey,
    };

    public static Staff Cashier(string username) => new()
    {
        Username = username,
        FullName = "Ayşe Kasiyer",
        Role = StaffRole.Cashier,
        PasswordHash = "test-ozet",
    };

    /// <summary>101 Mercimek Çorbası, 90,00 TL; çıkarılabilir malzemesi Limon.</summary>
    public static Product Mercimek()
    {
        var product = new Product
        {
            Category = new Category { Name = Tr("Çorbalar"), SortOrder = 1 },
            Name = Tr("Mercimek Çorbası"),
            Price = 90.00m,
        };
        product.Ingredients.Add(new Ingredient { Name = Tr("Limon") });
        return product;
    }

    /// <summary>Sipariş satırı: ad ve fiyat sipariş anında üründen kopyalanır (sözleşme Bölüm 4, madde 6).</summary>
    public static OrderItem Item(Order order, Product product, int quantity) => new()
    {
        Order = order,
        Bill = order.Bill,
        Product = product,
        ProductNameTr = product.Name.Tr,
        UnitPrice = product.Price,
        Quantity = quantity,
    };
}
