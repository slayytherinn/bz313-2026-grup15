using Kroren.Api.Features.Auth;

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
        // POST /api/public/orders: müşteri masadan sipariş gönderir (H2).
        api.MapPost("/public/orders", SubmitOrderEndpoint.HandleAsync)
            .RequireAuthorization(AuthPolicies.TableSession);
        // GET /api/public/orders: müşteri masasının açık adisyonundaki siparişleri görür (H13).
        api.MapGet("/public/orders", CustomerOrdersEndpoint.HandleAsync)
            .RequireAuthorization(AuthPolicies.TableSession);

        // Kasa ve salon (H3). Görüntüleme: Manager, Cashier, Waiter. Onay ve ret: Manager, Cashier.
        var orders = api.MapGroup("/orders");
        orders.MapGet("", CashierOrderEndpoints.ListAsync).RequireAuthorization(AuthPolicies.AnyStaff);
        orders.MapGet("/{id:int}", CashierOrderEndpoints.GetAsync).RequireAuthorization(AuthPolicies.AnyStaff);
        // GET /api/orders/{id}/history: yalnızca Manager (H10; Bölüm 5.4).
        orders.MapGet("/{id:int}/history", OrderHistoryEndpoint.HandleAsync).RequireAuthorization(AuthPolicies.ManagerOnly);
        orders.MapPost("/{id:int}/approve", CashierOrderEndpoints.ApproveAsync).RequireAuthorization(AuthPolicies.CashierOrManager);
        orders.MapPost("/{id:int}/reject", CashierOrderEndpoints.RejectAsync).RequireAuthorization(AuthPolicies.CashierOrManager);

        // Düzeltme ve iptal (madde 10, 33–35): Manager, Cashier.
        orders.MapPut("/{id:int}/items", OrderChangeEndpoints.EditAsync).RequireAuthorization(AuthPolicies.CashierOrManager);
        orders.MapPost("/{id:int}/cancel", OrderChangeEndpoints.CancelAsync).RequireAuthorization(AuthPolicies.CashierOrManager);

        return api;
    }
}
