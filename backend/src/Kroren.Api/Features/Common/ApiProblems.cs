namespace Kroren.Api.Features.Common;

/// <summary>
/// Sözleşmedeki hata yanıtı: ProblemDetails + "code" (+ varsa "details", "detail"). CONTRACT Bölüm 1.1.
/// Sahibi: B · Arka uç
/// </summary>
public static class ApiProblems
{
    public static IResult Create(int status, string code, string title, object? details = null, string? detail = null)
    {
        var extensions = new Dictionary<string, object?> { ["code"] = code };
        if (details is not null)
            extensions["details"] = details;

        return Results.Problem(detail: detail, statusCode: status, title: title, extensions: extensions);
    }
}
