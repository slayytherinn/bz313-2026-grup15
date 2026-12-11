using System.Text;

namespace Kroren.Printer.Output;

/// <summary>
/// Fiş metnini termal yazıcının anlayacağı ESC/POS baytlarına çevirir:
/// yazıcıyı sıfırla → Türkçe kod sayfasını (PC857) seç → metin → kağıdı kes.
/// Yazıcı modeli belli olunca (Risk R6) kod sayfası numarası gerekirse değiştirilir.
/// </summary>
public sealed class EscPosEncoder(byte codePageNumber = EscPosEncoder.Pc857CodePageNumber)
{
    /// <summary>Epson ve uyumlu yazıcılarda "ESC t 13" PC857 (Türkçe) kod sayfasını seçer.</summary>
    public const byte Pc857CodePageNumber = 13;

    public static readonly byte[] Initialize = [0x1B, 0x40];            // ESC @
    public static readonly byte[] FeedAndCut = [0x1D, 0x56, 0x42, 0x00]; // GS V 66 0: kesme yerine kadar ilerlet ve kes

    private static readonly Encoding Pc857 = CreatePc857();

    public byte[] Encode(string receiptText)
    {
        var bytes = new List<byte>();
        bytes.AddRange(Initialize);
        bytes.AddRange([0x1B, 0x74, codePageNumber]);                  // ESC t n
        bytes.AddRange(Pc857.GetBytes(ReplaceUnsupported(receiptText)));
        bytes.AddRange(FeedAndCut);
        return [.. bytes];
    }

    /// <summary>PC857'de olmayan karakterler yazıcıda "?" çıkmasın diye en yakın karşılığına çevrilir.</summary>
    public static string ReplaceUnsupported(string text) => text
        .Replace("→", "->")
        .Replace("•", "*")
        .Replace("\r\n", "\n");

    private static Encoding CreatePc857()
    {
        // 857 gibi eski kod sayfaları .NET'te bu sağlayıcı kaydedilince kullanılabilir.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(857, new EncoderReplacementFallback("?"), DecoderFallback.ReplacementFallback);
    }
}
