using Kroren.Api.Data.Entities;
using Kroren.Api.Data.Seed;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Örnek senaryonun ayrı adım olarak yüklenmesi (docs/CONTRACT.md Bölüm 9): masa, menü ve personel önceden yüklenmiş
/// bir veritabanına senaryo uygulama açılışında eklenir. Bu sınıfın tek testi boş veritabanıyla başlar.
/// </summary>
public class DevelopmentSampleScenarioStartupTests(KrorenApiFactory factory) : DataTestBase(factory)
{
    private static readonly HostingEnvironment Development = new() { EnvironmentName = Environments.Development };

    [Fact(DisplayName = "B9-DenemeVerisi · Senaryo, gereken kayıtlar yokken yüklenmez; deneme verisi önceden yüklenmişse açılışta eklenir")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task Scenario_AddedAtStartupToPreviouslySeededDatabase()
    {
        // Verilen: boş veritabanında senaryo tek başına yüklenmez (Masa 7, kasa1 ve ürünler yok)
        var scenarioOnEmpty = await new DevelopmentSampleScenario(NewDb(), TimeProvider.System).SeedAsync();
        Assert.False(scenarioOnEmpty);
        Assert.False(await NewDb().Bills.AnyAsync());

        // Verilen: masa, menü ve personel senaryo yokken yüklenmiş (dün deneme verisini yükleyen ekip arkadaşı)
        await new DevelopmentSeeder(NewDb(), new PasswordHasher<Staff>()).SeedAsync();

        // Ne zaman: uygulama geliştirme ortamında yeniden açılınca
        var seeded = await DevelopmentSeedExtensions.SeedIfDevelopmentAsync(Services, Development, NullLogger.Instance);

        // O zaman: senaryo eklenir; veritabanını sıfırlamak gerekmez
        Assert.True(seeded);
        var db = NewDb();
        Assert.Equal(7, await db.Bills.Select(b => b.Table.No).SingleAsync());
        Assert.Equal(1, await db.Orders.CountAsync());
        Assert.Equal(1, await db.Payments.CountAsync());
    }
}
