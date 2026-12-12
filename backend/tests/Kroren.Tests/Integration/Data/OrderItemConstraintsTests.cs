using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using static Kroren.Tests.Integration.Data.OrderTestData;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Sipariş satırı (order_items) ve çıkarılan malzeme (order_item_removed_ingredients) tablolarının kısıtları
/// (docs/CONTRACT.md Bölüm 3). Testler aynı veritabanını paylaşır; her test kendi masasını oluşturur.
/// </summary>
public class OrderItemConstraintsTests(KrorenApiFactory factory) : DataTestBase(factory)
{
    [Fact(DisplayName = "B3-OrderItem · H2 örneği: Masa 7'nin 2 Mercimek siparişi sipariş anındaki ad ve fiyatla yazılır")]
    [Trait("Kural", "B3-OrderItem"), Trait("Kural", "B4-M6"), Trait("Tur", "Entegrasyon")]
    public async Task ItemKeepsNameAndPriceAtOrderTime()
    {
        // Verilen: Masa 7'nin siparişinde 2 Mercimek Çorbası (90,00 TL)
        var db = NewDb();
        var mercimek = Mercimek();
        var item = Item(PendingOrder(OpenBill(TestValues.Table(7)), "siparis-207"), mercimek, quantity: 2);
        db.OrderItems.Add(item);
        await db.SaveChangesAsync();

        // Ne zaman: ürünün fiyatı ve adı sonradan değişince
        mercimek.Price = 95.00m;
        mercimek.Name = mercimek.Name with { Tr = "Süzme Mercimek Çorbası" };
        await db.SaveChangesAsync();

        // O zaman: satır sipariş anındaki ad ve fiyatı korur
        var saved = NewDb().OrderItems.Single(i => i.Id == item.Id);
        Assert.Equal(90.00m, saved.UnitPrice);
        Assert.Equal("Mercimek Çorbası", saved.ProductNameTr);
        Assert.Equal(2, saved.Quantity);
    }

    [Fact(DisplayName = "B3-OrderItem · Sınır: birim fiyatı 0,00 TL olan satır yazılamaz")]
    [Trait("Kural", "B3-OrderItem"), Trait("Tur", "Entegrasyon")]
    public async Task ZeroUnitPrice_IsRejected()
    {
        // Verilen ve Ne zaman: birim fiyatı 0,00 TL olan satır kaydedilince
        var db = NewDb();
        var item = Item(PendingOrder(OpenBill(TestValues.Table(201)), "siparis-201"), Mercimek(), quantity: 1);
        item.UnitPrice = 0.00m;
        db.OrderItems.Add(item);

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_order_items_unit_price_positive");
    }

    [Fact(DisplayName = "B3-OrderItem · Sınır: birim fiyatı 0,01 TL olan satır yazılır")]
    [Trait("Kural", "B3-OrderItem"), Trait("Tur", "Entegrasyon")]
    public async Task MinimumUnitPrice_IsAccepted()
    {
        // Verilen ve Ne zaman: birim fiyatı 0,01 TL olan satır kaydedilince
        var db = NewDb();
        var item = Item(PendingOrder(OpenBill(TestValues.Table(202)), "siparis-202"), Mercimek(), quantity: 1);
        item.UnitPrice = 0.01m;
        db.OrderItems.Add(item);
        await db.SaveChangesAsync();

        // O zaman: kuruş kaybı olmadan okunur
        Assert.Equal(0.01m, NewDb().OrderItems.Single(i => i.Id == item.Id).UnitPrice);
    }

    [Fact(DisplayName = "B3-OrderItem · Sınır: adedi 0 olan satır yazılamaz")]
    [Trait("Kural", "B3-OrderItem"), Trait("Tur", "Entegrasyon")]
    public async Task ZeroQuantity_IsRejected()
    {
        // Verilen ve Ne zaman: adedi 0 olan satır kaydedilince (iptalde adet değil IsCancelled değişir)
        var db = NewDb();
        db.OrderItems.Add(Item(PendingOrder(OpenBill(TestValues.Table(203)), "siparis-203"), Mercimek(), quantity: 0));

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_order_items_quantity_positive");
    }

    [Fact(DisplayName = "B3-OrderItem · Sınır: adedi 1 olan satır yazılır")]
    [Trait("Kural", "B3-OrderItem"), Trait("Tur", "Entegrasyon")]
    public async Task QuantityOne_IsAccepted()
    {
        // Verilen ve Ne zaman: adedi 1 olan satır kaydedilince
        var db = NewDb();
        var item = Item(PendingOrder(OpenBill(TestValues.Table(204)), "siparis-204"), Mercimek(), quantity: 1);
        db.OrderItems.Add(item);
        await db.SaveChangesAsync();

        // O zaman
        Assert.Equal(1, NewDb().OrderItems.Single(i => i.Id == item.Id).Quantity);
    }

