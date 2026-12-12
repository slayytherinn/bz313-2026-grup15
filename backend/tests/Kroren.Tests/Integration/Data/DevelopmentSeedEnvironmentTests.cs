using Kroren.Api.Data.Entities;
using Kroren.Api.Data.Seed;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Deneme verisinin yüklenmediği durumlar (docs/CONTRACT.md Bölüm 9). Bu sınıfın veritabanı boş kalmalıdır:
/// testler kalıcı veri bırakmaz (tablo dolu testindeki masa, geri alınan bir transaction içinde eklenir).
/// </summary>
public class DevelopmentSeedEnvironmentTests(KrorenApiFactory factory) : DataTestBase(factory)
{
    [Fact(DisplayName = "B9-DenemeVerisi · Testing ortamında deneme verisi yüklenmez")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task TestingEnvironment_SeedsNothing()
    {
        // Verilen: boş veritabanı; uygulama testlerin ortamında ("Testing", KrorenApiFactory) çalışıyor
        var environment = Services.GetRequiredService<IHostEnvironment>();
        Assert.Equal("Testing", environment.EnvironmentName);

        // Ne zaman: açılıştaki yükleme çağrılınca
        var seeded = await DevelopmentSeedExtensions.SeedIfDevelopmentAsync(Services, environment, NullLogger.Instance);

        // O zaman: hiçbir şey yazılmaz
        Assert.False(seeded);
        var db = NewDb();
        Assert.False(await db.DiningTables.AnyAsync());
        Assert.False(await db.Categories.AnyAsync());
        Assert.False(await db.Staff.AnyAsync());
    }

    [Fact(DisplayName = "B9-DenemeVerisi · Tablolardan biri doluysa deneme verisi yüklenmez")]
    [Trait("Kural", "B9-DenemeVerisi"), Trait("Tur", "Entegrasyon")]
    public async Task NonEmptyTable_SeedsNothing()
    {
        // Verilen: bir masa eklenmiş (transaction test sonunda geri alınır; veritabanı yine boş kalır)
        var db = NewDb();
        await using var transaction = await db.Database.BeginTransactionAsync();
        db.DiningTables.Add(TestValues.Table(99));
        await db.SaveChangesAsync();

        // Ne zaman: deneme verisi yüklenmek istenince
        var seeded = await new DevelopmentSeeder(db, new PasswordHasher<Staff>()).SeedAsync();

        // O zaman: hiçbir şey yazılmaz
        Assert.False(seeded);
        Assert.False(await db.Categories.AnyAsync());
        Assert.False(await db.Staff.AnyAsync());
    }
}
