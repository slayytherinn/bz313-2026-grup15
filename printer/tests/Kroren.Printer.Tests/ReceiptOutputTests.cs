using System.Net;
using System.Net.Sockets;
using System.Text;
using Kroren.Printer.Output;

namespace Kroren.Printer.Tests;

/// <summary>
/// Fiş çıktı katmanı: ESC/POS kodlama (PC857), konsol ve ağ yazıcısı (CONTRACT Bölüm 8.1, Risk R6).
/// Gerçek yazıcı gerekmez; ağ yazıcısı yerine bu makinede geçici bir TCP dinleyici kullanılır.
/// </summary>
public class ReceiptOutputTests
{
    private const int HeaderLength = 5; // ESC @ + ESC t n

    private static byte[] Body(byte[] encoded) => encoded[HeaderLength..^EscPosEncoder.FeedAndCut.Length];

    [Theory(DisplayName = "H6 AC1 · Türkçe karakterler yazıcının PC857 kod sayfasındaki baytlara çevrilir")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC1"), Trait("Tur", "Birim")]
    [InlineData("ç", 0x87)] [InlineData("Ç", 0x80)]
    [InlineData("ğ", 0xA7)] [InlineData("Ğ", 0xA6)]
    [InlineData("ı", 0x8D)] [InlineData("İ", 0x98)]
    [InlineData("ö", 0x94)] [InlineData("Ö", 0x99)]
    [InlineData("ş", 0x9F)] [InlineData("Ş", 0x9E)]
    [InlineData("ü", 0x81)] [InlineData("Ü", 0x9A)]
    [InlineData("×", 0xE8)]
    public void Encode_TurkishCharacter_UsesPc857Byte(string character, int expectedByte)
    {
        // Verilen: tek bir Türkçe karakter
        // Ne zaman: ESC/POS'a çevrilir
        var body = Body(new EscPosEncoder().Encode(character));

        // O zaman: PC857'deki karşılığı olan tek bayt gönderilir
        Assert.Equal(new[] { (byte)expectedByte }, body);
    }

    [Fact(DisplayName = "B8-1 · Fiş yazıcıyı sıfırlayıp PC857'yi seçerek başlar, kağıt kesmeyle biter")]
    [Trait("Kural", "B8-1"), Trait("Tur", "Birim")]
    public void Encode_StartsWithInitAndCodePage_EndsWithCut()
    {
        // Verilen: kısa bir fiş metni
        // Ne zaman: ESC/POS'a çevrilir
        var encoded = new EscPosEncoder().Encode("MASA 7\n");

        // O zaman: ESC @, ESC t 13, metin ve GS V 66 0 sırasıyla gelir
        Assert.Equal(new byte[] { 0x1B, 0x40, 0x1B, 0x74, 13 }, encoded[..HeaderLength]);
        Assert.Equal(Encoding.ASCII.GetBytes("MASA 7\n"), Body(encoded));
        Assert.Equal(EscPosEncoder.FeedAndCut, encoded[^EscPosEncoder.FeedAndCut.Length..]);
    }

    [Fact(DisplayName = "B8-1 · PC857'de olmayan → ve • karakterleri çevrilir, fişte ? çıkmaz")]
    [Trait("Kural", "B8-1"), Trait("Tur", "Birim")]
    public void Encode_ArrowAndBullet_AreReplaced()
    {
        // Verilen: düzeltme ve paket satırlarındaki özel karakterler
        // Ne zaman: ESC/POS'a çevrilir
        var body = Body(new EscPosEncoder().Encode("Ayran: 2 → 1\n  • 1 Ayran\n"));

        // O zaman: → yerine ->, • yerine * basılır
        Assert.Equal(Encoding.ASCII.GetBytes("Ayran: 2 -> 1\n  * 1 Ayran\n"), body);
    }

    [Fact(DisplayName = "Altyapı · Konsol çıktısı fiş metnini olduğu gibi yazar")]
    [Trait("Kural", "Altyapi"), Trait("Tur", "Birim")]
    public async Task ConsoleOutput_WritesReceiptText()
    {
        // Verilen: konsol yerine yakalanan bir yazıcı
        using var writer = new StringWriter();

        // Ne zaman: fiş basılır
        await new ConsoleReceiptOutput(writer).PrintAsync("MASA 7\n2 × Mercimek Çorbası\n");

        // O zaman: metin Türkçe karakterleriyle yazılır
        Assert.StartsWith("MASA 7\n2 × Mercimek Çorbası\n", writer.ToString());
    }

    [Fact(DisplayName = "H6 AC1 · Ağ yazıcısına fişin ESC/POS baytları gönderilir")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC1"), Trait("Tur", "Entegrasyon")]
    public async Task NetworkOutput_SendsEncodedBytesToPrinter()
    {
        // Verilen: 9100 portunu taklit eden geçici bir dinleyici
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            var received = ReceiveAllAsync(listener);
            const string text = "MASA 7\n2 × Mercimek Çorbası\n";

            // Ne zaman: fiş ağ yazıcısına basılır
            await new NetworkPrinterOutput("127.0.0.1", port).PrintAsync(text);

            // O zaman: yazıcıya giden baytlar kodlayıcının ürettikleriyle aynıdır
            Assert.Equal(new EscPosEncoder().Encode(text), await received);
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact(DisplayName = "H6 AC2 · Yazıcıya bağlanılamazsa hata verilir (S4 bunu Failed olarak bildirir)")]
    [Trait("Hikaye", "H6"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
    public async Task NetworkOutput_WhenPrinterUnreachable_Throws()
    {
        // Verilen: dinlenmeyen bir port (yazıcı kapalı)
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var output = new NetworkPrinterOutput("127.0.0.1", port, TimeSpan.FromSeconds(3));

        // Ne zaman: fiş basılmaya çalışılır
        var error = await Record.ExceptionAsync(() => output.PrintAsync("MASA 7\n"));

        // O zaman: bağlantı reddedilir ya da süre dolar; ikisi de hata olarak döner
        Assert.True(error is SocketException or OperationCanceledException,
            $"Beklenmeyen sonuç: {error?.GetType().Name ?? "hata yok"}");
    }

    private static async Task<byte[]> ReceiveAllAsync(TcpListener listener)
    {
        using var client = await listener.AcceptTcpClientAsync();
        await using var stream = client.GetStream();
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer); // gönderen bağlantıyı kapatınca biter
        return buffer.ToArray();
    }
}
