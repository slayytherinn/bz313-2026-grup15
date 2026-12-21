using Kroren.Api.Features.Auth;

namespace Kroren.Api.Features.Tables;

/// <summary>
/// Masa oturumu (QR), masa listesi ve garson çağrıları.
/// Sahibi: B · Arka uç
/// Uç noktalar ve kurallar: docs/CONTRACT.md Bölüm 5.1 (oturum, garson çağrısı), Bölüm 5.3 (masalar)
/// </summary>
public static class TablesModule
{
    public static IServiceCollection AddTablesFeature(this IServiceCollection services)
    {
        // Bu özelliğin servis kayıtları buraya eklenir.
        return services;
    }

    public static IEndpointRouteBuilder MapTablesEndpoints(this IEndpointRouteBuilder api)
    {
        // Bu özelliğin uç noktaları buraya eklenir. "api" grubu zaten /api önekiyle gelir.

        // POST /api/public/sessions: QR anahtarıyla masa oturumu açar; giriş gerekmez (Bölüm 5.1).
        api.MapPost("/public/sessions", TableSessionEndpoint.CreateAsync).AllowAnonymous();

        // GET /api/tables: masalar, durumları ve açık adisyon özetleri; Manager, Cashier, Waiter (Bölüm 5.3).
        api.MapGet("/tables", TableListEndpoint.ListAsync).RequireAuthorization(AuthPolicies.AnyStaff);

        // Masa yönetimi: yalnızca Manager (madde 17–19; Bölüm 5.4).
        api.MapPost("/tables", TableAdminEndpoints.CreateAsync).RequireAuthorization(AuthPolicies.ManagerOnly);
        api.MapPut("/tables/{id:int}", TableAdminEndpoints.UpdateAsync).RequireAuthorization(AuthPolicies.ManagerOnly);
        api.MapPost("/tables/{id:int}/qr", TableAdminEndpoints.RenewQrAsync).RequireAuthorization(AuthPolicies.ManagerOnly);
        api.MapGet("/tables/{id:int}/qr", TableAdminEndpoints.GetQrAsync).RequireAuthorization(AuthPolicies.ManagerOnly);
        api.MapWaiterCallEndpoints();
        return api;
    }
}
