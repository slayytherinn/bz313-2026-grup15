using Kroren.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Kroren.Tests.Infrastructure;

/// <summary>
/// Entegrasyon testleri için uygulamayı gerçek bir PostgreSQL üzerinde çalıştırır.
/// Docker'da geçici bir postgres:17 kabı açar, göçleri uygular, test sınıfı bitince kabı siler.
///
/// Kullanım: public class SiparisOnayTests(KrorenApiFactory factory) : IClassFixture&lt;KrorenApiFactory&gt;
/// Gereken: Docker Desktop açık olmalı.
///
/// Ortak test altyapısıdır; değişiklik ayrı bir PR ile yapılır (docs/CONTRACT.md Bölüm 10.4).
/// </summary>
public sealed class KrorenApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17").Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _postgres.GetConnectionString());
    }

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }
}
