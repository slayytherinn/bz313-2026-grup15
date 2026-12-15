using Kroren.Api.Features.Auth;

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
        var bills = api.MapGroup("/bills");

        // GET /api/bills/{id}: Manager, Cashier, Waiter.
        bills.MapGet("/{id:int}", BillEndpoints.GetAsync).RequireAuthorization(AuthPolicies.AnyStaff);

        // POST /api/bills/{id}/payments ve /payment-quote: Manager, Cashier (H4; madde 40–41).
        bills.MapPost("/{id:int}/payments", BillEndpoints.RecordPaymentAsync).RequireAuthorization(AuthPolicies.CashierOrManager);
        bills.MapPost("/{id:int}/payment-quote", BillEndpoints.QuoteAsync).RequireAuthorization(AuthPolicies.CashierOrManager);

        // POST /api/bills/{id}/transfer: Manager, Cashier (H17; madde 20–27).
        bills.MapPost("/{id:int}/transfer", TransferEndpoint.HandleAsync).RequireAuthorization(AuthPolicies.CashierOrManager);

        // POST /api/payments/{id}/cancel: Manager; Cashier yönetici onay PIN'iyle (madde 36, 38, 39).
        var payments = api.MapGroup("/payments");
        payments.MapPost("/{id:int}/cancel", PaymentCancelEndpoint.CancelAsync).RequireAuthorization(AuthPolicies.CashierOrManager);
        // POST /api/payments/{id}/correct: aynı tutarda yeni ödemelerle değiştirir (madde 37, 38, 43).
        payments.MapPost("/{id:int}/correct", PaymentCorrectEndpoint.CorrectAsync).RequireAuthorization(AuthPolicies.CashierOrManager);

        return api;
    }
}
