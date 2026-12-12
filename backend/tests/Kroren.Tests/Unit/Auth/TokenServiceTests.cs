using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Kroren.Tests.Unit.Auth;

public class TokenServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 18, 0, 0, TimeSpan.Zero);

    private static JwtOptions Options() => new()
    {
        Issuer = "kroren-api",
        Audience = "kroren-clients",
        SigningKey = "test-anahtari-en-az-32-karakter-olmali-0123456789",
    };

    private sealed class FixedTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static TokenService CreateService() => new(Options(), new FixedTime(Now));

    [Fact(DisplayName = "Personel token'ı sub, name ve rol bilgisini taşır")]
    [Trait("Hikaye", "H14")]
    [Trait("Tur", "Birim")]
    public void StaffToken_CarriesClaims()
    {
        // Verilen
        var service = CreateService();

        // Ne zaman
        var issued = service.CreateStaffToken(2, "kasa1", StaffRole.Cashier);

        // O zaman
        var token = new JsonWebToken(issued.Token);
        Assert.Equal("2", token.Subject);
        Assert.Equal("kasa1", token.GetClaim(AuthClaims.Name).Value);
        Assert.Equal("Cashier", token.GetClaim(AuthClaims.Role).Value);
    }

    [Fact(DisplayName = "Personel token'ı 12 saat geçerlidir")]
    [Trait("Hikaye", "H14")]
    [Trait("Tur", "Birim")]
    public void StaffToken_Expires_After12Hours()
    {
        // Verilen
        var service = CreateService();

        // Ne zaman
        var issued = service.CreateStaffToken(2, "kasa1", StaffRole.Cashier);

        // O zaman
        Assert.Equal(Now.AddHours(12), issued.ExpiresAt);
        Assert.Equal(Now.AddHours(12).UtcDateTime, new JsonWebToken(issued.Token).ValidTo);
    }

    [Fact(DisplayName = "Masa oturumu token'ı masa bilgisini taşır ve 3 saat geçerlidir")]
    [Trait("Hikaye", "H1")]
    [Trait("Tur", "Birim")]
    public void TableSessionToken_CarriesTable_And_Expires_After3Hours()
    {
        // Verilen
        var service = CreateService();
        var sessionId = Guid.NewGuid();

        // Ne zaman
        var issued = service.CreateTableSessionToken(sessionId, tableId: 7, tableNo: 7);

        // O zaman
        var token = new JsonWebToken(issued.Token);
        Assert.Equal(sessionId.ToString(), token.Subject);
        Assert.Equal(AuthClaims.TableSessionRole, token.GetClaim(AuthClaims.Role).Value);
        Assert.Equal("7", token.GetClaim(AuthClaims.TableId).Value);
        Assert.Equal("7", token.GetClaim(AuthClaims.TableNo).Value);
        Assert.Equal(Now.AddHours(3), issued.ExpiresAt);
    }

    [Fact(DisplayName = "Doğru anahtarla imzalanmış token doğrulamadan geçer")]
    [Trait("Hikaye", "H14")]
    [Trait("Tur", "Birim")]
    public async Task Token_WithCorrectKey_IsValid()
    {
        // Verilen
        var issued = CreateService().CreateStaffToken(2, "kasa1", StaffRole.Cashier);
        var parameters = Options().CreateValidationParameters();
        parameters.ValidateLifetime = false; // sabit saat kullandığımız için süreyi burada denetlemiyoruz

        // Ne zaman
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(issued.Token, parameters);

        // O zaman
        Assert.True(result.IsValid);
    }

    [Fact(DisplayName = "Başka anahtarla imzalanmış (sahte) token reddedilir")]
    [Trait("Hikaye", "H14")]
    [Trait("Tur", "Birim")]
    public async Task Token_WithWrongKey_IsRejected()
    {
        // Verilen
        var issued = CreateService().CreateStaffToken(2, "kasa1", StaffRole.Manager);
        var otherOptions = Options();
        otherOptions.SigningKey = "baska-bir-anahtar-en-az-32-karakter-9876543210";
        var parameters = otherOptions.CreateValidationParameters();
        parameters.ValidateLifetime = false;

        // Ne zaman
        var result = await new JsonWebTokenHandler().ValidateTokenAsync(issued.Token, parameters);

        // O zaman
        Assert.False(result.IsValid);
    }
}