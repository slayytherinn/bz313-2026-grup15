namespace Kroren.Api.Features.Payments;

/// <summary>
/// Adisyon ve ödeme kaydı.
/// Sahibi: B · Arka uç
/// Uç noktalar ve kurallar: docs/CONTRACT.md Bölüm 5.3 (adisyon, ödeme), Bölüm 4
/// </summary>
public static class PaymentsModule
{
    public static IServiceCollection AddPaymentsFeature(this IServiceCollection services)
    {
        // Bu özelliğin servis kayıtları buraya eklenir.
        return services;
    }

    public static IEndpointRouteBuilder MapPaymentsEndpoints(this IEndpointRouteBuilder api)
    {
        // Bu özelliğin uç noktaları buraya eklenir. "api" grubu zaten /api önekiyle gelir.
        return api;
    }
}
