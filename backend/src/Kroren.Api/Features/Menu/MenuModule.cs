using Kroren.Api.Features.Auth;

namespace Kroren.Api.Features.Menu;

/// <summary>
/// Müşteri menüsü ve yönetici menü işlemleri (kategori, ürün, malzeme, "tükendi" işareti, paket menü).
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

        // GET /api/public/menu: masa oturumuyla müşteri menüsü (H1; Bölüm 5.1).
        api.MapGet("/public/menu", PublicMenuEndpoint.GetAsync).RequireAuthorization(AuthPolicies.TableSession);

        // Kategori yönetimi: yalnızca Manager (Bölüm 5.4).
        var categories = api.MapGroup("/categories").RequireAuthorization(AuthPolicies.ManagerOnly);
        categories.MapGet("", CategoryEndpoints.ListAsync);
        categories.MapPost("", CategoryEndpoints.CreateAsync);
        categories.MapPut("/{id:int}", CategoryEndpoints.UpdateAsync);

        // Ürün yönetimi: yalnızca Manager (Bölüm 5.4).
        var products = api.MapGroup("/products").RequireAuthorization(AuthPolicies.ManagerOnly);
        products.MapGet("", ProductEndpoints.ListAsync);
        products.MapPost("", ProductEndpoints.CreateAsync);
        products.MapPut("/{id:int}", ProductEndpoints.UpdateAsync);

        // Menüden kaldırma ve "tükendi" işareti (madde 7–8).
        products.MapPatch("/{id:int}/menu", ProductStatusEndpoints.SetMenuAsync);
        products.MapPatch("/{id:int}/sold-out", ProductStatusEndpoints.SetSoldOutAsync);

        // Malzemeler: POST /api/products/{id}/ingredients, PUT /api/ingredients/{id} (yalnızca Manager).
        api.MapIngredientEndpoints();

        return api;
    }
}
