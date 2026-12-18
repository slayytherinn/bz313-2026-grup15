using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Menu;
using Xunit;

namespace Kroren.Tests.Menu;

public class MenuModuleTests
{
    [Fact(DisplayName = "MenuProductResponse alanlari dogru sekilde atanir")]
    [Trait("Hikaye", "H1")]
    public void MenuProductResponse_AlanlarDogruAtanir()
    {
        // Verilen
        var ad = new LocalizedText { Tr = "Adana Kebap", En = "Adana Kebab" };
        var aciklama = new LocalizedText { Tr = "Acili kiyma kebabi", En = "Spicy minced meat kebab" };
        var alerjenler = new[] { "gluten" };

        // Ne zaman
        var urun = new MenuProductResponse(
            Id: 1,
            CategoryId: 10,
            Name: ad,
            Description: aciklama,
            Price: 250.50m,
            IsSoldOut: false,
            IsBundle: false,
            ImageUrl: "/images/adana.jpg",
            IsFeatured: true,
            Allergens: alerjenler
        );

        // O zaman
        Assert.Equal(1, urun.Id);
        Assert.Equal(10, urun.CategoryId);
        Assert.Equal(250.50m, urun.Price);
        Assert.False(urun.IsSoldOut);
        Assert.True(urun.IsFeatured);
        Assert.Contains("gluten", urun.Allergens);
    }

    [Fact(DisplayName = "MenuCategoryResponse urun listesini ve sira numarasini korur")]
    [Trait("Hikaye", "H1")]
    public void MenuCategoryResponse_UrunListesiniKorur()
    {
        // Verilen
        var urun = new MenuProductResponse(
            Id: 2,
            CategoryId: 5,
            Name: new LocalizedText { Tr = "Ayran", En = "Ayran" },
            Description: new LocalizedText { Tr = "Soguk icecek", En = "Cold drink" },
            Price: 40m,
            IsSoldOut: false,
            IsBundle: false,
            ImageUrl: null,
            IsFeatured: false,
            Allergens: Array.Empty<string>()
        );

        // Ne zaman
        var kategori = new MenuCategoryResponse(
            Id: 5,
            Name: new LocalizedText { Tr = "Icecekler", En = "Drinks" },
            SortOrder: 2,
            Products: new List<MenuProductResponse> { urun }
        );

        // O zaman
        Assert.Equal(5, kategori.Id);
        Assert.Equal(2, kategori.SortOrder);
        Assert.Single(kategori.Products);
        Assert.Equal(2, kategori.Products[0].Id);
    }
}
