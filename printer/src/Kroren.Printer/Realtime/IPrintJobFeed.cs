using Kroren.Printer.Receipts;

namespace Kroren.Printer.Realtime;

/// <summary>
/// Sunucudan canlı gelen fiş işleri (CONTRACT Bölüm 7): <c>/hubs/restaurant</c> üzerinden <c>printer</c>
/// grubuna gönderilen <c>PrintJobCreated</c> olayları. Gerçek bağlantı SignalR'dır (S4d); testlerde sahtesi kullanılır.
/// </summary>
public interface IPrintJobFeed
{
    /// <summary>
    /// Bağlantıyı kurar. <paramref name="onJob"/> her yeni fiş işinde, <paramref name="onReconnected"/>
    /// kopan bağlantı kendiliğinden geri geldiğinde çağrılır. Bağlanılamazsa hata fırlatır.
    /// </summary>
    Task StartAsync(Func<PrintJob, Task> onJob, Func<Task> onReconnected, CancellationToken cancellationToken);

    Task StopAsync(CancellationToken cancellationToken);
}
