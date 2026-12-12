using Kroren.Api.Shared.Contract;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Kroren.Api.Features.Auth;

public record IssuedToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>
/// Token üretir. Personel: 12 saat, masa oturumu: 3 saat (CONTRACT Bölüm 1.4).
/// </summary>
public class TokenService(JwtOptions options, TimeProvider time)
{
    public static readonly TimeSpan StaffLifetime = TimeSpan.FromHours(12);
    public static readonly TimeSpan TableSessionLifetime = TimeSpan.FromHours(3);

    public IssuedToken CreateStaffToken(int staffId, string username, StaffRole role) =>
        Create(new Dictionary<string, object>
        {
            [AuthClaims.Sub] = staffId.ToString(),
            [AuthClaims.Name] = username,
            [AuthClaims.Role] = role.ToString(),
        }, StaffLifetime);

    public IssuedToken CreateTableSessionToken(Guid sessionId, int tableId, int tableNo) =>
        Create(new Dictionary<string, object>
        {
            [AuthClaims.Sub] = sessionId.ToString(),
            [AuthClaims.Role] = AuthClaims.TableSessionRole,
            [AuthClaims.TableId] = tableId,
            [AuthClaims.TableNo] = tableNo,
        }, TableSessionLifetime);

    private IssuedToken Create(Dictionary<string, object> claims, TimeSpan lifetime)
    {
        var now = time.GetUtcNow();
        var expiresAt = now + lifetime;

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = options.Issuer,
            Audience = options.Audience,
            Claims = claims,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(options.CreateKey(), SecurityAlgorithms.HmacSha256),
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);
        return new IssuedToken(token, expiresAt);
    }
}