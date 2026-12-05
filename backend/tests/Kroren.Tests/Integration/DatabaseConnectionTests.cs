using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Tests.Infrastructure;

namespace Kroren.Tests.Integration;

/// <summary>
/// Ortak test altyapısının (KrorenApiFactory) çalıştığını doğrular.
/// Yeni entegrasyon testleri bu dosyadaki kalıbı izler.
/// </summary>
public class DatabaseConnectionTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    [Fact(DisplayName = "Altyapı · Uygulama test veritabanına (PostgreSQL) bağlanır")]
    [Trait("Tur", "Entegrasyon"), Trait("Kural", "Altyapi")]
    public async Task Health_ReportsDatabaseOk_WithRealPostgres()
    {
        // Verilen: Docker'da açılmış geçici bir PostgreSQL ve ona bağlı uygulama
        var client = factory.CreateClient();

        // Ne zaman: sağlık kontrolü çağrılır
        var response = await client.GetAsync("/api/health");

        // O zaman: uygulama ayakta ve veritabanına bağlı
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("ok", body.GetProperty("status").GetString());
        Assert.Equal("ok", body.GetProperty("database").GetString());
    }
}
