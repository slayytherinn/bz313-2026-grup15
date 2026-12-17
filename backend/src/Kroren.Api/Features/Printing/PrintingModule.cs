using Kroren.Api.Features.Auth;

namespace Kroren.Api.Features.Printing;

/// <summary>
/// Fiş işleri: fiş programının işleri alması ve sonucu bildirmesi, yeniden basma.
/// Sahibi: D · Haberleşme ve donanım
/// Uç noktalar ve kurallar: docs/CONTRACT.md Bölüm 8, Bölüm 5.3 (yeniden basma)
/// </summary>
public static class PrintingModule
{
    public static IServiceCollection AddPrintingFeature(this IServiceCollection services)
    {
        // Bu özelliğin servis kayıtları buraya eklenir.
        return services;
    }

    public static IEndpointRouteBuilder MapPrintingEndpoints(this IEndpointRouteBuilder api)
    {
        var jobs = api.MapGroup("/print-jobs");

        // GET /api/print-jobs?status=Pending → Printer
        jobs.MapGet("", PrintingEndpoints.GetPendingJobsAsync)
            .RequireAuthorization(AuthPolicies.PrinterOnly);

        // POST /api/print-jobs/{id}/result → Printer
        jobs.MapPost("/{id:int}/result", PrintingEndpoints.ReportResultAsync)
            .RequireAuthorization(AuthPolicies.PrinterOnly);

        // POST /api/print-jobs/{id}/retry → Manager, Cashier
        jobs.MapPost("/{id:int}/retry", PrintingEndpoints.RetryAsync)
            .RequireAuthorization(AuthPolicies.CashierOrManager);

        // GET /api/print-jobs/failed → Manager, Cashier
        jobs.MapGet("/failed", PrintingEndpoints.GetFailedJobsAsync)
            .RequireAuthorization(AuthPolicies.CashierOrManager);

        return api;
    }
}
