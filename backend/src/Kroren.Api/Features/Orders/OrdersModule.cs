namespace Kroren.Api.Features.Orders;

/// <summary>
/// Sipariş gönderme, onay, ret, düzeltme, iptal ve değişiklik geçmişi.
/// Sahibi: B · Arka uç
/// Uç noktalar ve kurallar: docs/CONTRACT.md Bölüm 5.1 (sipariş), Bölüm 5.3, Bölüm 4
/// </summary>
public static class OrdersModule
{
    public static IServiceCollection AddOrdersFeature(this IServiceCollection services)
    {
        // Bu özelliğin servis kayıtları buraya eklenir.
        return services;
    }

    public static IEndpointRouteBuilder MapOrdersEndpoints(this IEndpointRouteBuilder api)
    {
        // Bu özelliğin uç noktaları buraya eklenir. "api" grubu zaten /api önekiyle gelir.
        return api;
    }
}
