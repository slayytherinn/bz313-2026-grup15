using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Menu;

/// <summary>GET/POST/PUT /api/categories (CONTRACT Bölüm 1.3, 5.4).</summary>
public class CategoryTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private async Task<HttpClient> StaffAsync(StaffRole role)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var staff = new Staff { Username = $"{role.ToString().ToLowerInvariant()}.{Guid.NewGuid():N}"[..24], FullName = $"Deneme {role}", Role = role, PasswordHash = "test-ozet" };
        db.Staff.Add(staff);
        await db.SaveChangesAsync();

        var client = factory.CreateClient();
        var token = factory.Services.GetRequiredService<TokenService>().CreateStaffToken(staff.Id, staff.Username, role).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static object Body(string tr, int sortOrder = 1, string en = "", string zh = "") =>
        new { name = new { tr, en, zh }, sortOrder };

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact(DisplayName = "B5.4 · Yönetici kategori ekler (201); kategori listede çok dilli adı ve sırasıyla görünür")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Create_ThenListed()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var response = await manager.PostAsJsonAsync("/api/categories", Body("  Çorbalar ", 3, "Soups", "汤"));

        // O zaman: adın başındaki ve sonundaki boşluk atılır
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadAsync(response);
        var id = created.GetProperty("id").GetInt32();
        Assert.Equal("Çorbalar", created.GetProperty("name").GetProperty("tr").GetString());
        Assert.Equal("Soups", created.GetProperty("name").GetProperty("en").GetString());
        Assert.Equal(3, created.GetProperty("sortOrder").GetInt32());

        var list = (await ReadAsync(await manager.GetAsync("/api/categories"))).EnumerateArray().ToList();
        Assert.Contains(list, c => c.GetProperty("id").GetInt32() == id && c.GetProperty("name").GetProperty("zh").GetString() == "汤");
    }

    [Fact(DisplayName = "B5.4 · Kategoriler sıra numarasına göre listelenir")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task List_IsOrderedBySortOrder()
    {
        var manager = await StaffAsync(StaffRole.Manager);
        await manager.PostAsJsonAsync("/api/categories", Body("İçecekler", 9));
        await manager.PostAsJsonAsync("/api/categories", Body("Kampanyalı Menüler", -1));

        var orders = (await ReadAsync(await manager.GetAsync("/api/categories"))).EnumerateArray()
            .Select(c => c.GetProperty("sortOrder").GetInt32()).ToList();

        Assert.Equal(orders.Order(), orders);
    }

    [Fact(DisplayName = "B5.4 · Yönetici kategorinin adını ve sırasını düzeltir (200)")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Update_ChangesNameAndSortOrder()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        var id = (await ReadAsync(await manager.PostAsJsonAsync("/api/categories", Body("Tatlilar", 5)))).GetProperty("id").GetInt32();

        // Ne zaman
        var response = await manager.PutAsJsonAsync($"/api/categories/{id}", Body("Tatlılar", 4, "Desserts"));

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var category = await db.Categories.SingleAsync(c => c.Id == id);
        Assert.Equal("Tatlılar", category.Name.Tr);
        Assert.Equal("Desserts", category.Name.En);
        Assert.Equal(4, category.SortOrder);
    }

    [Fact(DisplayName = "B5.4 · Olmayan kategori düzeltilemez (404 NOT_FOUND)")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UpdateMissing_Returns404()
    {
        var manager = await StaffAsync(StaffRole.Manager);

        var response = await manager.PutAsJsonAsync("/api/categories/999999", Body("Çorbalar"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, (await ReadAsync(response)).GetProperty("code").GetString());
    }

    [Theory(DisplayName = "B1.3 · Kategori adı: tr zorunlu, her dil en fazla 100 karakter (100 kabul, 101 ret)")]
    [InlineData("", "", HttpStatusCode.BadRequest)]
    [InlineData("   ", "", HttpStatusCode.BadRequest)]
    [InlineData("100tr", "", HttpStatusCode.Created)]
    [InlineData("101tr", "", HttpStatusCode.BadRequest)]
    [InlineData("Çorbalar", "101", HttpStatusCode.BadRequest)]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task NameLimits(string tr, string en, HttpStatusCode expected)
    {
        // Verilen: "100tr" / "101tr" o uzunlukta Türkçe ad; "101" o uzunlukta İngilizce ad demektir
        tr = tr switch { "100tr" => new string('a', 100), "101tr" => new string('a', 101), _ => tr };
        en = en == "101" ? new string('b', 101) : en;
        var manager = await StaffAsync(StaffRole.Manager);

        // Ne zaman
        var response = await manager.PostAsJsonAsync("/api/categories", Body(tr, 1, en));

        // O zaman
        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.BadRequest)
            Assert.Equal(ErrorCodes.ValidationFailed, (await ReadAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B1.3 · Sıra numarası olmadan kategori eklenemez (400)")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task MissingSortOrder_Returns400()
    {
        var manager = await StaffAsync(StaffRole.Manager);

        var response = await manager.PostAsJsonAsync("/api/categories", new { name = new { tr = "Çorbalar" } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory(DisplayName = "B5.4 · Kasiyer ve garson kategori yönetemez (403 FORBIDDEN_ROLE)")]
    [InlineData(StaffRole.Cashier)]
    [InlineData(StaffRole.Waiter)]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task NonManager_Returns403(StaffRole role)
    {
        var client = await StaffAsync(role);

        var list = await client.GetAsync("/api/categories");
        var create = await client.PostAsJsonAsync("/api/categories", Body("Çorbalar"));

        Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(ErrorCodes.ForbiddenRole, (await ReadAsync(create)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "B5.4 · Oturum açmadan kategoriler görülemez (401)")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().GetAsync("/api/categories");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
