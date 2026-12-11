using Kroren.Api.Data.Entities;
using Kroren.Tests.Infrastructure;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Menü tablolarının (categories, products, ingredients, bundle_items) kısıtları (docs/CONTRACT.md Bölüm 3).
/// Testler aynı veritabanını paylaşır; her test kendi kategori ve ürünlerini oluşturur.
/// </summary>
public class MenuConstraintsTests(KrorenApiFactory factory) : DataTestBase(factory)
{
    private static LocalizedText Tr(string text) => new() { Tr = text };

    // Sözleşme Bölüm 9'daki değerlerle ürün; her ürün kendi kategorisiyle gelir.
    private static Product NewProduct(string name, decimal price, bool isBundle = false) => new()
    {
        Category = new Category { Name = Tr("Çorbalar"), SortOrder = 1 },
        Name = Tr(name),
        Price = price,
        IsBundle = isBundle,
    };

    [Fact(DisplayName = "B3-Category · Türkçe adı boş kategori yazılamaz")]
    [Trait("Kural", "B3-Category"), Trait("Tur", "Entegrasyon")]
    public async Task CategoryWithoutTurkishName_IsRejected()
    {
        // Verilen ve Ne zaman: yalnızca İngilizce adı olan kategori kaydedilince
        var db = NewDb();
        db.Categories.Add(new Category { Name = new LocalizedText { En = "Soups" }, SortOrder = 1 });

        // O zaman: Türkçe ad kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ck_categories_name_tr");
    }
    
    [Fact(DisplayName = "B3-Category · tr anahtarı hiç olmayan ad (doğrudan SQL ile) yazılamaz")]
    [Trait("Kural", "B3-Category"), Trait("Tur", "Entegrasyon")]
    public async Task CategoryNameWithoutTrKey_IsRejected()
    {
        // Verilen ve Ne zaman: adında yalnızca "en" anahtarı olan (tr anahtarı yok) kategori SQL ile yazılınca
        var db = NewDb();

        // O zaman: Türkçe ad kuralı reddeder (tr yoksa ->> NULL döner; coalesce onu boş metne çevirir)
        await ConstraintAssert.SqlRejectedByAsync(db,
            $"INSERT INTO categories (name, sort_order) VALUES ('{{\"en\": \"Soup\"}}', 1)",
            "ck_categories_name_tr");
    }

    [Fact(DisplayName = "B3-Product · Türkçe adı boş ürün yazılamaz")]
    [Trait("Kural", "B3-Product"), Trait("Tur", "Entegrasyon")]
    public async Task ProductWithoutTurkishName_IsRejected()
    {
        // Verilen ve Ne zaman: Türkçe adı boş ürün kaydedilince
        var db = NewDb();
        db.Products.Add(NewProduct("", 90.00m));

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_products_name_tr");
    }

    [Fact(DisplayName = "B3-Product · Sınır: fiyatı 0,00 TL olan ürün yazılamaz")]
    [Trait("Kural", "B3-Product"), Trait("Tur", "Entegrasyon")]
    public async Task ProductPriceZero_IsRejected()
    {
        // Verilen ve Ne zaman: fiyatı 0,00 TL olan Ayran kaydedilince
        var db = NewDb();
        db.Products.Add(NewProduct("Ayran", 0.00m));

        // O zaman: "fiyat sıfırdan büyük" kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ck_products_price_positive");
    }

    [Fact(DisplayName = "B3-Product · Sınır: fiyatı 0,01 TL olan ürün yazılır")]
    [Trait("Kural", "B3-Product"), Trait("Tur", "Entegrasyon")]
    public async Task ProductPriceOneKurus_IsAccepted()
    {
        // Verilen ve Ne zaman: fiyatı 0,01 TL olan ürün kaydedilince
        var db = NewDb();
        var product = NewProduct("Deneme Ürün", 0.01m);
        db.Products.Add(product);
        await db.SaveChangesAsync();

        // O zaman: fiyat aynen okunur
        var price = NewDb().Products.Where(p => p.Id == product.Id).Select(p => p.Price).Single();
        Assert.Equal(0.01m, price);
    }

