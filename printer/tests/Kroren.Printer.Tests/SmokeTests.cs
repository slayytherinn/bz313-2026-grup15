namespace Kroren.Printer.Tests;

/// <summary>
/// Fiş programının derlendiğini ve açıldığını doğrular. Yazıcı ve sunucu gerekmez.
/// </summary>
public class SmokeTests
{
    [Fact(DisplayName = "Altyapı · Fiş programı açılır ve başladığını yazar")]
    [Trait("Tur", "Birim"), Trait("Kural", "Altyapi")]
    public void Main_WritesStartupMessage_AndReturnsZero()
    {
        // Verilen: konsol çıktısı yakalanır
        var original = Console.Out;
        using var output = new StringWriter();
        Console.SetOut(output);

        try
        {
            // Ne zaman: program argümansız çalıştırılır
            var exitCode = Program.Main([]);

            // O zaman: 0 döner ve Türkçe karakterli başlangıç mesajı yazılır
            Assert.Equal(0, exitCode);
            Assert.Contains("Kroren fiş programı başladı.", output.ToString());
        }
        finally
        {
            Console.SetOut(original);
        }
    }
}
