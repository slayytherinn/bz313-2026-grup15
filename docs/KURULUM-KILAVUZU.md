# Kurulum kılavuzu

Bu kılavuz sistemi kuran, ayarlayan ve yedekleyen kişi içindir. Komutlar Windows 11 ve PowerShell içindir.

> **Bugünkü durum:** Aşağıdaki adımlar sistemi **tek bir bilgisayarda deneme amacıyla** kurar. Restoranda canlı kullanım için gerekenler [8. bölümdedir](#8-restoranda-canlı-kullanımdan-önce); oradaki eksikler giderilmeden sistemi gerçek siparişlerle kullanmayın.

**İçindekiler:** [1. Parçalar](#1-parçalar) · [2. Gerekenler](#2-gerekenler) · [3. Kurulum](#3-kurulum) · [4. Ayarlar](#4-ayarlar) · [5. Fiş programı](#5-fiş-programı) · [6. Günlük işletim](#6-günlük-işletim) · [7. Yedekleme](#7-yedekleme-ve-geri-yükleme) · [8. Canlı kullanımdan önce](#8-restoranda-canlı-kullanımdan-önce) · [9. Sorun giderme](#9-sorun-giderme) · [10. Devir bilgileri](#10-devir-bilgileri)

## 1. Parçalar

| Parça | Ne yapar | Adres |
|---|---|---|
| Veritabanı | PostgreSQL 17, Docker'da `kroren-postgres` adıyla çalışır | `localhost:5432` |
| Arka uç | İş kuralları, API ve canlı bildirim | `http://localhost:5000` |
| Ön yüz | Müşteri, kasa ve yönetim ekranları | `http://localhost:5173` |
| Fiş programı | Kasa bilgisayarında çalışır, fişleri yazıcıya gönderir | — |

Açılış sırası hep aynıdır: **veritabanı → arka uç → ön yüz → fiş programı.**

## 2. Gerekenler

| Program | Sürüm | Kurulum komutu | Kontrol |
|---|---|---|---|
| Git | Güncel | `winget install --id Git.Git -e` | `git --version` |
| .NET SDK | 10.0 | `winget install --id Microsoft.DotNet.SDK.10 -e` | `dotnet --version` |
| Docker Desktop | Güncel | `winget install --id Docker.DockerDesktop -e` | `docker info` |
| Node.js | 22 ya da üstü | `winget install --id OpenJS.NodeJS.LTS -e` | `node --version` |

Kurulumlardan sonra bilgisayarı yeniden başlatın ve Docker Desktop'ı açın.

## 3. Kurulum

**1. Projeyi indirin.** Yolunda `#` işareti olmayan bir klasör seçin; ön yüz `C:\#Projeler\...` gibi yollarda açılmaz.

```powershell
git clone https://github.com/slayytherinn/bz313-2026-grup15.git
cd bz313-2026-grup15
```

**2. Veritabanını başlatın.** Komut, veritabanı hazır olunca biter:

```powershell
docker compose up -d --wait
```

**3. Tabloları kurun.** İlk satır yalnızca bir kez gerekir. Uygulama tabloları kendisi kurmaz.

```powershell
dotnet tool install --global dotnet-ef --version 10.0.15
dotnet ef database update --project backend/src/Kroren.Api
```

**4. Arka ucu başlatın.** `Now listening on: http://localhost:5000` yazısını bekleyin, terminali kapatmayın:

```powershell
dotnet run --project backend/src/Kroren.Api
```

**5. Ön yüzü başlatın.** Repo klasöründe ikinci bir terminal açın:

```powershell
cd frontend
npm ci
npm run dev
```

**6. Kontrol edin:**

| Adres | Beklenen |
|---|---|
| <http://localhost:5000/api/health> | `{"status":"ok","database":"ok"}` |
| <http://localhost:5173/giris> | Personel giriş sayfası |
| <http://localhost:5173/masa/k7Qm2xR9vLp4Tn8wYb3Hs1> | Masa 7'nin menüsü |

Bu kurulum **geliştirme ortamında** açılır. Veritabanı boşsa deneme verisi yüklenir: 10 masa, 6 ürün, dört kullanıcı ve Masa 7'de 115 TL borcu kalan örnek bir adisyon. Kullanıcı adları `yonetici`, `kasa1`, `garson1` ve `yazici`'dir. Ortak parola ve yöneticinin onay PIN'i `backend/src/Kroren.Api/Data/Seed/DevelopmentSeedData.cs` dosyasındadır.

## 4. Ayarlar

Arka uç ayarları `backend/src/Kroren.Api/appsettings.json` dosyasından okur. Aynı ayar ortam değişkeni olarak verilirse o geçerli olur. **Gerçek parola ve anahtarları dosyaya yazmayın;** repo herkese açıktır.

| Ortam değişkeni | Anlamı | Varsayılan |
|---|---|---|
| `ASPNETCORE_ENVIRONMENT` | `Development`: deneme verisi yüklenebilir. `Production`: yüklenmez. | `dotnet run` ile `Development`, yayınlanan programda `Production` |
| `ConnectionStrings__Default` | Veritabanı adresi ve parolası | Yerel deneme veritabanı |
| `Jwt__SigningKey` | Oturumları imzalayan gizli anahtar, en az 32 karakter | Yalnızca `Development`'ta var. `Production`'da verilmezse uygulama açılmaz. |
| `Jwt__Issuer`, `Jwt__Audience` | Oturumu veren ve kullanan taraf | `kroren-api`, `kroren-clients` |
| `App__PublicBaseUrl` | QR kodlarının içine yazılan site adresi | `http://localhost:5173` |

**Gizli anahtar üretmek için:**

```powershell
$b = New-Object byte[] 48
[Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
[Convert]::ToBase64String($b)
```

Anahtar değişirse herkesin yeniden giriş yapması, müşterilerin QR kodu yeniden okutması gerekir.

`App__PublicBaseUrl` değişirse basılmış QR kodları eski adresi gösterir. Önce adresi kesinleştirin, sonra QR kodlarını yazdırın.

## 5. Fiş programı

Yazıcının bağlı olduğu kasa bilgisayarında çalışır. Örnek bir fişi ekranda görmek için (sunucu gerekmez):

```powershell
dotnet run --project printer/src/Kroren.Printer -- --ornek
```

**Kurulum:**

1. Ayar dosyasını oluşturup açın. Bu dosya git'e girmez.

    ```powershell
    Copy-Item printer\appsettings.local.example.json printer\appsettings.local.json
    notepad printer\appsettings.local.json
    ```

2. Alanları doldurup kaydedin:

    | Alan | Değer |
    |---|---|
    | `serverUrl` | Arka ucun adresi, ör. `http://localhost:5000` |
    | `username`, `password` | `yazici` hesabı |
    | `printerHost` | Ağ yazıcısının IP adresi. **Boş bırakılırsa fişler ekrana yazılır.** |
    | `printerPort` | Çoğunlukla `9100` |
    | `lineWidth` | 80 mm kağıt için `48`, 58 mm için `32` |

3. Programı başlatın ve açık bırakın:

    ```powershell
    dotnet run --project printer/src/Kroren.Printer
    ```

Program kapalıyken gelen fişler kaybolmaz, açılınca basılır. Basılanların listesi `%LOCALAPPDATA%\Kroren\printed-jobs.txt` dosyasındadır; silmeyin, aynı fişin iki kez basılmasını bu dosya önler.

> Program yalnızca **ağa bağlı** ESC/POS yazıcılarla konuşur; USB ile bağlı yazıcıyı desteklemez. Restorandaki yazıcıyla henüz denenmedi.

## 6. Günlük işletim

**Başlatma:** Docker Desktop'ı açın, sonra repo klasöründe:

| Sıra | Terminal | Komut |
|---|---|---|
| 1 | Birinci | `docker compose up -d --wait` |
| 2 | Birinci | `dotnet run --project backend/src/Kroren.Api` |
| 3 | İkinci | `cd frontend`, ardından `npm run dev` |
| 4 | Üçüncü | `dotnet run --project printer/src/Kroren.Printer` |

**Durdurma:** Açık terminallerde `Ctrl+C`, ardından `docker compose stop`. Veriler silinmez.

> `docker compose down -v` komutundaki `-v` **bütün verileri siler.** Durdurmak için kullanmayın.

**Yeni sürüme geçme:** Önce [yedek alın](#7-yedekleme-ve-geri-yükleme), programları durdurun, sonra:

```powershell
git pull origin main
docker compose up -d --wait
dotnet ef database update --project backend/src/Kroren.Api
cd frontend
npm ci
```

## 7. Yedekleme ve geri yükleme

Yedeklenecek iki şey vardır:

| Ne | Nerede |
|---|---|
| Veritabanı: menü, siparişler, ödemeler, personel, raporlar | Docker'daki `kroren-postgres` |
| Ürün fotoğrafları | `backend\src\Kroren.Api\wwwroot\images\products\` |

Yedeği her gün, günü kapattıktan sonra alın ve başka bir diske ya da bilgisayara kopyalayın. Yedekte satış bilgileri ve personel adları bulunur; yalnızca yetkili kişilerin erişebileceği bir yerde saklayın.

### Yedek alma

Repo klasöründe, veritabanı açıkken çalıştırın. Program çalışırken de alınabilir.

```powershell
$klasor = "C:\KrorenYedek\$(Get-Date -Format yyyy-MM-dd-HHmm)"
New-Item -ItemType Directory -Force $klasor | Out-Null
docker exec kroren-postgres pg_dump -U kroren -d kroren -Fc -f /tmp/kroren.dump
docker cp kroren-postgres:/tmp/kroren.dump "$klasor\kroren.dump"
Copy-Item -Recurse backend\src\Kroren.Api\wwwroot\images\products "$klasor\products"
Get-ChildItem $klasor
```

Listede `kroren.dump` dosyasını ve `products` klasörünü görmelisiniz.

### Geri yükleme

> Geri yükleme, veritabanındaki **şu anki verilerin yerine** yedektekileri koyar. Önce şu anki hâlin de yedeğini alın.

1. Arka ucu ve fiş programını `Ctrl+C` ile durdurun. Veritabanı açık kalsın.
2. `$klasor` satırına geri yükleyeceğiniz yedeğin yolunu yazıp çalıştırın:

    ```powershell
    $klasor = "C:\KrorenYedek\2026-12-23-0130"
    docker cp "$klasor\kroren.dump" kroren-postgres:/tmp/kroren.dump
    docker exec kroren-postgres pg_restore -U kroren -d kroren --clean --if-exists --no-owner --single-transaction /tmp/kroren.dump
    Copy-Item -Recurse -Force "$klasor\products\*" backend\src\Kroren.Api\wwwroot\images\products
    ```

3. Komut hata yazmadıysa arka ucu başlatın ve son siparişleri **Geçmiş siparişler** ekranından kontrol edin.

Hata olursa veritabanı eski hâlinde kalır; yarım geri yükleme olmaz. Yeni bir bilgisayara taşırken 3. bölümün ilk iki adımını yapın, sonra yedeği geri yükleyin; tablolar yedekten gelir.

Bu komutlar 23.12.2026'da deneme verisi ve bir deneme fotoğrafıyla sınandı; veritabanı yedeği boş bir veritabanına da geri yüklendi. **Teslimden önce bu adımları restorandan bir kişiyle birlikte deneyin.**

## 8. Restoranda canlı kullanımdan önce

Bu adımlar için repoda henüz hazır bir çözüm yoktur; ekibin karar vermesi ve tamamlaması gerekir.

| # | Gereken | Neden | Durum |
|---|---|---|---|
| 1 | **HTTPS ve alan adı** | `http://` adresinde personel parolaları ve oturum bilgileri ağda şifresiz gider. | ❌ Yok |
| 2 | **Ön yüzün yayınlanması** | `npm run dev` geliştirme içindir. `npm run build` çıktısını sunan ve `/api`, `/images`, `/hubs` isteklerini arka uca ileten bir web sunucusu gerekir (ör. Caddy ya da nginx). Arka uç, ön yüz sayfalarını sunmaz. | ❌ Yok |
| 3 | **İlk yönetici hesabı** | `Production` ortamında boş veritabanında hiç kullanıcı yoktur ve ekrandan ilk yöneticiyi oluşturma yolu yoktur. | ❌ Yok |
| 4 | **Sunucu** | Sistemin nerede çalışacağı ve ücretini kimin ödeyeceği belirlenmelidir. | ❓ Karar verilmedi |
| 5 | **Gizli değerler** | Repodaki veritabanı parolası, geliştirme anahtarı ve deneme parolaları herkese açıktır. Hepsi değiştirilmelidir. | Kuran kişi yapar |
| 6 | **Veritabanı portu** | `docker-compose.yml` 5432 portunu ağa açar. Canlıda `"127.0.0.1:5432:5432"` olmalıdır. | Kuran kişi yapar |
| 7 | **Yazıcı denemesi** | Bağlantı türü, kağıt genişliği ve Türkçe karakterler gerçek yazıcıda görülmelidir. | ❌ Denenmedi |
| 8 | **Otomatik başlatma ve yedek** | Bilgisayar yeniden açılınca programlar kendiliğinden başlamaz, yedek kendiliğinden alınmaz. | ❌ Yok |

**Arka ucun canlı çalıştırılması.** Aşağıdaki kısım denendi: yayınlanan program `Production` ortamında bu ayarlarla açılıyor ve deneme verisi yüklemiyor.

```powershell
dotnet publish backend/src/Kroren.Api -c Release -o C:\Kroren\api
cd C:\Kroren\api
$env:ASPNETCORE_ENVIRONMENT = "Production"
$env:ConnectionStrings__Default = "Host=localhost;Port=5432;Database=kroren;Username=kroren;Password=<parola>"
$env:Jwt__SigningKey = "<4. bölümde ürettiğiniz anahtar>"
$env:App__PublicBaseUrl = "https://<alan adınız>"
.\Kroren.Api.exe --urls http://localhost:5000
```

Program kendi klasöründen başlatılmalıdır. Ürün fotoğrafları da `C:\Kroren\api\wwwroot\images\products` altına kaydedilir; 7. bölümdeki fotoğraf yolunu buna göre değiştirin.

## 9. Sorun giderme

| Belirti | Çözüm |
|---|---|
| `failed to connect to the docker API` | Docker Desktop kapalı. Açın, bir dakika bekleyin. |
| Sağlık kontrolünde `"database":"unreachable"` | Veritabanı kapalı: `docker compose up -d --wait` |
| `port is already allocated` ya da `address already in use` | 5432, 5000 veya 5173 portunu başka bir program kullanıyor. Eski terminali kapatın. |
| `Deneme verisi yüklenmedi: uygulanmamış migration var` | `dotnet ef database update --project backend/src/Kroren.Api` |
| `Jwt:SigningKey en az 32 bayt olmalı` | `Production` ortamında `Jwt__SigningKey` verilmemiş; 4. bölüme bakın. |
| Tarayıcıda "Bağlantı hatası" | Arka uç çalışmıyor. Sağlık kontrolü adresini açın. |
| `Failed to resolve import` | `frontend` klasöründe `npm ci` çalıştırın. |
| Ön yüz açılmıyor, klasör yolunda `#` var | Projeyi `#` içermeyen bir klasöre taşıyın. |
| Fiş programı giriş yapamıyor | `printer\appsettings.local.json` içindeki parolayı kontrol edin, dosyayı kaydettiğinizden emin olun. |
| Fişler yazıcıya değil ekrana çıkıyor | `printerHost` boş; yazıcının IP adresini yazın. |

## 10. Devir bilgileri

Teslimden önce ekip ve müşteri birlikte dolduracaktır.

| Konu | Kim / nerede |
|---|---|
| Sunucu ve alan adı (kim ödeyecek, kim yeniden başlatacak) | _Karar verilmedi_ |
| Yönetici hesabının sahibi | _Karar verilmedi_ |
| Gizli anahtar ve parolaların saklandığı yer | _Karar verilmedi_ |
| Yedekleri alan kişi ve yedeklerin yeri | _Karar verilmedi_ |
| Teslimden sonra hataları düzeltecek kişi ve süre | _Karar verilmedi_ |
| GitHub deposunun yöneticisi | `slayytherinn` |
