using System.Text.Json;

namespace Kroren.Printer.Server;

/// <summary>
/// Fiş programının sunucu ayarları. Kasa bilgisayarında git'e girmeyen
/// <c>printer/appsettings.local.json</c> dosyasında durur (CONTRACT Bölüm 8.3); repoya parola girmez.
/// Örnek biçim: <c>printer/appsettings.local.example.json</c>.
/// <c>PrinterHost</c> boşsa fişler konsola basılır (yazıcısız deneme). 80 mm kağıda satırda 48 karakter sığar.
/// </summary>
public sealed record PrinterSettings(
    string ServerUrl,
    string Username,
    string Password,
    string? PrinterHost = null,
    int PrinterPort = 9100,
    int LineWidth = 48)
{
    public const string FileName = "appsettings.local.json";

    public static PrinterSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            throw new InvalidOperationException($"Ayar dosyası bulunamadı: {path}. appsettings.local.example.json dosyasını kopyalayıp doldurun.");
        }

        var settings = JsonSerializer.Deserialize<PrinterSettings>(File.ReadAllText(path), PrintServerJson.Options);
        if (settings is null
            || string.IsNullOrWhiteSpace(settings.ServerUrl)
            || string.IsNullOrWhiteSpace(settings.Username)
            || string.IsNullOrWhiteSpace(settings.Password))
        {
            throw new InvalidOperationException($"Ayar dosyasında serverUrl, username ve password dolu olmalı: {path}");
        }

        return settings;
    }
}
