using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Kroren.Api.Features.Auth;

/// <summary>
/// appsettings içindeki "Jwt" bölümü.
/// </summary>
public class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "";
    public string Audience { get; set; } = "";
    public string SigningKey { get; set; } = "";

    public SymmetricSecurityKey CreateKey() => new(Encoding.UTF8.GetBytes(SigningKey));

    /// <summary>
    /// Gelen token'ın nasıl denetleneceği. Hem uygulama hem testler bunu kullanır.
    /// </summary>
    public TokenValidationParameters CreateValidationParameters() => new()
    {
        ValidateIssuer = true,
        ValidIssuer = Issuer,
        ValidateAudience = true,
        ValidAudience = Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = CreateKey(),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1),
        NameClaimType = AuthClaims.Name,
        RoleClaimType = AuthClaims.Role,
    };
}