using Kroren.Api.Data;
using Kroren.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Data;

/// <summary>
/// Veri testleri için ortak taban: her test sınıfı KrorenApiFactory ile kendi geçici veritabanını alır.
/// NewDb() her çağrıda ayrı bir bağlam verir (aynı anahtarlı kaydı ikinci kez denemek ayrı bağlam ister);
/// açılan bağlamlar test bitince kapatılır.
/// </summary>
public abstract class DataTestBase(KrorenApiFactory factory) : IClassFixture<KrorenApiFactory>, IDisposable
{
    private readonly List<IServiceScope> _scopes = [];

    /// <summary>Uygulamanın servisleri; açılışta çalışan kodu (ör. deneme verisi) testte doğrudan çağırmak için.</summary>
    protected IServiceProvider Services => factory.Services;

    protected AppDbContext NewDb()
    {
        var scope = factory.Services.CreateScope();
        _scopes.Add(scope);
        return scope.ServiceProvider.GetRequiredService<AppDbContext>();
    }

    public void Dispose() => _scopes.ForEach(scope => scope.Dispose());
}
