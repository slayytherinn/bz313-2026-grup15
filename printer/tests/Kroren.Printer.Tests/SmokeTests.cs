namespace Kroren.Printer.Tests;

/// <summary>
/// Fiş programının derlendiğini ve açıldığını doğrular. Yazıcı ve sunucu gerekmez.
/// </summary>
public class SmokeTests
{
    [Fact(DisplayName = "Altyapı · Fiş programı deneme modunda açılır ve örnek fişi basar")]
    [Trait("Tur", "Birim"), Trait("Kural", "Altyapi")]
    public async Task Main_WithSampleFlag_PrintsSampleReceipt_AndReturnsZero()
    {
        // Verilen: konsol çıktısı yakalanır
        var original = Console.Out;
        using var output = new StringWriter();
        Console.SetOut(output);

        try
        {
            // Ne zaman: program sunucuya bağlanmadan deneme modunda çalıştırılır
            var exitCode = await Program.Main(["--ornek"]);

            // O zaman: 0 döner, başlangıç mesajı ve Türkçe karakterli örnek fiş yazılır
            Assert.Equal(0, exitCode);
            Assert.Contains("Kroren fiş programı başladı.", output.ToString());
            Assert.Contains("2 × Mercimek Çorbası", output.ToString());
        }
        finally
        {
            Console.SetOut(original);
        }
    }

    [Fact(DisplayName = "B8-3 · Ayar dosyası yoksa program ne yapılacağını söyleyip 1 ile çıkar")]
    [Trait("Kural", "B8-3"), Trait("Tur", "Birim")]
    public async Task Main_WithMissingSettingsFile_ReturnsOne()
    {
        // Verilen: verilen yolda ayar dosyası yok
        var originalError = Console.Error;
        using var error = new StringWriter();
        Console.SetError(error);

        try
        {
            // Ne zaman: program bu yolla çalıştırılır
            var exitCode = await Program.Main(["--ayar", Path.Combine(Path.GetTempPath(), $"yok-{Guid.NewGuid():N}.json")]);

            // O zaman: sunucuya hiç bağlanmadan anlaşılır bir mesajla durur
            Assert.Equal(1, exitCode);
            Assert.Contains("appsettings.local.example.json", error.ToString());
        }
        finally
        {
            Console.SetError(originalError);
        }
    }
}
