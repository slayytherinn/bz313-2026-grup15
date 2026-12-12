using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Data.Seed;

/// <summary>
/// Ortak deneme verisi: masalar, menü ve personel (docs/CONTRACT.md Bölüm 9). Yalnızca veri; yazma işi DevelopmentSeeder'da.
/// Deneme parolası ve yöneticinin deneme onay PIN'i yalnızca bu dosyada durur; veritabanına özetleri yazılır.
/// İngilizce ve Çince adlar deneme çevirisidir. Malzeme numaraları (1–3) sözleşmede yoktur, ekiple paylaşılır.
/// Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public static class DevelopmentSeedData
{
    public const int TableCount = 10;
    public const int SampleTableNo = 7;
    public const string SampleTableQrKey = "k7Qm2xR9vLp4Tn8wYb3Hs1";
    public const string DemoPassword = "deneme-parola";
    public const string ManagerDemoApprovalPin = "1234";

    /// <summary>Masalar 1–10, hepsi aktif; kimlik = masa numarası. Masa 7'nin anahtarı sözleşmeden, diğerleri newQrKey ile üretilir.</summary>
    public static List<DiningTable> Tables(Func<string> newQrKey) =>
        Enumerable.Range(1, TableCount)
            .Select(no => new DiningTable { Id = no, No = no, QrKey = no == SampleTableNo ? SampleTableQrKey : newQrKey() })
            .ToList();

    public static List<Category> Categories() =>
    [
        new() { Id = 5, Name = Text("Kampanyalı Menüler", "Set Menus", "套餐"), SortOrder = 0 },
        new() { Id = 1, Name = Text("Çorbalar", "Soups", "汤"), SortOrder = 1 },
        new() { Id = 2, Name = Text("Ana Yemekler", "Main Dishes", "主菜"), SortOrder = 2 },
        new() { Id = 3, Name = Text("İçecekler", "Drinks", "饮料"), SortOrder = 3 },
        new() { Id = 4, Name = Text("Tatlılar", "Desserts", "甜点"), SortOrder = 4 },
    ];

    public static List<Product> Products() =>
    [
        new() { Id = 101, CategoryId = 1, Name = Text("Mercimek Çorbası", "Lentil Soup", "扁豆汤"), Price = 90.00m, IsFeatured = true },
        new() { Id = 201, CategoryId = 3, Name = Text("Ayran", "Ayran", "酸奶饮料"), Price = 35.00m },
        new() { Id = 301, CategoryId = 2, Name = Text("Mantı", "Turkish Dumplings", "土耳其饺子"), Price = 180.00m },
        new() { Id = 302, CategoryId = 2, Name = Text("Tavuk Döner", "Chicken Doner", "鸡肉旋转烤肉"), Price = 160.00m },
        new() { Id = 401, CategoryId = 4, Name = Text("Künefe", "Kunefe", "库纳法"), Price = 120.00m, IsSoldOut = true },
        new() { Id = 501, CategoryId = 5, Name = Text("Döner + Ayran Menü", "Doner + Ayran Set", "烤肉配酸奶饮料套餐"), Price = 199.00m, IsBundle = true },
    ];

    public static List<Ingredient> Ingredients() =>
    [
        new() { Id = 1, ProductId = 101, Name = Text("Limon", "Lemon", "柠檬"), IsRemovable = true },
        new() { Id = 2, ProductId = 301, Name = Text("Yoğurt", "Yogurt", "酸奶"), IsRemovable = true },
        new() { Id = 3, ProductId = 301, Name = Text("Hamur", "Dough", "面皮"), IsRemovable = false },
    ];

    /// <summary>Paket 501 = 1 × Tavuk Döner (302) + 1 × Ayran (201).</summary>
    public static List<BundleItem> BundleItems() =>
    [
        new() { BundleProductId = 501, ProductId = 302, Quantity = 1 },
        new() { BundleProductId = 501, ProductId = 201, Quantity = 1 },
    ];

    public static IReadOnlyList<DemoStaff> StaffMembers { get; } =
    [
        new(1, "yonetici", "Deneme Yönetici", StaffRole.Manager),
        new(2, "kasa1", "Ayşe Kaya", StaffRole.Cashier),
        new(3, "garson1", "Deneme Garson", StaffRole.Waiter),
        new(4, "yazici", "Fiş Yazıcısı", StaffRole.Printer),
    ];

    private static LocalizedText Text(string tr, string en, string zh) => new() { Tr = tr, En = en, Zh = zh };
}

/// <summary>Deneme personelinin tarifi; parola ve PIN özetini DevelopmentSeeder üretir.</summary>
public sealed record DemoStaff(int Id, string Username, string FullName, StaffRole Role);
