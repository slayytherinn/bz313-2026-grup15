using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Kroren.Tests;

/// <summary>
/// Uygulamanın ayağa kalktığını doğrular. Veritabanı olmadan da geçer.
/// </summary>
public class SmokeTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact(DisplayName = "Altyapı · Uygulama açılır ve sağlık kontrolü yanıt verir")]
    [Trait("Tur", "Entegrasyon"), Trait("Kural", "Altyapi")]
    public async Task Health_ReturnsOk()
    {
        // Verilen: uygulama başlatılmıştır
        var client = factory.CreateClient();

        // Ne zaman: sağlık kontrolü çağrılır
        var response = await client.GetAsync("/api/health");

        // O zaman: 200 ve "ok" döner
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ok", body.GetProperty("status").GetString());
    }
}
