namespace Kroren.Api.Features.Printing;

/// <summary>
/// POST /api/print-jobs/{id}/result gövdesi.
/// CONTRACT.md Bölüm 8.2.
/// </summary>
public sealed record PrintJobResultRequest(bool Success, string? Error);
