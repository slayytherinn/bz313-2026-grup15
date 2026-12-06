namespace Kroren.Api.Features.Auth;

/// <summary>
/// Personel girişi ve rol bilgisi.
/// Sahibi: B · Arka uç
/// Uç noktalar ve kurallar: docs/CONTRACT.md Bölüm 5.2, Bölüm 6
/// </summary>
public static class AuthModule
{
    public static IServiceCollection AddAuthFeature(this IServiceCollection services)
    {
        // Bu özelliğin servis kayıtları buraya eklenir.
        return services;
    }

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder api)
    {
        // Bu özelliğin uç noktaları buraya eklenir. "api" grubu zaten /api önekiyle gelir.
        return api;
    }
}
