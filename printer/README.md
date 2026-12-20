# Kroren fiş programı

Kasa bilgisayarında çalışan, mutfak fişlerini termal yazıcıdan basan C# konsol programı (`docs/CONTRACT.md` Bölüm 8). Backend çözümünün parçası değildir; kendi çözüm dosyası vardır.

Sahibi: D · Haberleşme ve donanım (Ayşe Sıla).

## Çalıştırma

```powershell
dotnet build printer/Kroren.Printer.slnx
dotnet test printer/Kroren.Printer.slnx
dotnet run --project printer/src/Kroren.Printer -- --ornek   # sunucusuz deneme: örnek fişi konsola basar
dotnet run --project printer/src/Kroren.Printer              # asıl çalışma: Ctrl+C'ye kadar fişleri basar
```

Testler yazıcı, sunucu veya Docker gerektirmez.

Asıl çalışmada program: ayar dosyasını okur → `yazici` ile giriş yapar → `/hubs/restaurant`'a bağlanır → kapalıyken biriken fişleri basar → yeni fiş geldikçe basar. Bağlantı koparsa kendiliğinden yeniden bağlanır ve arada kaçan fişleri basar. Basılan fişlerin listesi `%LOCALAPPDATA%\Kroren\printed-jobs.txt` dosyasında tutulur; aynı fiş iki kez basılmaz.

## Yapı

| Klasör | İçerik |
|---|---|
| `src/Kroren.Printer/` | Program (`Receipts/` fiş metni, `Output/` yazıcı çıktısı, `Server/` sunucu istemcisi, `Processing/` fiş işleyici, `Realtime/` canlı bağlantı ve servis) |
| `tests/Kroren.Printer.Tests/` | xUnit testleri |

Giriş bilgileri (`yazici` kullanıcısı) git'e girmeyen `printer/appsettings.local.json` dosyasında durur (Bölüm 8.3); repoya parola eklenmez.

İlk kurulumda `printer/appsettings.local.example.json` dosyasını aynı klasöre `appsettings.local.json` adıyla kopyalayıp sunucu adresini ve parolayı doldurun.

| Ayar | Anlamı |
|---|---|
| `serverUrl` | Sunucu adresi (ör. `http://localhost:5000`) |
| `username`, `password` | `yazici` kullanıcısının bilgileri |
| `printerHost` | Ağ yazıcısının IP adresi. Boşsa fişler konsola basılır |
| `printerPort` | Yazıcının portu (çoğunlukla 9100) |
| `lineWidth` | Satırdaki karakter sayısı: 80 mm kağıt için 48, 58 mm için 32 |

Dosya başka bir yerdeyse: `dotnet run --project printer/src/Kroren.Printer -- --ayar <yol>`.
