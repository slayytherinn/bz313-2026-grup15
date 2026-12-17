using System.Security.Claims;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.AspNetCore.Identity;

namespace Kroren.Api.Features.Auth;

public sealed record SetApprovalPinRequest(string? Pin);

public static class ApprovalPinEndpoints
{
    public static IEndpointRouteBuilder MapApprovalPinEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPut("/api/staff/me/approval-pin", async (
            SetApprovalPinRequest request,
            ClaimsPrincipal user,
            AppDbContext db,
            IPasswordHasher<Staff> passwordHasher,
            CancellationToken ct) =>
        {
            var pin = request.Pin?.Trim();
            if (string.IsNullOrEmpty(pin) || pin.Length != 4 || !pin.All(char.IsDigit))
            {
                return ApiProblems.Create(
                    StatusCodes.Status400BadRequest,
                    ErrorCodes.ValidationFailed,
                    "Geçersiz onay PIN'i.",
                    detail: "Onay PIN'i tam 4 rakam olmalıdır.");
            }

            var sub = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
            if (!int.TryParse(sub, out var staffId))
            {
                return ApiProblems.Create(
                    StatusCodes.Status401Unauthorized,
                    ErrorCodes.InvalidCredentials,
                    "Kimlik doğrulanamadı.");
            }

            var staff = await db.Staff.FindAsync([staffId], ct);
            if (staff is null || !staff.IsActive)
            {
                return ApiProblems.Create(
                    StatusCodes.Status401Unauthorized,
                    ErrorCodes.InvalidCredentials,
                    "Personel bulunamadı veya pasif.");
            }

            staff.ApprovalPinHash = passwordHasher.HashPassword(staff, pin);
            await db.SaveChangesAsync(ct);

            return Results.NoContent();
        })
        .RequireAuthorization(AuthPolicies.ManagerOnly);

        return endpoints;
    }
}