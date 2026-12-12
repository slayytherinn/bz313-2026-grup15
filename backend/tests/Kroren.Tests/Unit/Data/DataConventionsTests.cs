using Kroren.Api.Data.Conventions;
using Kroren.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Kroren.Tests.Unit.Data;

/// <summary>
/// Veri katmanının ortak kuralları (docs/CONTRACT.md Bölüm 1, Data/README.md).
/// Veritabanına bağlanmaz; yalnızca EF Core modelini inceler.
/// </summary>
public class DataConventionsTests
{
    // Model kurmak için bağlantı gerekmez; adres hiç kullanılmaz.
    private static IModel Model()
    {
        using var db = ConventionsTestDbContext.Create("Host=localhost;Database=model_only");
        return db.Model;
    }

    private static IProperty Property<T>(string name) =>
        Model().FindEntityType(typeof(T))!.FindProperty(name)!;

    private static string Column<T>(string name)
    {
        var entity = Model().FindEntityType(typeof(T))!;
        var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        return entity.FindProperty(name)!.GetColumnName(table)!;
    }

    [Fact(DisplayName = "B1-Adlandirma · Tablo ve sütun adları snake_case olur")]
    [Trait("Kural", "B1-Adlandirma"), Trait("Tur", "Birim")]
    public void TableAndColumnNames_AreSnakeCase()
    {
        // Verilen: DbSet adı DiningTables ve Products olan bağlam
        var model = Model();

        // Ne zaman: tablo ve sütun adlarına bakılınca
        var tableName = model.FindEntityType(typeof(DiningTable))!.GetTableName();
        var column = Column<Product>(nameof(Product.IsSoldOut));

        // O zaman: veritabanında snake_case adlar kullanılır
        Assert.Equal("dining_tables", tableName);
        Assert.Equal("is_sold_out", column);
    }

    [Fact(DisplayName = "B1-Enum · Sabit değerler veritabanında metin olarak saklanır")]
    [Trait("Kural", "B1-Enum"), Trait("Tur", "Birim")]
    public void Enums_AreStoredAsText()
    {
        // Verilen: Staff.Role (StaffRole) ve boş olabilen TableSession.RevokeReason (SessionEndReason?)
        var role = Property<Staff>(nameof(Staff.Role));
        var reason = Property<TableSession>(nameof(TableSession.RevokeReason));

        // Ne zaman: veritabanı tarafındaki türlerine bakılınca
        var roleProvider = role.GetTypeMapping().Converter?.ProviderClrType;
        var reasonProvider = reason.GetTypeMapping().Converter?.ProviderClrType;

        // O zaman: ikisi de metin olarak saklanır ('Cashier', 'BillClosed'), sayı olarak değil
        Assert.Equal(typeof(string), roleProvider);
        Assert.Equal(typeof(string), reasonProvider);
    }

    [Fact(DisplayName = "B1-Para · Para alanları NUMERIC(10,2) olur")]
    [Trait("Kural", "B1-Para"), Trait("Tur", "Birim")]
    public void Money_IsNumeric10_2()
    {
        // Verilen: Product.Price (decimal)
        var price = Property<Product>(nameof(Product.Price));

        // Ne zaman: veritabanı türüne bakılınca
        var storeType = price.GetColumnType();

        // O zaman: kuruş kaybı olmayan numeric(10,2)
        Assert.Equal("numeric(10,2)", storeType);
    }

    [Fact(DisplayName = "B1-CokDilliMetin · Çok dilli metin jsonb sütunda saklanır")]
    [Trait("Kural", "B1-CokDilliMetin"), Trait("Tur", "Birim")]
    public void LocalizedText_IsStoredAsJsonb()
    {
        // Verilen: Product.Name (LocalizedText)
        var name = Property<Product>(nameof(Product.Name));

        // Ne zaman: veritabanı türüne ve dönüştürücüsüne bakılınca
        var storeType = name.GetColumnType();
        var converter = name.GetTypeMapping().Converter;

        // O zaman: jsonb sütun ve ortak dönüştürücü kullanılır
        Assert.Equal("jsonb", storeType);
        Assert.IsType<LocalizedTextConverter>(converter);
    }

    [Fact(DisplayName = "B1-CokDilliMetin · Çok dilli metin { tr, en, zh } anahtarlarıyla yazılır ve aynı okunur")]
    [Trait("Kural", "B1-CokDilliMetin"), Trait("Tur", "Birim")]
    public void LocalizedText_RoundTripsWithLowercaseKeys()
    {
        // Verilen: Mercimek Çorbası'nın üç dildeki adı
        var text = new LocalizedText { Tr = "Mercimek Çorbası", En = "Lentil Soup", Zh = "扁豆汤" };

        // Ne zaman: JSON'a yazılıp geri okununca
        var json = LocalizedTextConverter.ToJson(text);
        var back = LocalizedTextConverter.FromJson(json);

        // O zaman: anahtarlar küçük harflidir ve değer aynen geri gelir
        Assert.Contains("\"tr\":", json);
        Assert.Contains("\"en\":", json);
        Assert.Contains("\"zh\":", json);
        Assert.Equal(text, back);
    }

    [Fact(DisplayName = "B1-CokDilliMetin · Eksik ya da boş dil alanı boş metin olarak okunur")]
    [Trait("Kural", "B1-CokDilliMetin"), Trait("Tur", "Birim")]
    public void LocalizedText_MissingOrNullLanguages_ReadAsEmpty()
    {
        // Verilen: yalnızca Türkçesi olan ve İngilizcesi null olan kayıt
        const string json = """{ "tr": "Ayran", "en": null }""";

        // Ne zaman: okununca
        var text = LocalizedTextConverter.FromJson(json);

        // O zaman: Türkçe gelir, diğer diller boş metindir (ön yüz boş dilde Türkçeyi gösterir)
        Assert.Equal("Ayran", text.Tr);
        Assert.Equal("", text.En);
        Assert.Equal("", text.Zh);
    }

    [Fact(DisplayName = "B1-Adlandirma · Kısıt ve indeks adları ck_ / ux_ / ix_ ile başlar")]
    [Trait("Kural", "B1-Adlandirma"), Trait("Tur", "Birim")]
    public void DbNames_FollowNamingRule()
    {
        // Verilen ve Ne zaman: adisyon tablosunun kural adları üretilince
        var check = DbNames.Check("bills", "status_closed_at");
        var unique = DbNames.Unique("bills", "table", "open");
        var index = DbNames.Index("orders", "bill_id", "status");

        // O zaman: Data/README.md'deki biçimdedir
        Assert.Equal("ck_bills_status_closed_at", check);
        Assert.Equal("ux_bills_table_open", unique);
        Assert.Equal("ix_orders_bill_id_status", index);
    }
}
