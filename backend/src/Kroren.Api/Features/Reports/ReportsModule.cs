namespace Kroren.Api.Features.Reports;

/// <summary>
/// Gün sonu raporu.
/// Sahibi: B · Arka uç
/// Uç noktalar ve kurallar: docs/CONTRACT.md Bölüm 5.4 (rapor)
/// </summary>
public static class ReportsModule
{
    public static IServiceCollection AddReportsFeature(this IServiceCollection services)
    {
        // Bu özelliğin servis kayıtları buraya eklenir.
        return services;
    }

    public static IEndpointRouteBuilder MapReportsEndpoints(this IEndpointRouteBuilder api)
    {
        // Bu özelliğin uç noktaları buraya eklenir. "api" grubu zaten /api önekiyle gelir.
        return api;
    }
}
