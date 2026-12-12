namespace Kroren.Printer.Output;

/// <summary>
/// Fiş metnini bir yere basar (konsol, ağ yazıcısı, ileride USB yazıcı).
/// Basılamazsa hata fırlatır; sonucu sunucuya bildirmek S4'ün işidir (CONTRACT Bölüm 8.2).
/// </summary>
public interface IReceiptOutput
{
    Task PrintAsync(string receiptText, CancellationToken cancellationToken = default);
}

/// <summary>Yazıcı yokken deneme için fişi konsola yazar.</summary>
public sealed class ConsoleReceiptOutput(TextWriter? writer = null) : IReceiptOutput
{
    public async Task PrintAsync(string receiptText, CancellationToken cancellationToken = default)
    {
        var target = writer ?? Console.Out;
        await target.WriteAsync(receiptText.AsMemory(), cancellationToken);
        await target.WriteLineAsync();
        await target.FlushAsync(cancellationToken);
    }
}
