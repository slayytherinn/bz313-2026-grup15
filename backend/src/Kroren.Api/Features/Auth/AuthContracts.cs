using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Features.Auth;

/// <summary>POST /api/auth/login isteği. CONTRACT Bölüm 5.2.</summary>
public record LoginRequest(string? Username, string? Password);

/// <summary>Giriş yapmış personelin bilgisi (login ve me yanıtlarında).</summary>
public record StaffUserDto(int Id, string Username, string FullName, StaffRole Role);

/// <summary>POST /api/auth/login başarılı yanıtı.</summary>
public record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, StaffUserDto User);
