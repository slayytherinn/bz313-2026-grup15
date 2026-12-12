using System.Net.Sockets;

namespace Kroren.Printer.Output;

/// <summary>
/// Ağa bağlı (Ethernet) termal yazıcıya fişi ham ESC/POS olarak gönderir. Bu yazıcılar
/// genellikle 9100 numaralı portu dinler. Bağlanılamaz veya süre dolarsa hata fırlatır.
/// </summary>
public sealed class NetworkPrinterOutput(string host, int port = 9100, TimeSpan? timeout = null, EscPosEncoder? encoder = null)
    : IReceiptOutput
{
    /// <summary>CONTRACT 8.1: fiş en geç 5 saniye içinde basılmalı.</summary>
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(5);

    private readonly EscPosEncoder _encoder = encoder ?? new EscPosEncoder();

    public async Task PrintAsync(string receiptText, CancellationToken cancellationToken = default)
    {
        var bytes = _encoder.Encode(receiptText);

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout ?? DefaultTimeout);

        using var client = new TcpClient();
        await client.ConnectAsync(host, port, timeoutSource.Token);
        await using var stream = client.GetStream();
        await stream.WriteAsync(bytes, timeoutSource.Token);
        await stream.FlushAsync(timeoutSource.Token);
    }
}
