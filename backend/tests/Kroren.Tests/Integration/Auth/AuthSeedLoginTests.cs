using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data.Seed;
using Kroren.Tests.Infrastructure;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kroren.Tests.Integration.Auth;

/// <summary>
/// Deneme verisindeki personelle gerçek giriş (#97 "Bitti sayılır" maddesi).
/// Deneme verisi yalnızca boş veritabanına yüklendiği için bu sınıf kendi veritabanını kullanır.
/// </summary>
public class AuthSeedLoginTests(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>
{
    private static readonly HostingEnvironment Development = new() { EnvironmentName = Environments.Development };

    [Theory(DisplayName = "H14 AC1 · Deneme verisindeki personel deneme parolasıyla giriş yapabilir")]
    [Trait("Hikaye", "H14"), Trait("AC", "AC1"), Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    [InlineData("kasa1", "Cashier")]
    [InlineData("yonetici", "Manager")]
    [InlineData("yazici", "Printer")]
    public async Task SeededStaff_CanLogIn(string username, string expectedRole)
    {
        // Verilen: deneme verisi geliştirme ortamında yüklendi (zaten yüklüyse bir şey yapmaz)
        await DevelopmentSeedExtensions.SeedIfDevelopmentAsync(factory.Services, Development, NullLogger.Instance);
        var client = factory.CreateClient();

        // Ne zaman: deneme kullanıcısı deneme parolasıyla giriş yapınca
        var response = await client.PostAsJsonAsync("/api/auth/login",
            new { username, password = DevelopmentSeedData.DemoPassword });

        // O zaman: token ve doğru rol döner
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.False(string.IsNullOrEmpty(body.GetProperty("accessToken").GetString()));
        Assert.Equal(username, body.GetProperty("user").GetProperty("username").GetString());
        Assert.Equal(expectedRole, body.GetProperty("user").GetProperty("role").GetString());
    }
}
