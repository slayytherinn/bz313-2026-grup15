namespace Kroren.Api.Features.Menu;

/// <summary>
/// Müşteri menüsü ve yönetici menü işlemleri (kategori, ürün, malzeme, "tükendi" işareti, kampanya, paket menü).
/// Sahibi: B · Arka uç
/// Uç noktalar ve kurallar: docs/CONTRACT.md Bölüm 5.1 (menü), Bölüm 5.4
/// </summary>
public static class MenuModule
{
    public static IServiceCollection AddMenuFeature(this IServiceCollection services)
    {
        // Bu özelliğin servis kayıtları buraya eklenir.
        return services;
    }

    public static IEndpointRouteBuilder MapMenuEndpoints(this IEndpointRouteBuilder api)
    {
        // Bu özelliğin uç noktaları buraya eklenir. "api" grubu zaten /api önekiyle gelir.
        return api;
    }
}
