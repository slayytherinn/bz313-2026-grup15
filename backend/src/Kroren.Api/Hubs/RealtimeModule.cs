using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Hubs;

/// <summary>
/// Anlık bildirim servislerinin kaydı. Sahibi: D · Haberleşme ve donanım.
/// </summary>
public static class RealtimeModule
{
    public static IServiceCollection AddRealtimeFeature(this IServiceCollection services)
    {
        services.AddSingleton<IRestaurantNotifier, RestaurantNotifier>();
        services.AddScoped<TableSessionValidator>();
        return services;
    }
}
