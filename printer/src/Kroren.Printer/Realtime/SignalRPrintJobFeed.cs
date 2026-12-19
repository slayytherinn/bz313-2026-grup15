using System.Text.Json.Serialization;
using Kroren.Printer.Receipts;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace Kroren.Printer.Realtime;

/// <summary>
/// Sunucunun SignalR hub'ına (CONTRACT Bölüm 7, <c>/hubs/restaurant</c>) bağlanır. Sunucu bu bağlantıyı
/// <c>yazici</c> kimliğine göre <c>printer</c> grubuna ekler; <c>PrintJobCreated</c> olayları buraya gelir.
/// Token, SignalR kütüphanesi tarafından <c>?access_token=</c> ile gönderilir. Bağlantı koparsa
/// kendiliğinden yeniden bağlanmayı denemeyi bırakmaz.
/// </summary>
public sealed class SignalRPrintJobFeed : IPrintJobFeed, IAsyncDisposable
{
    public const string HubPath = "/hubs/restaurant";
    public const string PrintJobCreated = "PrintJobCreated";

    private readonly HubConnection _connection;
    private Func<PrintJob, Task>? _onJob;
    private Func<Task>? _onReconnected;

    public SignalRPrintJobFeed(Uri serverUrl, Func<Task<string?>> accessTokenProvider)
    {
        _connection = new HubConnectionBuilder()
            .WithUrl(new Uri(serverUrl, HubPath), options => options.AccessTokenProvider = accessTokenProvider)
            .WithAutomaticReconnect(new KeepRetrying())
            // Sunucu enum'ları metin olarak gönderir ("New"); backend Program.cs ile aynı ayar.
            .AddJsonProtocol(options => options.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
            .Build();

        _connection.On<PrintJob>(PrintJobCreated, job => _onJob?.Invoke(job) ?? Task.CompletedTask);
        _connection.Reconnected += _ => _onReconnected?.Invoke() ?? Task.CompletedTask;
    }

    public async Task StartAsync(Func<PrintJob, Task> onJob, Func<Task> onReconnected, CancellationToken cancellationToken)
    {
        (_onJob, _onReconnected) = (onJob, onReconnected);
        if (_connection.State == HubConnectionState.Disconnected)
        {
            await _connection.StartAsync(cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => _connection.StopAsync(cancellationToken);

    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    /// <summary>Kopan bağlantıyı hemen, 2 sn, 5 sn, sonra her 10 sn'de bir yeniden dener; vazgeçmez.</summary>
    private sealed class KeepRetrying : IRetryPolicy
    {
        public TimeSpan? NextRetryDelay(RetryContext retryContext) => retryContext.PreviousRetryCount switch
        {
            0 => TimeSpan.Zero,
            1 => TimeSpan.FromSeconds(2),
            2 => TimeSpan.FromSeconds(5),
            _ => TimeSpan.FromSeconds(10),
        };
    }
}
