using System.Security.Claims;
using System.Text;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Shared.Contract;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Kroren.Api.Features.Auth;

/// <summary>
/// Personel girişi ve rol bilgisi.
/// Sahibi: B · Arka uç
/// Uç noktalar ve kurallar: docs/CONTRACT.md Bölüm 5.2, Bölüm 6
/// </summary>
public static class AuthModule
{
    public static IServiceCollection AddAuthFeature(this IServiceCollection services)
    {
        // 1) Ayarlar: appsettings "Jwt" bölümü. Eksik ya da kısa anahtarla uygulama hiç açılmaz.
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer) && !string.IsNullOrWhiteSpace(o.Audience),
                "Jwt:Issuer ve Jwt:Audience ayarlanmalı.")
            .Validate(o => Encoding.UTF8.GetByteCount(o.SigningKey) >= 32,
                "Jwt:SigningKey en az 32 bayt olmalı.")
            .ValidateOnStart();

        // 2) Token üreten servis (personel girişi ve masa oturumu bunu kullanır).
        services.AddSingleton(sp => new TokenService(
            sp.GetRequiredService<IOptions<JwtOptions>>().Value,
            sp.GetRequiredService<TimeProvider>()));

        // 3) Parola ve onay PIN'i özeti. Deneme verisi de aynı özetleyiciyi kullanır (Data/README.md).
        services.AddSingleton<IPasswordHasher<Staff>, PasswordHasher<Staff>>();

        // 4) Kapı görevlisi: gelen her isteğin token'ını denetler (CONTRACT Bölüm 1.4).
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                // "sub" → ClaimTypes.NameIdentifier, "role" → ClaimTypes.Role olarak eşlenir (hub kodu bu adları okur).
                bearer.TokenValidationParameters = jwt.Value.CreateValidationParameters();
                bearer.Events = new JwtBearerEvents
                {
                    // SignalR tarayıcıda başlık gönderemez; token /hubs isteklerinde ?access_token= ile gelir.
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        if (!string.IsNullOrEmpty(accessToken) &&
                            context.HttpContext.Request.Path.StartsWithSegments("/hubs"))
                        {
                            context.Token = accessToken;
                        }
                        return Task.CompletedTask;
                    },

                    // Masa oturumu iptal edildiyse (adisyon kapandı, QR yenilendi, masa pasifleşti) token geçersizdir
                    // (CONTRACT Bölüm 1.4 ve Bölüm 4, madde 19).
                    OnTokenValidated = async context =>
                    {
                        var principal = context.Principal;
                        if (principal is null || !principal.IsInRole(AuthClaims.TableSessionRole))
                            return;

                        var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
                        var isActive = Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var sessionId)
                            && await db.TableSessions.AnyAsync(
                                s => s.Id == sessionId && s.RevokedAt == null, context.HttpContext.RequestAborted);

                        if (!isActive)
                            context.Fail("Masa oturumu sona ermiş.");
                    },

                    // Müşteri uçlarında (/api/public) oturum yoksa 401 + TABLE_SESSION_REQUIRED (CONTRACT Bölüm 1.2).
                    OnChallenge = async context =>
                    {
                        if (!context.Request.Path.StartsWithSegments("/api/public"))
                            return;

                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                        await problems.WriteAsync(new ProblemDetailsContext
                        {
                            HttpContext = context.HttpContext,
                            ProblemDetails = new ProblemDetails
                            {
                                Status = StatusCodes.Status401Unauthorized,
                                Title = "Masa oturumu yok veya süresi dolmuş. Lütfen QR kodu tekrar okutun.",
                                Extensions = { ["code"] = ErrorCodes.TableSessionRequired },
                            },
                        });
                    },

                    // Rol yetmiyorsa 403 + FORBIDDEN_ROLE (CONTRACT Bölüm 1.2).
                    OnForbidden = async context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        var problems = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                        await problems.WriteAsync(new ProblemDetailsContext
                        {
                            HttpContext = context.HttpContext,
                            ProblemDetails = new ProblemDetails
                            {
                                Status = StatusCodes.Status403Forbidden,
                                Title = "Bu işlem için yetkiniz yok.",
                                Extensions = { ["code"] = ErrorCodes.ForbiddenRole },
                            },
                        });
                    },
                };
            });

        // 5) Tabelalar: hangi rol hangi kapıdan geçer.
        services.AddAuthorizationBuilder()
            .AddPolicy(AuthPolicies.ManagerOnly, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(nameof(StaffRole.Manager)))
            .AddPolicy(AuthPolicies.CashierOrManager, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(nameof(StaffRole.Manager), nameof(StaffRole.Cashier)))
            .AddPolicy(AuthPolicies.AnyStaff, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(nameof(StaffRole.Manager), nameof(StaffRole.Cashier), nameof(StaffRole.Waiter)))
            .AddPolicy(AuthPolicies.PrinterOnly, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(nameof(StaffRole.Printer)))
            .AddPolicy(AuthPolicies.TableSession, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(AuthClaims.TableSessionRole));

        return services;
    }

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder api)
    {
        var auth = api.MapGroup("/auth");

        // POST /api/auth/login: herkese açık.
        auth.MapPost("/login", AuthEndpoints.LoginAsync).AllowAnonymous();

        // GET /api/auth/me: giriş yapmış personel.
        auth.MapGet("/me", AuthEndpoints.MeAsync).RequireAuthorization();

        // StaffAdminEndpoints.cs bu dalda henüz yoksa kapalı kalsın:
        // var staff = api.MapGroup("/staff").RequireAuthorization(AuthPolicies.ManagerOnly);
        // staff.MapGet("/", StaffAdminEndpoints.ListAsync);
        // staff.MapPost("/", StaffAdminEndpoints.CreateAsync);
        // staff.MapPatch("/{id:int}", StaffAdminEndpoints.UpdateAsync);

        api.MapApprovalPinEndpoints();
        return api;
    }
}
```[cite: 3]

---

### 2. Adım: `ApprovalPinEndpoints.cs`
Bu dosyayı henüz paylaşmadığın için mevcut kodunu görmem gerekiyor. `backend/src/Kroren.Api/Features/Auth/ApprovalPinEndpoints.cs` dosyasının içeriğini buraya yapıştır, ben de hemen onun da **kopyala-yapıştır hazır** halini atayım.
