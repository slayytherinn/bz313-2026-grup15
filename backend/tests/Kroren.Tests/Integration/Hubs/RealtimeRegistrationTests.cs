using Kroren.Api.Hubs;
using Kroren.Api.Shared.Contract;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Hubs;

public class RealtimeRegistrationTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    [Fact(DisplayName = "Altyapı · IRestaurantNotifier, SignalR uygulamasıyla kayıtlıdır")]
    [Trait("Tur", "Entegrasyon"), Trait("Kural", "B7-1")]
    public void Notifier_IsRegistered_AsSignalRImplementation()
    {
        // Verilen: uygulama başlatılmıştır
        using var scope = factory.Services.CreateScope();

        // Ne zaman: bildirim servisi istenir
        var notifier = scope.ServiceProvider.GetRequiredService<IRestaurantNotifier>();

        // O zaman: SignalR üzerinden yayın yapan uygulama gelir
        Assert.IsType<RestaurantNotifier>(notifier);
    }
}
