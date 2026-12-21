// Bu dosya iskelet olarak bir kez yazıldı. İş mantığı, servis kaydı veya uç nokta buraya eklenmez.
// Her özellik kendi klasöründeki modül dosyasında Add<Özellik>Feature ve Map<Özellik>Endpoints metotlarını doldurur.

using System.Text.Json.Serialization;
using Kroren.Api.Data;
using Kroren.Api.Data.Seed;
using Kroren.Api.Features.Auth;
using Kroren.Api.Features.Menu;
using Kroren.Api.Features.Orders;
using Kroren.Api.Features.Payments;
using Kroren.Api.Features.Printing;
using Kroren.Api.Features.Reports;
using Kroren.Api.Features.Tables;
using Kroren.Api.Hubs;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Veritabanı
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("Default")));

// JSON: sabit değerler metin olarak gider ("PendingApproval"), sayı olarak değil (CONTRACT.md Bölüm 1).
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Hatalar ProblemDetails biçiminde döner (CONTRACT.md Bölüm 1.1).
builder.Services.AddProblemDetails();

// Zaman: DateTime.Now yerine TimeProvider kullanılır; testler zamanı sabitleyebilir (CONTRACT.md Bölüm 1).
builder.Services.AddSingleton(TimeProvider.System);

// Anlık bildirim
builder.Services.AddSignalR().AddJsonProtocol(options =>
    options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddRealtimeFeature();

// Özellikler
builder.Services.AddAuthFeature();
builder.Services.AddMenuFeature();
builder.Services.AddTablesFeature();
builder.Services.AddOrdersFeature();
builder.Services.AddPaymentsFeature();
builder.Services.AddReportsFeature();
builder.Services.AddPrintingFeature();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

// Yüklenen ürün görselleri /images/products/... adresinden sunulur.
app.UseStaticFiles();

// Sağlık kontrolü: uygulamanın ayakta olduğunu ve veritabanına bağlanıp bağlanamadığını gösterir.
app.MapGet("/api/health", async (AppDbContext db, CancellationToken ct) =>
{
    bool databaseUp;
    try { databaseUp = await db.Database.CanConnectAsync(ct); }
    catch { databaseUp = false; }

    return Results.Ok(new { status = "ok", database = databaseUp ? "ok" : "unreachable" });
});

var api = app.MapGroup("/api");
api.MapAuthEndpoints();
api.MapMenuEndpoints();
api.MapTablesEndpoints();
api.MapOrdersEndpoints();
api.MapPaymentsEndpoints();
api.MapReportsEndpoints();
api.MapPrintingEndpoints();

app.MapHub<RestaurantHub>("/hubs/restaurant");

await app.SeedDevelopmentDataAsync();
app.Run();

// Testlerin (WebApplicationFactory) uygulamayı başlatabilmesi için.
public partial class Program { }
