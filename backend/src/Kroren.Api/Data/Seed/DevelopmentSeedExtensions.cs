using Kroren.Api.Data.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Data.Seed;

/// <summary>
/// Deneme verisinin ne zaman yükleneceğine karar verir: yalnızca geliştirme ortamında; testlerde ("Testing") ve sunucuda ("Production") yüklenmez.
/// Program.cs'e eklenecek tek satır (ortak dosya, ekip onayıyla): await app.SeedDevelopmentDataAsync();
/// docs/CONTRACT.md Bölüm 9. Sahibi: Kişi 1 (menü, masa, personel).
/// </summary>
public static class DevelopmentSeedExtensions
{
    public static Task SeedDevelopmentDataAsync(this WebApplication app) =>
        SeedIfDevelopmentAsync(app.Services, app.Environment, app.Logger);

    /// <returns>Veri yazıldıysa true.</returns>
    public static async Task<bool> SeedIfDevelopmentAsync(
        IServiceProvider services, IHostEnvironment environment, ILogger logger, CancellationToken ct = default)
    {
        if (!environment.IsDevelopment())
            return false;

        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        if (!await db.Database.CanConnectAsync(ct))
        {
            logger.LogWarning("Deneme verisi yüklenmedi: veritabanına bağlanılamadı (Docker'da kroren-postgres açık mı?).");
            return false;
        }

        if ((await db.Database.GetPendingMigrationsAsync(ct)).Any())
        {
            logger.LogWarning("Deneme verisi yüklenmedi: uygulanmamış migration var. Önce: dotnet ef database update --project backend/src/Kroren.Api");
            return false;
        }

        var passwordHasher = scope.ServiceProvider.GetService<IPasswordHasher<Staff>>() ?? new PasswordHasher<Staff>();
        var seeded = await new DevelopmentSeeder(db, passwordHasher).SeedAsync(ct);
        if (seeded)
            logger.LogInformation("Deneme verisi yüklendi (docs/CONTRACT.md Bölüm 9).");

        // Örnek senaryo ayrı adımdır: deneme verisi önceden yüklenmiş veritabanına da adisyon tablosu boşsa eklenir
        var time = scope.ServiceProvider.GetService<TimeProvider>() ?? TimeProvider.System;
        var scenarioSeeded = await new DevelopmentSampleScenario(db, time).SeedAsync(ct);
        if (scenarioSeeded)
            logger.LogInformation("Örnek senaryo yüklendi: Masa 7, kalan 115,00 TL (docs/CONTRACT.md Bölüm 9).");
        return seeded || scenarioSeeded;
    }
}
