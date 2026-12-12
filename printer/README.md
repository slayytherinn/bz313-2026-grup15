# Kroren fiş programı

Kasa bilgisayarında çalışan, mutfak fişlerini termal yazıcıdan basan C# konsol programı (`docs/CONTRACT.md` Bölüm 8). Backend çözümünün parçası değildir; kendi çözüm dosyası vardır.

Sahibi: D · Haberleşme ve donanım (Ayşe Sıla).

## Çalıştırma

```powershell
dotnet build printer/Kroren.Printer.slnx
dotnet test printer/Kroren.Printer.slnx
dotnet run --project printer/src/Kroren.Printer
```

Testler yazıcı, sunucu veya Docker gerektirmez.

## Yapı

| Klasör | İçerik |
|---|---|
| `src/Kroren.Printer/` | Program (`Receipts/` fiş metni, `Output/` yazıcı çıktısı, `Server/` sunucu istemcisi) |
| `tests/Kroren.Printer.Tests/` | xUnit testleri |

Giriş bilgileri (`yazici` kullanıcısı) git'e girmeyen `printer/appsettings.local.json` dosyasında durur (Bölüm 8.3); repoya parola eklenmez.

İlk kurulumda `printer/appsettings.local.example.json` dosyasını aynı klasöre `appsettings.local.json` adıyla kopyalayıp sunucu adresini ve parolayı doldurun.
