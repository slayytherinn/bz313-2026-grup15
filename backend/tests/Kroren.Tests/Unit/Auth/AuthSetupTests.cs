using System.Security.Claims;
using Kroren.Api.Features.Auth;
using Kroren.Api.Hubs;
using Kroren.Api.Shared.Contract;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace Kroren.Tests.Unit.Auth;

public class AuthSetupTests
{
    private const string TestKey = "test-anahtari-en-az-32-karakter-olmali-0123456789";

    private static ServiceProvider BuildServices(string signingKey = TestKey)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "kroren-api",
                ["Jwt:Audience"] = "kroren-clients",
                ["Jwt:SigningKey"] = signingKey,
            })
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton(TimeProvider.System);
        services.AddLogging();
        services.AddAuthFeature();
        return services.BuildServiceProvider();
    }

    private static JwtBearerOptions BearerOptions(ServiceProvider sp) =>
        sp.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);

    /// <summary>
    /// Token'ı uygulamanın kendi doğrulama ayarlarıyla, uygulamadaki gibi claim adlarını eşleyerek açar.
    /// </summary>
    private static async Task<ClaimsPrincipal> SignInAsync(ServiceProvider sp, string token)
    {
        var handler = new JsonWebTokenHandler { MapInboundClaims = true };
        var result = await handler.ValidateTokenAsync(token, BearerOptions(sp).TokenValidationParameters);
        Assert.True(result.IsValid);
        return new ClaimsPrincipal(result.ClaimsIdentity);
    }

    [Theory(DisplayName = "H14 AC3 · Personel yalnızca rolünün izin verdiği kapılardan geçer")]
    [Trait("Hikaye", "H14"), Trait("AC", "AC3"), Trait("Tur", "Birim")]
    [InlineData(StaffRole.Manager, AuthPolicies.ManagerOnly, true)]
    [InlineData(StaffRole.Cashier, AuthPolicies.ManagerOnly, false)]
    [InlineData(StaffRole.Cashier, AuthPolicies.CashierOrManager, true)]
    [InlineData(StaffRole.Waiter, AuthPolicies.CashierOrManager, false)]
    [InlineData(StaffRole.Waiter, AuthPolicies.AnyStaff, true)]
    [InlineData(StaffRole.Printer, AuthPolicies.AnyStaff, false)]
    [InlineData(StaffRole.Printer, AuthPolicies.PrinterOnly, true)]
    public async Task StaffRole_MatchesPolicy(StaffRole role, string policy, bool expected)
    {
        // Verilen
        using var sp = BuildServices();
        var token = sp.GetRequiredService<TokenService>().CreateStaffToken(1, "kullanici", role).Token;
        var user = await SignInAsync(sp, token);

        // Ne zaman
        var result = await sp.GetRequiredService<IAuthorizationService>().AuthorizeAsync(user, policy);

        // O zaman
        Assert.Equal(expected, result.Succeeded);
    }

    [Fact(DisplayName = "Müşteri (masa oturumu) müşteri kapısından geçer, personel kapısından geçemez")]
    [Trait("Hikaye", "H1")]
    [Trait("Tur", "Birim")]
    public async Task TableSession_OnlyPassesTableSessionPolicy()
    {
        // Verilen
        using var sp = BuildServices();
        var token = sp.GetRequiredService<TokenService>().CreateTableSessionToken(Guid.NewGuid(), 7, 7).Token;
        var user = await SignInAsync(sp, token);
        var auth = sp.GetRequiredService<IAuthorizationService>();

        // Ne zaman
        var asCustomer = await auth.AuthorizeAsync(user, AuthPolicies.TableSession);
        var asStaff = await auth.AuthorizeAsync(user, AuthPolicies.AnyStaff);

        // O zaman
        Assert.True(asCustomer.Succeeded);
        Assert.False(asStaff.Succeeded);
    }

    [Fact(DisplayName = "Personel token'ı hub'ın beklediği claim adlarıyla açılır")]
    [Trait("Hikaye", "H14")]
    [Trait("Tur", "Birim")]
    public async Task StaffToken_MatchesHubClaimNames()
    {
        // Verilen
        using var sp = BuildServices();
        var token = sp.GetRequiredService<TokenService>().CreateStaffToken(2, "kasa1", StaffRole.Cashier).Token;

        // Ne zaman
        var user = await SignInAsync(sp, token);

        // O zaman
        Assert.Equal("2", user.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Equal("kasa1", user.Identity?.Name);
        Assert.Equal(new[] { HubGroups.Staff }, HubGroupAssigner.GetGroups(user));
    }

    [Fact(DisplayName = "Masa oturumu token'ı hub'da masa gruplarına yerleşir")]
    [Trait("Hikaye", "H1")]
    [Trait("Tur", "Birim")]
    public async Task TableSessionToken_MatchesHubGroups()
    {
        // Verilen
        using var sp = BuildServices();
        var sessionId = Guid.NewGuid();
        var token = sp.GetRequiredService<TokenService>().CreateTableSessionToken(sessionId, 7, 7).Token;

        // Ne zaman
        var user = await SignInAsync(sp, token);

        // O zaman
        Assert.Equal(sessionId.ToString(), user.FindFirstValue(ClaimTypes.NameIdentifier));
        Assert.Equal(new[] { HubGroups.Table(7), HubGroups.AllTables }, HubGroupAssigner.GetGroups(user));
    }

    [Fact(DisplayName = "H14 AC3 · Giriş yapmamış kullanıcı hiçbir kapıdan geçemez")]
    [Trait("Hikaye", "H14"), Trait("AC", "AC3"), Trait("Tur", "Birim")]
    public async Task Anonymous_IsDenied()
    {
        // Verilen
        using var sp = BuildServices();
        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());

        // Ne zaman
        var result = await sp.GetRequiredService<IAuthorizationService>()
            .AuthorizeAsync(anonymous, AuthPolicies.AnyStaff);

        // O zaman
        Assert.False(result.Succeeded);
    }

    [Theory(DisplayName = "SignalR token'ı yalnızca /hubs adreslerinde adresten okunur")]
    [Trait("Tur", "Birim")]
    [InlineData("/hubs/restaurant", "abc123")]
    [InlineData("/api/orders", null)]
    public async Task AccessTokenQuery_IsReadOnlyForHubs(string path, string? expectedToken)
    {
        // Verilen
        using var sp = BuildServices();
        var options = BearerOptions(sp);
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Path = path;
        httpContext.Request.QueryString = new QueryString("?access_token=abc123");
        var scheme = new AuthenticationScheme(JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler));
        var context = new MessageReceivedContext(httpContext, scheme, options);

        // Ne zaman
        await options.Events.MessageReceived(context);

        // O zaman
        Assert.Equal(expectedToken, context.Token);
    }

    [Fact(DisplayName = "İmza anahtarı 32 bayttan kısaysa uygulama başlamaz")]
    [Trait("Tur", "Birim")]
    public void ShortSigningKey_IsRejected()
    {
        // Verilen
        using var sp = BuildServices(signingKey: "kisa");

        // Ne zaman / O zaman
        Assert.Throws<OptionsValidationException>(() => sp.GetRequiredService<TokenService>());
    }
}