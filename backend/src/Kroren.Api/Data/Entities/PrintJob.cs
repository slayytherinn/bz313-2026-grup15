using System.Text.Json;
using Kroren.Api.Shared.Contract;

namespace Kroren.Api.Data.Entities;

/// <summary>
/// Fiş işi. Payload fişin basılacak hâlidir (CONTRACT.md Bölüm 8).
/// docs/CONTRACT.md Bölüm 3 (sürüm 0.6 alanları). Sahibi: Kişi 2 (sipariş, ödeme, kayıt, fiş).
/// </summary>
public class PrintJob
{
    public int Id { get; set; }
    /// <summary>Transfer fişinde boştur; o fiş birden çok siparişe aittir (sürüm 0.6).</summary>
    public int? OrderId { get; set; }
    public PrintJobType Type { get; set; }
    public PrintJobStatus Status { get; set; } = PrintJobStatus.Pending;
    public required JsonDocument Payload { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? PrintedAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }

    public Order? Order { get; set; }
}