    [Fact(DisplayName = "B3-OrderItem · Satır kendi kendisinden aktarılmış olarak yazılamaz")]
    [Trait("Kural", "B3-OrderItem"), Trait("Tur", "Entegrasyon")]
    public async Task TransferredFromItself_IsRejected()
    {
        // Verilen: kaydedilmiş bir satır
        var db = NewDb();
        var item = Item(PendingOrder(OpenBill(TestValues.Table(205)), "siparis-205"), Mercimek(), quantity: 2);
        db.OrderItems.Add(item);
        await db.SaveChangesAsync();

        // Ne zaman: satırın kaynağı olarak kendisi yazılınca
        item.TransferredFromItemId = item.Id;

        // O zaman
        await ConstraintAssert.RejectedByAsync(db, "ck_order_items_transferred_from_not_self");
    }

    [Fact(DisplayName = "B3-OrderItem · Kısmi aktarmada bölünen satır başka adisyona, kaynağını göstererek yazılır")]
    [Trait("Kural", "B3-OrderItem"), Trait("Kural", "B4-M22"), Trait("Tur", "Entegrasyon")]
    public async Task SplitItemOnOtherBill_IsAccepted()
    {
        // Verilen: Masa 206'daki siparişte 2 Mercimek
        var db = NewDb();
        var source = Item(PendingOrder(OpenBill(TestValues.Table(206)), "siparis-206"), Mercimek(), quantity: 2);
        db.OrderItems.Add(source);
        await db.SaveChangesAsync();

        // Ne zaman: 1 adet Masa 208'in adisyonuna aktarılınca (sipariş aynı, adisyon farklı)
        source.Quantity = 1;
        var split = Item(source.Order, source.Product, quantity: 1);
        split.Bill = OpenBill(TestValues.Table(208));
        split.TransferredFrom = source;
        db.OrderItems.Add(split);
        await db.SaveChangesAsync();

        // O zaman: yeni satır siparişin adisyonundan farklı bir adisyonda ve kaynağını gösteriyor
        var saved = NewDb().OrderItems.Include(i => i.Order).Single(i => i.Id == split.Id);
        Assert.NotEqual(saved.Order.BillId, saved.BillId);
        Assert.Equal(source.Id, saved.TransferredFromItemId);
    }

    [Fact(DisplayName = "B3-OrderItemRemovedIngredient · \"Limonsuz Mercimek\" çıkarılan malzemesiyle yazılır")]
    [Trait("Kural", "B3-OrderItemRemovedIngredient"), Trait("Tur", "Entegrasyon")]
    public async Task RemovedIngredient_IsAccepted()
    {
        // Verilen ve Ne zaman: Limon çıkarılmış Mercimek satırı kaydedilince
        var db = NewDb();
        var mercimek = Mercimek();
        var item = Item(PendingOrder(OpenBill(TestValues.Table(209)), "siparis-209"), mercimek, quantity: 1);
        item.RemovedIngredients.Add(new() { Ingredient = mercimek.Ingredients[0] });
        db.OrderItems.Add(item);
        await db.SaveChangesAsync();

        // O zaman: satırın çıkarılan malzemesi Limon
        var removed = NewDb().OrderItemRemovedIngredients.Include(r => r.Ingredient).Single(r => r.OrderItemId == item.Id);
        Assert.Equal("Limon", removed.Ingredient.Name.Tr);
    }

    [Fact(DisplayName = "B3-OrderItemRemovedIngredient · Aynı malzeme bir satırdan iki kez çıkarılamaz")]
    [Trait("Kural", "B3-OrderItemRemovedIngredient"), Trait("Tur", "Entegrasyon")]
    public async Task SameIngredientTwice_IsRejected()
    {
        // Verilen: Limon çıkarılmış Mercimek satırı
        var db = NewDb();
        var mercimek = Mercimek();
        var item = Item(PendingOrder(OpenBill(TestValues.Table(210)), "siparis-210"), mercimek, quantity: 1);
        item.RemovedIngredients.Add(new() { Ingredient = mercimek.Ingredients[0] });
        db.OrderItems.Add(item);
        await db.SaveChangesAsync();

        // Ne zaman: aynı satır için Limon ayrı bir bağlamdan ikinci kez yazılınca
        var second = NewDb();
        second.OrderItemRemovedIngredients.Add(new() { OrderItemId = item.Id, IngredientId = mercimek.Ingredients[0].Id });

        // O zaman: birleşik birincil anahtar reddeder
        await ConstraintAssert.RejectedByAsync(second, "pk_order_item_removed_ingredients");
    }
}
