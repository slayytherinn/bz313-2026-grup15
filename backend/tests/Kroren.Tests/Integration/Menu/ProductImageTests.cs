using System.Net;
using Kroren.Api.Shared.Contract;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Menu;

public sealed class ProductImageTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private const string Password = "dogru-parola-123";
    private const int TwoMegabytes = 2 * 1024 * 1024;
    private static readonly byte[] ValidJpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
    private static readonly byte[] ValidPngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    private async Task<HttpClient> CreateClientWithRoleAsync(string username, StaffRole role)
    {
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Staff>>();

            var staff = new Staff
            {
                Username = username,
                FullName = "Deneme " + username,
                Role = role,
                PasswordHash = "",
                IsActive = true,
            };
            staff.PasswordHash = hasher.HashPassword(staff, Password);

            db.Staff.Add(staff);
            await db.SaveChangesAsync();
        }

        var client = factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new { username, password = Password });
        var loginBody = JsonDocument.Parse(await loginResponse.Content.ReadAsStringAsync()).RootElement;
        var token = loginBody.GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    // Her test kendi ürününü oluşturur; sabit id (101) kullanılmaz.
    private async Task<int> CreateProductAsync()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var category = new Category
        {
            Name = new LocalizedText { Tr = "Görsel test kategorisi" },
            SortOrder = 1,
        };
        db.Add(category);
        await db.SaveChangesAsync();

        var product = new Product
        {
            CategoryId = category.Id,
            Name = new LocalizedText { Tr = "Görsel test ürünü" },
            Price = 215.00m,
            IsOnMenu = true,
        };
        db.Add(product);
        await db.SaveChangesAsync();

        return product.Id;
    }

    [Fact(DisplayName = "B5.4 · Manager geçerli JPEG yüklerse 200 ve imageUrl döner")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_ValidJpeg_Returns200()
    {
        // Verilen
        var client = await CreateClientWithRoleAsync("img-mgr-jpeg", StaffRole.Manager);
        var productId = await CreateProductAsync();
        using var content = CreateFileContent(ValidJpegBytes, "urun.jpg");

        // Ne zaman
        var response = await client.PostAsync($"/api/products/{productId}/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ImageUrlDto>();
        Assert.Equal($"/images/products/{productId}.jpg", body?.ImageUrl);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await db.Set<Product>().AsNoTracking().FirstAsync(p => p.Id == productId);
        Assert.Equal($"/images/products/{productId}.jpg", saved.ImageUrl);
    }

    [Fact(DisplayName = "B5.4 · Manager geçerli PNG yüklerse 200 ve .png imageUrl döner")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_ValidPng_Returns200()
    {
        // Verilen
        var client = await CreateClientWithRoleAsync("img-mgr-png", StaffRole.Manager);
        var productId = await CreateProductAsync();
        using var content = CreateFileContent(ValidPngBytes, "urun.png");

        // Ne zaman
        var response = await client.PostAsync($"/api/products/{productId}/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ImageUrlDto>();
        Assert.Equal($"/images/products/{productId}.png", body?.ImageUrl);
    }

    [Fact(DisplayName = "B1.3 · Tam 2 MB JPEG kabul edilir (sınır değer)")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_Exactly2Mb_Returns200()
    {
        // Verilen
        var client = await CreateClientWithRoleAsync("img-mgr-2mb", StaffRole.Manager);
        var productId = await CreateProductAsync();
        var bytes = new byte[TwoMegabytes];
        ValidJpegBytes.CopyTo(bytes, 0);
        using var content = CreateFileContent(bytes, "sinir.jpg");

        // Ne zaman
        var response = await client.PostAsync($"/api/products/{productId}/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact(DisplayName = "B1.3 · 2 MB + 1 bayt görsel 400 döner")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_Exceeds2Mb_Returns400()
    {
        // Verilen
        var client = await CreateClientWithRoleAsync("img-mgr-over", StaffRole.Manager);
        var productId = await CreateProductAsync();
        var bytes = new byte[TwoMegabytes + 1];
        ValidJpegBytes.CopyTo(bytes, 0);
        using var content = CreateFileContent(bytes, "buyuk.jpg");

        // Ne zaman
        var response = await client.PostAsync($"/api/products/{productId}/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact(DisplayName = "B1.3 · Uzantısı .jpg ama içeriği geçersiz dosya 400 döner")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_FakeExtension_Returns400()
    {
        // Verilen
        var client = await CreateClientWithRoleAsync("img-mgr-fake", StaffRole.Manager);
        var productId = await CreateProductAsync();
        var fakeBytes = "bu bir gorsel degil"u8.ToArray();
        using var content = CreateFileContent(fakeBytes, "sahte.jpg");

        // Ne zaman
        var response = await client.PostAsync($"/api/products/{productId}/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact(DisplayName = "B5.4 · Giriş yokken 401 döner")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_Unauthenticated_Returns401()
    {
        // Verilen
        var client = factory.CreateClient();
        var productId = await CreateProductAsync();
        using var content = CreateFileContent(ValidJpegBytes, "urun.jpg");

        // Ne zaman
        var response = await client.PostAsync($"/api/products/{productId}/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "B5.4 · Cashier rolüyle 403 döner")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_CashierRole_Returns403()
    {
        // Verilen
        var client = await CreateClientWithRoleAsync("img-cashier", StaffRole.Cashier);
        var productId = await CreateProductAsync();
        using var content = CreateFileContent(ValidJpegBytes, "urun.jpg");

        // Ne zaman
        var response = await client.PostAsync($"/api/products/{productId}/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact(DisplayName = "B5.4 · Olmayan ürün için 404 döner")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_ProductNotFound_Returns404()
    {
        // Verilen
        var client = await CreateClientWithRoleAsync("img-mgr-404", StaffRole.Manager);
        using var content = CreateFileContent(ValidJpegBytes, "urun.jpg");

        // Ne zaman
        var response = await client.PostAsync("/api/products/999999/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact(DisplayName = "B5.4 · Yüklenen görsel imageUrl adresinden aynen indirilebilir")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_ThenGetImageUrl_ServesSameBytes()
    {
        // Verilen
        var client = await CreateClientWithRoleAsync("img-mgr-serve", StaffRole.Manager);
        var productId = await CreateProductAsync();
        using var content = CreateFileContent(ValidPngBytes, "urun.png");
        var upload = await client.PostAsync($"/api/products/{productId}/image", content);
        var body = await upload.Content.ReadFromJsonAsync<ImageUrlDto>();

        // Ne zaman
        var response = await factory.CreateClient().GetAsync(body!.ImageUrl);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(ValidPngBytes, await response.Content.ReadAsByteArrayAsync());
    }

    private static MultipartFormDataContent CreateFileContent(byte[] bytes, string fileName)
    {
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(fileContent, "file", fileName);
        return form;
    }

    private sealed record ImageUrlDto(string ImageUrl);
}
