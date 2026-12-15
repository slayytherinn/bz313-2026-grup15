using System.Security.Claims;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Kroren.Api.Features.Auth;

/// <summary>
/// Personel girişi ve "ben kimim" uç noktaları. CONTRACT Bölüm 5.2.
/// </summary>
public static class AuthEndpoints
{
    public static async Task<IResult> LoginAsync(
        LoginRequest request,
        AppDbContext db,
        IPasswordHasher<Staff> hasher,
        TokenService tokens,
        CancellationToken ct)
    {
        var username = request.Username?.Trim();
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(request.Password))
            return InvalidCredentials();

        var staff = await db.Staff.AsNoTracking().FirstOrDefaultAsync(s => s.Username == username, ct);

        // Kullanıcı yok, pasif ya da parola yanlış: hepsine aynı cevap (hangisi olduğu belli olmasın).
        if (staff is null || !staff.IsActive)
            return InvalidCredentials();

        var check = hasher.VerifyHashedPassword(staff, staff.PasswordHash, request.Password);
        if (check == PasswordVerificationResult.Failed)
            return InvalidCredentials();

        var issued = tokens.CreateStaffToken(staff.Id, staff.Username, staff.Role);
        return Results.Ok(new LoginResponse(issued.Token, issued.ExpiresAt, ToDto(staff)));
    }

    public static async Task<IResult> MeAsync(ClaimsPrincipal user, AppDbContext db, CancellationToken ct)
    {
        // Personel token'ında kimlik bir sayıdır; masa oturumu token'ında Guid olduğu için burada reddedilir.
        if (!int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var staffId))
            return Results.Unauthorized();

        var staff = await db.Staff.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == staffId && s.IsActive, ct);

        return staff is null ? Results.Unauthorized() : Results.Ok(ToDto(staff));
    }

    private static StaffUserDto ToDto(Staff staff) =>
        new(staff.Id, staff.Username, staff.FullName, staff.Role);

    private static IResult InvalidCredentials() => Results.Problem(
        statusCode: StatusCodes.Status401Unauthorized,
        title: "Kullanıcı adı veya parola hatalı.",
        extensions: new Dictionary<string, object?> { ["code"] = ErrorCodes.InvalidCredentials });
}
