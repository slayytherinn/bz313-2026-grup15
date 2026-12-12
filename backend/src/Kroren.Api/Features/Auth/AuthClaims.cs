namespace Kroren.Api.Features.Auth;

/// <summary>
/// Token içindeki alan adları. CONTRACT Bölüm 1.4.
/// </summary>
public static class AuthClaims
{
    public const string Sub = "sub";
    public const string Name = "name";
    public const string Role = "role";
    public const string TableId = "table_id";
    public const string TableNo = "table_no";

    /// <summary>Müşteri (masa oturumu) token'ının rol değeri.</summary>
    public const string TableSessionRole = "TableSession";
}