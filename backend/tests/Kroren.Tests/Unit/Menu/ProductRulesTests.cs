using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Menu;

namespace Kroren.Tests.Unit.Menu;

/// <summary>Ürün kuralları: fiyat, açıklama ve paket içeriği sınırları (CONTRACT Bölüm 1.3, madde 30).</summary>
public class ProductRulesTests
{
    [Theory(DisplayName = "B1.3 · Fiyat 0,01–99.999,99 ve en fazla 2 ondalık")]
    [InlineData("0.01", true)]
    [InlineData("99999.99", true)]
    [InlineData("90.00", true)]
    [InlineData("0.00", false)]
    [InlineData("-1.00", false)]
    [InlineData("100000.00", false)]
    [InlineData("1.005", false)]
    [InlineData(null, false)]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void Price_Limits(string? price, bool valid)
    {
        var value = price is null ? (decimal?)null : decimal.Parse(price, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Equal(valid, ProductRules.CheckPrice(value) is null);
    }

    [Theory(DisplayName = "B1.3 · Açıklama her dilde en fazla 500 karakter (500 kabul, 501 ret)")]
    [InlineData(500, true)]
    [InlineData(501, false)]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void Description_Limit(int length, bool valid)
    {
        var description = new LocalizedText { Tr = "Kısa", En = new string('x', length) };

        Assert.Equal(valid, ProductRules.CheckDescription(description) is null);
    }

    private static readonly BundleCandidate Soup = new(101, false);
    private static readonly BundleCandidate Ayran = new(201, false);
    private static readonly BundleCandidate OtherBundle = new(301, true);

    [Fact(DisplayName = "B4-M30 · Geçerli paket: 2 farklı ürün, adetleri 1–10")]
    [Trait("Kural", "B4-M30"), Trait("Tur", "Birim")]
    public void ValidBundle()
    {
        Assert.Null(ProductRules.CheckBundle(true, [(101, 1), (201, 10)], [Soup, Ayran], selfId: null));
    }

    [Fact(DisplayName = "B4-M30 · Paket olmayan üründe içerik olmaz; içeriksiz ürün geçerli")]
    [Trait("Kural", "B4-M30"), Trait("Tur", "Birim")]
    public void NonBundle_MustHaveNoItems()
    {
        Assert.Null(ProductRules.CheckBundle(false, [], [], selfId: null));
        Assert.NotNull(ProductRules.CheckBundle(false, [(101, 1)], [Soup], selfId: null));
    }

    [Fact(DisplayName = "B1.3 · Pakette 2–10 ürün olmalı (1 ve 11 ret)")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void BundleSize_Limits()
    {
        Assert.NotNull(ProductRules.CheckBundle(true, [(101, 1)], [Soup], selfId: null));

        var eleven = Enumerable.Range(1, 11).Select(i => (i, 1)).ToList();
        var found = eleven.Select(i => new BundleCandidate(i.Item1, false)).ToList();
        Assert.NotNull(ProductRules.CheckBundle(true, eleven, found, selfId: null));
        Assert.Null(ProductRules.CheckBundle(true, eleven.Take(10).ToList(), found, selfId: null));
    }

    [Theory(DisplayName = "B1.3 · Paketteki adet 1–10 (0 ve 11 ret)")]
    [InlineData(0)]
    [InlineData(11)]
    [Trait("Kural", "B1.3"), Trait("Tur", "Birim")]
    public void BundleQuantity_Limits(int quantity)
    {
        Assert.NotNull(ProductRules.CheckBundle(true, [(101, quantity), (201, 1)], [Soup, Ayran], selfId: null));
    }

    [Fact(DisplayName = "B4-M30 · Aynı ürün pakette iki kez yer alamaz")]
    [Trait("Kural", "B4-M30"), Trait("Tur", "Birim")]
    public void DuplicateItem_IsRejected()
    {
        Assert.NotNull(ProductRules.CheckBundle(true, [(101, 1), (101, 2)], [Soup], selfId: null));
    }

    [Fact(DisplayName = "B4-M30 · Paketin içinde paket ve paketin kendisi olamaz; bulunamayan ürün olamaz")]
    [Trait("Kural", "B4-M30"), Trait("Tur", "Birim")]
    public void NestedSelfOrMissing_IsRejected()
    {
        Assert.NotNull(ProductRules.CheckBundle(true, [(101, 1), (301, 1)], [Soup, OtherBundle], selfId: null));
        Assert.NotNull(ProductRules.CheckBundle(true, [(101, 1), (400, 1)], [Soup, new BundleCandidate(400, false)], selfId: 400));
        Assert.NotNull(ProductRules.CheckBundle(true, [(101, 1), (999, 1)], [Soup], selfId: null));
    }
}
