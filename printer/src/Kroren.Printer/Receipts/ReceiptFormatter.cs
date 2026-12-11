using System.Globalization;
using System.Text;

namespace Kroren.Printer.Receipts;

/// <summary>
/// Fiş işinden mutfakta basılacak metni üretir (CONTRACT Bölüm 8.1). Yazıcıdan bağımsızdır;
/// metni yazıcıya göndermek çıktı katmanının (S3) işidir. Fişte fiyat yazmaz.
/// </summary>
public sealed class ReceiptFormatter(int width = 32)
{
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly TimeZoneInfo Istanbul = FindIstanbulTimeZone();

    public string Format(PrintJob job)
    {
        var separator = new string('-', width);
        var sb = new StringBuilder();

        var header = Header(job);
        if (header is not null)
        {
            sb.Append(header).Append('\n');
        }

        var localTime = TimeZoneInfo.ConvertTime(job.CreatedAt, Istanbul);
        sb.Append("MASA ").Append(job.TableNo).Append('\n');
        if (job.OrderId is int orderId)
        {
            sb.Append("Sipariş: ").Append(orderId).Append('\n');
        }
        sb.Append("Saat: ").Append(localTime.ToString("dd.MM.yyyy HH:mm", Turkish)).Append('\n');
        sb.Append(separator).Append('\n');

        foreach (var line in job.Lines)
        {
            sb.Append(LineText(job.Type, line)).Append('\n');
            foreach (var ingredient in line.RemovedIngredients)
            {
                sb.Append("  - ").Append(Without(ingredient)).Append('\n');
            }
            foreach (var item in line.BundleItems)
            {
                sb.Append("  • ").Append(item.Quantity).Append(" × ").Append(item.Name).Append('\n');
            }
        }

        sb.Append(separator).Append('\n');

        if (!string.IsNullOrWhiteSpace(job.Note))
        {
            var label = job.Type is PrintJobType.Update or PrintJobType.Cancel ? "Neden: " : "Not: ";
            sb.Append(label).Append(job.Note.Trim()).Append('\n');
        }

        return sb.ToString();
    }

    private static string? Header(PrintJob job) => job.Type switch
    {
        PrintJobType.Update => "DÜZELTME",
        PrintJobType.Cancel => "İPTAL",
        PrintJobType.Transfer => $"MASA DEĞİŞİKLİĞİ: Masa {job.PreviousTableNo} → Masa {job.TableNo}",
        _ => null,
    };

    private static string LineText(PrintJobType type, PrintJobLine line) => type switch
    {
        PrintJobType.Cancel => $"İPTAL: {line.PreviousQuantity ?? line.Quantity} × {line.Name}",
        PrintJobType.Update when line.Quantity == 0 => $"İPTAL: {line.PreviousQuantity ?? 0} × {line.Name}",
        PrintJobType.Update when line.PreviousQuantity is int previous && previous > 0
            => $"{line.Name}: {previous} → {line.Quantity}",
        _ => $"{line.Quantity} × {line.Name}",
    };

    /// <summary>
    /// "Limon" → "Limonsuz", "Soğan" → "Soğansız", "Domates" → "Domatessiz", "Süt" → "Sütsüz".
    /// Ek, son ünlüye göre seçilir (büyük ünlü uyumu).
    /// </summary>
    public static string Without(string ingredient)
    {
        var name = ingredient.Trim();
        var lower = name.ToLower(Turkish);

        for (var i = lower.Length - 1; i >= 0; i--)
        {
            var suffix = lower[i] switch
            {
                'a' or 'ı' => "sız",
                'e' or 'i' => "siz",
                'o' or 'u' => "suz",
                'ö' or 'ü' => "süz",
                _ => null,
            };
            if (suffix is not null)
            {
                return name + suffix;
            }
        }

        return name + " olmadan";
    }

    private static TimeZoneInfo FindIstanbulTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
        catch (Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            // Eski Windows sürümlerinde IANA adı bulunamazsa Windows adı denenir.
            return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time");
        }
    }
}