    [Fact(DisplayName = "B3-Product · Menüden kaldırılan ürün (IsOnMenu = false) false olarak yazılır")]
    [Trait("Kural", "B3-Product"), Trait("Tur", "Entegrasyon")]
    public async Task ProductOffMenu_IsWrittenAsFalse()
    {
        // Verilen ve Ne zaman: menüden kaldırılmış Künefe kaydedilince
        var db = NewDb();
        var product = NewProduct("Künefe", 120.00m);
        product.IsOnMenu = false;
        db.Products.Add(product);
        await db.SaveChangesAsync();

        // O zaman: veritabanında false durur (veritabanı varsayılanı true'ya dönmez)
        var isOnMenu = NewDb().Products.Where(p => p.Id == product.Id).Select(p => p.IsOnMenu).Single();
        Assert.False(isOnMenu);
    }

    [Fact(DisplayName = "B3-Ingredient · Türkçe adı boş malzeme yazılamaz")]
    [Trait("Kural", "B3-Ingredient"), Trait("Tur", "Entegrasyon")]
    public async Task IngredientWithoutTurkishName_IsRejected()
    {
        // Verilen: Mercimek Çorbası
        var db = NewDb();
        var soup = NewProduct("Mercimek Çorbası", 90.00m);
        db.Products.Add(soup);
        await db.SaveChangesAsync();

        // Ne zaman: Türkçe adı boş bir malzeme eklenince
        db.Ingredients.Add(new Ingredient { ProductId = soup.Id, Name = new LocalizedText { En = "Lemon" } });

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_ingredients_name_tr");
    }

    [Theory(DisplayName = "B3-BundleItem · Sınır dışı: paket içeriğinde 0 ve 11 adet yazılamaz")]
    [Trait("Kural", "B3-BundleItem"), Trait("Tur", "Entegrasyon")]
    [InlineData(0)]
    [InlineData(11)]
    public async Task BundleItemQuantityOutOfRange_IsRejected(int quantity)
    {
        // Verilen: Döner + Ayran Menü (paket) ve Ayran
        var db = NewDb();
        var menu = NewProduct("Döner + Ayran Menü", 199.00m, isBundle: true);
        var ayran = NewProduct("Ayran", 35.00m);
        db.Products.AddRange(menu, ayran);
        await db.SaveChangesAsync();

        // Ne zaman: pakete sınır dışı adetle Ayran eklenince
        db.BundleItems.Add(new BundleItem { BundleProductId = menu.Id, ProductId = ayran.Id, Quantity = quantity });

        // O zaman: adet kuralı reddeder
        await ConstraintAssert.RejectedByAsync(db, "ck_bundle_items_quantity");
    }

    [Theory(DisplayName = "B3-BundleItem · Sınır: paket içeriğinde 1 ve 10 adet yazılır")]
    [Trait("Kural", "B3-BundleItem"), Trait("Tur", "Entegrasyon")]
    [InlineData(1)]
    [InlineData(10)]
    public async Task BundleItemQuantityInRange_IsAccepted(int quantity)
    {
        // Verilen: Döner + Ayran Menü (paket) ve Tavuk Döner
        var db = NewDb();
        var menu = NewProduct("Döner + Ayran Menü", 199.00m, isBundle: true);
        var doner = NewProduct("Tavuk Döner", 160.00m);
        db.Products.AddRange(menu, doner);
        await db.SaveChangesAsync();

        // Ne zaman: pakete sınırdaki adetle Tavuk Döner eklenince
        db.BundleItems.Add(new BundleItem { BundleProductId = menu.Id, ProductId = doner.Id, Quantity = quantity });
        await db.SaveChangesAsync();

        // O zaman: paket içeriği veritabanında
        Assert.True(NewDb().BundleItems.Any(b => b.BundleProductId == menu.Id && b.Quantity == quantity));
    }

    [Fact(DisplayName = "B3-BundleItem · Paket kendini içeremez")]
    [Trait("Kural", "B3-BundleItem"), Trait("Tur", "Entegrasyon")]
    public async Task BundleContainingItself_IsRejected()
    {
        // Verilen: Döner + Ayran Menü (paket)
        var db = NewDb();
        var menu = NewProduct("Döner + Ayran Menü", 199.00m, isBundle: true);
        db.Products.Add(menu);
        await db.SaveChangesAsync();

        // Ne zaman: paket kendi içine eklenince
        db.BundleItems.Add(new BundleItem { BundleProductId = menu.Id, ProductId = menu.Id, Quantity = 1 });

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_bundle_items_not_self");
    }
}
