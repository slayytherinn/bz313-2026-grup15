using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Kroren.Tests.Infrastructure;

namespace Kroren.Tests.Integration.Menu;

public sealed class ProductImageTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private const int TwoMegabytes = 2 * 1024 * 1024;
    private static readonly byte[] ValidJpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10];
    private static readonly byte[] ValidPngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00];

    [Fact(DisplayName = "B5.4 · Manager geçerli JPEG yüklerse 200 ve imageUrl döner")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_ValidJpeg_Returns200()
    {
        // Verilen
        var client = await factory.CreateAuthenticatedClientAsync("Manager");
        using var content = CreateFileContent(ValidJpegBytes, "urun.jpg");

        // Ne zaman
        var response = await client.PostAsync("/api/products/101/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ImageUrlDto>();
        Assert.Equal("/images/products/101.jpg", body?.ImageUrl);
    }

    [Fact(DisplayName = "B5.4 · Manager geçerli PNG yüklerse 200 ve .png imageUrl döner")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_ValidPng_Returns200()
    {
        // Verilen
        var client = await factory.CreateAuthenticatedClientAsync("Manager");
        using var content = CreateFileContent(ValidPngBytes, "urun.png");

        // Ne zaman
        var response = await client.PostAsync("/api/products/101/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<ImageUrlDto>();
        Assert.Equal("/images/products/101.png", body?.ImageUrl);
    }

    [Fact(DisplayName = "B1.3 · Tam 2 MB JPEG kabul edilir (sınır değer)")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_Exactly2Mb_Returns200()
    {
        // Verilen
        var client = await factory.CreateAuthenticatedClientAsync("Manager");
        var bytes = new byte[TwoMegabytes];
        ValidJpegBytes.CopyTo(bytes, 0);
        using var content = CreateFileContent(bytes, "sinir.jpg");

        // Ne zaman
        var response = await client.PostAsync("/api/products/101/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact(DisplayName = "B1.3 · 2 MB + 1 bayt görsel 400 döner")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_Exceeds2Mb_Returns400()
    {
        // Verilen
        var client = await factory.CreateAuthenticatedClientAsync("Manager");
        var bytes = new byte[TwoMegabytes + 1];
        ValidJpegBytes.CopyTo(bytes, 0);
        using var content = CreateFileContent(bytes, "buyuk.jpg");

        // Ne zaman
        var response = await client.PostAsync("/api/products/101/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact(DisplayName = "B1.3 · Uzantısı .jpg ama içeriği geçersiz dosya 400 döner")]
    [Trait("Kural", "B1.3"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_FakeExtension_Returns400()
    {
        // Verilen
        var client = await factory.CreateAuthenticatedClientAsync("Manager");
        var fakeBytes = "bu bir gorsel degil"u8.ToArray();
        using var content = CreateFileContent(fakeBytes, "sahte.jpg");

        // Ne zaman
        var response = await client.PostAsync("/api/products/101/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact(DisplayName = "B5.4 · Giriş yokken 401 döner")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_Unauthenticated_Returns401()
    {
        // Verilen
        var client = factory.CreateClient();
        using var content = CreateFileContent(ValidJpegBytes, "urun.jpg");

        // Ne zaman
        var response = await client.PostAsync("/api/products/101/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "B5.4 · Cashier rolüyle 403 döner")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_CashierRole_Returns403()
    {
        // Verilen
        var client = await factory.CreateAuthenticatedClientAsync("Cashier");
        using var content = CreateFileContent(ValidJpegBytes, "urun.jpg");

        // Ne zaman
        var response = await client.PostAsync("/api/products/101/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact(DisplayName = "B5.4 · Olmayan ürün için 404 döner")]
    [Trait("Kural", "B5.4"), Trait("Tur", "Entegrasyon")]
    public async Task UploadImage_ProductNotFound_Returns404()
    {
        // Verilen
        var client = await factory.CreateAuthenticatedClientAsync("Manager");
        using var content = CreateFileContent(ValidJpegBytes, "urun.jpg");

        // Ne zaman
        var response = await client.PostAsync("/api/products/999999/image", content);

        // O zaman
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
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
