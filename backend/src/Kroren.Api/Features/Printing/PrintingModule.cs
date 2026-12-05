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
        // Bu özelliğin uç noktaları buraya eklenir. "api" grubu zaten /api önekiyle gelir.
        return api;
    }
}
