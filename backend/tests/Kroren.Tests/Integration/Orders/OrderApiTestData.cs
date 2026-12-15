using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Entities;
using Kroren.Api.Features.Auth;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Tests.Integration.Orders;

/// <summary>Masa, açık masa oturumu ve küçük bir menü. Her çağrı yeni bir masa açar; testler aynı veritabanında çakışmaz.</summary>
internal sealed record OrderTestTable(
    int TableId, int TableNo, string Token, int SoupId, int LemonId, int DoughId, int AyranId, int SoldOutId, int BundleId);

internal static class OrderApiTestData
{
    private static int _lastTableNo = 600;

    private static LocalizedText Tr(string text) => new() { Tr = text };

    public static async Task<OrderTestTable> ArrangeAsync(KrorenApiFactory factory, bool revokedSession = false)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTimeOffset.UtcNow;

        var table = new DiningTable { No = Interlocked.Increment(ref _lastTableNo), QrKey = Guid.NewGuid().ToString("N") };
        var category = new Category { Name = Tr("Test kategorisi"), SortOrder = 1 };

        // Mercimek 90 TL (Limon çıkarılabilir, Hamur çıkarılamaz), Ayran 35 TL, tükenmiş Künefe, Çorba + Ayran paketi.
        var soup = new Product { Category = category, Name = Tr("Mercimek Çorbası"), Price = 90.00m };
        var lemon = new Ingredient { Name = Tr("Limon") };
        var dough = new Ingredient { Name = Tr("Hamur"), IsRemovable = false };
        soup.Ingredients.Add(lemon);
        soup.Ingredients.Add(dough);
        var ayran = new Product { Category = category, Name = Tr("Ayran"), Price = 35.00m };
        var soldOut = new Product { Category = category, Name = Tr("Künefe"), Price = 120.00m, IsSoldOut = true };
        var bundle = new Product { Category = category, Name = Tr("Çorba + Ayran Menü"), Price = 110.00m, IsBundle = true };
        bundle.BundleItems.Add(new BundleItem { Product = soup, Quantity = 1 });
        bundle.BundleItems.Add(new BundleItem { Product = ayran, Quantity = 1 });

        var session = new TableSession { Id = Guid.NewGuid(), Table = table, CreatedAt = now, ExpiresAt = now.AddHours(3) };
        if (revokedSession)
        {
            session.RevokedAt = now;
            session.RevokeReason = SessionEndReason.BillClosed;
        }

        db.AddRange(table, category, soup, ayran, soldOut, bundle, session);
        await db.SaveChangesAsync();

        var token = factory.Services.GetRequiredService<TokenService>()
            .CreateTableSessionToken(session.Id, table.Id, table.No).Token;

        return new OrderTestTable(table.Id, table.No, token, soup.Id, lemon.Id, dough.Id, ayran.Id, soldOut.Id, bundle.Id);
    }

    public static HttpClient Client<TEntry>(WebApplicationFactory<TEntry> factory, string token) where TEntry : class
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Sipariş gönderir. key boş metinse Idempotency-Key başlığı eklenmez.</summary>
    public static Task<HttpResponseMessage> SubmitAsync(HttpClient client, object body, string? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/public/orders") { Content = JsonContent.Create(body) };
        key ??= Guid.NewGuid().ToString();
        if (key.Length > 0)
            request.Headers.Add("Idempotency-Key", key);
        return client.SendAsync(request);
    }

    /// <summary>Masa 7 örneği: 2 Mercimek (Limonsuz) + 1 Ayran = 215,00 TL (CONTRACT Bölüm 9).</summary>
    public static object SampleOrder(OrderTestTable t) => new
    {
        items = new object[]
        {
            new { productId = t.SoupId, quantity = 2, removedIngredientIds = new[] { t.LemonId } },
            new { productId = t.AyranId, quantity = 1, removedIngredientIds = Array.Empty<int>() },
        },
        customerNote = "Çorbalar sıcak olsun.",
    };

    public static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
