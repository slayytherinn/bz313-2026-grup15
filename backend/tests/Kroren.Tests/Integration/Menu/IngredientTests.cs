using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Menu;

/// <summary>POST /api/products/{id}/ingredients ve PUT /api/ingredients/{id} (CONTRACT 5.4, madde 30).</summary>
public sealed class IngredientTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private const string Hikaye = "H??"; // ← #260 issue'sundaki hikâyenin numarasıyla değiştirin (ör. "H2")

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

    /// <summary>Bir ürün ve içinde "Limon" malzemesi oluşturur.</summary>
    private async Task<(int ProductId, int IngredientId)> ArrangeAsync(bool bundle = false)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var category = new Category { Name = new LocalizedText { Tr = "Malzeme test kategorisi" }, SortOrder = 1 };
        var product = new Product { Category = category, Name = new LocalizedText { Tr = "Malzeme test ürünü" }, Price = 50.00m, IsBundle = bundle };
        var ingredient = new Ingredient { Product = product, Name = new LocalizedText { Tr = "Limon" } };
        db.AddRange(category, product, ingredient);
        await db.SaveChangesAsync();
        return (product.Id, ingredient.Id);
    }

    private async Task<Ingredient> LoadAsync(int id)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Set<Ingredient>().AsNoTracking().SingleAsync(i => i.Id == id);
    }

    private static StringContent RawJson(string json) => new(json, Encoding.UTF8, "application/json");

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    // ---- POST /api/products/{id}/ingredients ----

    [Fact(DisplayName = "Malzeme · Ekleme: Manager malzeme ekler, 201 döner ve kayıt oluşur (varsayılan çıkarılabilir)")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Create_AsManager_Returns201()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        var (productId, _) = await ArrangeAsync();

        // Ne zaman
        var response = await manager.PostAsJsonAsync($"/api/products/{productId}/ingredients",
            new { name = new { tr = "Nane", en = "Mint", zh = "薄荷" } });

        // O zaman
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.Equal(productId, body.GetProperty("productId").GetInt32());
        Assert.Equal("Nane", body.GetProperty("name").GetProperty("tr").GetString());
        Assert.Equal("Mint", body.GetProperty("name").GetProperty("en").GetString());
        Assert.True(body.GetProperty("isRemovable").GetBoolean());
        Assert.True(body.GetProperty("isActive").GetBoolean());

        var saved = await LoadAsync(body.GetProperty("id").GetInt32());
        Assert.Equal(productId, saved.ProductId);
        Assert.Equal("Nane", saved.Name.Tr);
    }

    [Fact(DisplayName = "Malzeme · Ekleme: isRemovable false gönderilirse çıkarılamaz malzeme olarak kaydedilir")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Create_NotRemovable_IsStored()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        var (productId, _) = await ArrangeAsync();

        // Ne zaman
        var response = await manager.PostAsJsonAsync($"/api/products/{productId}/ingredients",
            new { name = new { tr = "Hamur" }, isRemovable = false });

        // O zaman
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var saved = await LoadAsync((await ReadAsync(response)).GetProperty("id").GetInt32());
        Assert.False(saved.IsRemovable);
    }

    [Fact(DisplayName = "Malzeme · Ekleme: giriş yoksa 401")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Create_WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/api/products/1/ingredients", new { name = new { tr = "Nane" } });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "Malzeme · Ekleme: kasiyer 403 alır")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Create_AsCashier_Returns403()
    {
        var cashier = await StaffAsync(StaffRole.Cashier);
        var (productId, _) = await ArrangeAsync();

        var response = await cashier.PostAsJsonAsync($"/api/products/{productId}/ingredients", new { name = new { tr = "Nane" } });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact(DisplayName = "Malzeme · Ekleme: olmayan ürün için 404 NOT_FOUND")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Create_ProductNotFound_Returns404()
    {
        var manager = await StaffAsync(StaffRole.Manager);

        var response = await manager.PostAsJsonAsync("/api/products/999999/ingredients", new { name = new { tr = "Nane" } });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, (await ReadAsync(response)).GetProperty("code").GetString());
    }

    [Theory(DisplayName = "Malzeme · Ekleme: ad yok ya da tr boşsa 400 VALIDATION_FAILED")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    [InlineData("{}")]
    [InlineData("""{ "name": null }""")]
    [InlineData("""{ "name": { "tr": "" } }""")]
    [InlineData("""{ "name": { "tr": "   " } }""")]
    [InlineData("""{ "name": { "en": "Mint" } }""")]
    public async Task Create_InvalidName_Returns400(string json)
    {
        var manager = await StaffAsync(StaffRole.Manager);
        var (productId, _) = await ArrangeAsync();

        var response = await manager.PostAsync($"/api/products/{productId}/ingredients", RawJson(json));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadAsync(response)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "Malzeme · Ekleme: 100 karakterlik ad kabul edilir, 101 karakter 400 döner (sınır değer)")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task Create_NameLengthBoundary()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        var (productId, _) = await ArrangeAsync();

        // Ne zaman
        var atLimit = await manager.PostAsJsonAsync($"/api/products/{productId}/ingredients", new { name = new { tr = new string('a', 100) } });
        var overLimit = await manager.PostAsJsonAsync($"/api/products/{productId}/ingredients", new { name = new { tr = new string('a', 101) } });

        // O zaman
        Assert.Equal(HttpStatusCode.Created, atLimit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, overLimit.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadAsync(overLimit)).GetProperty("code").GetString());
    }

    [Fact(DisplayName = "Malzeme · Ekleme: paket menüye malzeme eklenemez (400 VALIDATION_FAILED)")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B4-M30"), Trait("Tur", "Entegrasyon")]
    public async Task Create_OnBundle_Returns400()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        var (bundleId, _) = await ArrangeAsync(bundle: true);

        // Ne zaman
        var response = await manager.PostAsJsonAsync($"/api/products/{bundleId}/ingredients", new { name = new { tr = "Nane" } });

        // O zaman
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadAsync(response)).GetProperty("code").GetString());
    }

    // ---- PUT /api/ingredients/{id} ----

    [Fact(DisplayName = "Malzeme · Güncelleme: ad ve çıkarılabilirlik değişir, 200 döner")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Update_ChangesNameAndRemovable_Returns200()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        var (_, ingredientId) = await ArrangeAsync();

        // Ne zaman
        var response = await manager.PutAsJsonAsync($"/api/ingredients/{ingredientId}",
            new { name = new { tr = "Taze Limon", en = "Fresh Lemon" }, isRemovable = false });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var saved = await LoadAsync(ingredientId);
        Assert.Equal("Taze Limon", saved.Name.Tr);
        Assert.Equal("Fresh Lemon", saved.Name.En);
        Assert.False(saved.IsRemovable);
        Assert.True(saved.IsActive);
    }

    [Fact(DisplayName = "Malzeme · Güncelleme: isActive false malzemeyi pasifleştirir, kayıt silinmez")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B3-Malzeme"), Trait("Tur", "Entegrasyon")]
    public async Task Update_Deactivate_KeepsRow()
    {
        // Verilen
        var manager = await StaffAsync(StaffRole.Manager);
        var (_, ingredientId) = await ArrangeAsync();

        // Ne zaman
        var response = await manager.PutAsJsonAsync($"/api/ingredients/{ingredientId}", new { isActive = false });

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await ReadAsync(response)).GetProperty("isActive").GetBoolean());
        var saved = await LoadAsync(ingredientId);
        Assert.False(saved.IsActive);
        Assert.Equal("Limon", saved.Name.Tr);
    }

    [Fact(DisplayName = "Malzeme · Güncelleme: giriş yoksa 401")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Update_WithoutToken_Returns401()
    {
        var response = await factory.CreateClient().PutAsJsonAsync("/api/ingredients/1", new { isActive = false });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "Malzeme · Güncelleme: kasiyer 403 alır")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Update_AsCashier_Returns403()
    {
        var cashier = await StaffAsync(StaffRole.Cashier);
        var (_, ingredientId) = await ArrangeAsync();

        var response = await cashier.PutAsJsonAsync($"/api/ingredients/{ingredientId}", new { isActive = false });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact(DisplayName = "Malzeme · Güncelleme: olmayan malzeme için 404 NOT_FOUND")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task Update_NotFound_Returns404()
    {
        var manager = await StaffAsync(StaffRole.Manager);

        var response = await manager.PutAsJsonAsync("/api/ingredients/999999", new { isActive = false });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(ErrorCodes.NotFound, (await ReadAsync(response)).GetProperty("code").GetString());
    }

    [Theory(DisplayName = "Malzeme · Güncelleme: boş gövde ya da geçersiz ad 400 VALIDATION_FAILED")]
    [Trait("Hikaye", Hikaye), Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    [InlineData("{}")]
    [InlineData("""{ "name": { "tr": "" } }""")]
    [InlineData("""{ "name": { "tr": "   " } }""")]
    public async Task Update_InvalidBody_Returns400(string json)
    {
        var manager = await StaffAsync(StaffRole.Manager);
        var (_, ingredientId) = await ArrangeAsync();

        var response = await manager.PutAsync($"/api/ingredients/{ingredientId}", RawJson(json));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ErrorCodes.ValidationFailed, (await ReadAsync(response)).GetProperty("code").GetString());
    }
}