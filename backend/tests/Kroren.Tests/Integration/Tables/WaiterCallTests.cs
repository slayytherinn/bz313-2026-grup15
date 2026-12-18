using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Kroren.Api.Data;
using Kroren.Api.Data.Seed;
using Kroren.Api.Features.Auth;
using Kroren.Api.Features.Tables;
using Kroren.Api.Shared.Contract;
using Kroren.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;
using static Kroren.Tests.Integration.Orders.OrderApiTestData;

namespace Kroren.Tests.Integration.Tables;

public sealed class WaiterCallTests : IClassFixture<KrorenApiFactory>
{
    private static readonly HostingEnvironment Development = new() { EnvironmentName = Environments.Development };

    private readonly KrorenApiFactory _factory;

    public WaiterCallTests(KrorenApiFactory factory)
    {
        _factory = factory;
    }

    private async Task<HttpClient> CreateStaffClientAsync(string username, string password = DevelopmentSeedData.DemoPassword)
    {
        // Deneme verisi (garson1, yazici...) test ortamında kendiliğinden yüklenmez; zaten yüklüyse bir şey yapmaz.
        await DevelopmentSeedExtensions.SeedIfDevelopmentAsync(_factory.Services, Development, NullLogger.Instance);

        var client = _factory.CreateClient();
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(username, password));
        loginResponse.EnsureSuccessStatusCode();

        using var doc = JsonDocument.Parse(await loginResponse.Content.ReadAsStringAsync());
        var token = doc.RootElement.GetProperty("accessToken").GetString();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    /// <summary>Her çağrı yeni bir masa ve açık masa oturumu açar; testler birbirinin çağrısını görmez.</summary>
    private async Task<HttpClient> CreateTableSessionClientAsync()
    {
        var table = await ArrangeAsync(_factory);
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", table.Token);
        return client;
    }

    [Fact(DisplayName = "B5.1 · Oturumsuz garson çağırma 401 döner")]
    [Trait("Kural", "B5-1"), Trait("Tur", "Entegrasyon")]
    public async Task CreateWaiterCall_WithoutSession_Returns401()
    {
        // Verilen
        var client = _factory.CreateClient();

        // Ne zaman
        var response = await client.PostAsync("/api/public/waiter-calls", null);

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "B5.1 · Açık çağrı yokken 201, varken 200 döner ve aynı çağrıyı verir")]
    [Trait("Kural", "B5-1"), Trait("Tur", "Entegrasyon")]
    public async Task CreateWaiterCall_FirstReturns201_SecondReturns200()
    {
        // Verilen
        var tableClient = await CreateTableSessionClientAsync();

        // Ne zaman (ilk çağrı)
        var firstResponse = await tableClient.PostAsync("/api/public/waiter-calls", null);

        // O zaman
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        var firstCall = await firstResponse.Content.ReadFromJsonAsync<WaiterCallDto>();
        Assert.NotNull(firstCall);
        Assert.Equal(WaiterCallStatus.Open, firstCall.Status);

        // Ne zaman (ikinci çağrı)
        var secondResponse = await tableClient.PostAsync("/api/public/waiter-calls", null);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, secondResponse.StatusCode);
        var secondCall = await secondResponse.Content.ReadFromJsonAsync<WaiterCallDto>();
        Assert.NotNull(secondCall);
        Assert.Equal(firstCall.Id, secondCall.Id);
    }

    [Fact(DisplayName = "B5.3 · Giriş yapmadan garson çağrıları listelenemez (401)")]
    [Trait("Kural", "B5-3"), Trait("Tur", "Entegrasyon")]
    public async Task ListWaiterCalls_WithoutAuth_Returns401()
    {
        // Verilen
        var client = _factory.CreateClient();

        // Ne zaman
        var response = await client.GetAsync("/api/waiter-calls?status=Open");

        // O zaman
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact(DisplayName = "B5.3 · Printer rolü garson çağrılarını listeleyemez (403)")]
    [Trait("Kural", "B5-3"), Trait("Tur", "Entegrasyon")]
    public async Task ListWaiterCalls_PrinterRole_Returns403()
    {
        // Verilen
        var printerClient = await CreateStaffClientAsync("yazici");

        // Ne zaman
        var response = await printerClient.GetAsync("/api/waiter-calls?status=Open");

        // O zaman
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact(DisplayName = "B5.3 · Garson açık çağrıları listeler ve kapatır (200)")]
    [Trait("Kural", "B5-3"), Trait("Tur", "Entegrasyon")]
    public async Task ListAndCloseWaiterCall_AsWaiter_Returns200()
    {
        // Verilen
        var tableClient = await CreateTableSessionClientAsync();
        var createResponse = await tableClient.PostAsync("/api/public/waiter-calls", null);
        var created = await createResponse.Content.ReadFromJsonAsync<WaiterCallDto>();
        Assert.NotNull(created);

        var waiterClient = await CreateStaffClientAsync("garson1");

        // Ne zaman (listele)
        var listResponse = await waiterClient.GetAsync("/api/waiter-calls?status=Open");

        // O zaman
        Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
        var list = await listResponse.Content.ReadFromJsonAsync<List<WaiterCallDto>>();
        Assert.NotNull(list);
        Assert.Contains(list, c => c.Id == created.Id);

        // Ne zaman (kapat)
        var closeResponse = await waiterClient.PostAsync($"/api/waiter-calls/{created.Id}/close", null);

        // O zaman
        Assert.Equal(HttpStatusCode.OK, closeResponse.StatusCode);
        var closed = await closeResponse.Content.ReadFromJsonAsync<WaiterCallDto>();
        Assert.NotNull(closed);
        Assert.Equal(WaiterCallStatus.Closed, closed.Status);
        Assert.NotNull(closed.ClosedAt);
    }

    [Fact(DisplayName = "B5.3 · Olmayan garson çağrısını kapatma 404 döner")]
    [Trait("Kural", "B5-3"), Trait("Tur", "Entegrasyon")]
    public async Task CloseWaiterCall_NotFound_Returns404()
    {
        // Verilen
        var waiterClient = await CreateStaffClientAsync("garson1");

        // Ne zaman
        var response = await waiterClient.PostAsync("/api/waiter-calls/999999/close", null);

        // O zaman
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
