# Kroren POS · QR ile sipariş ve adisyon sistemi

[![testler](https://github.com/slayytherinn/bz313-2026-grup15/actions/workflows/test.yml/badge.svg?branch=main)](https://github.com/slayytherinn/bz313-2026-grup15/actions/workflows/test.yml)

Kroren Restoran'ın Kayseri şubesi için geliştirilen web tabanlı sipariş ve kasa sistemi. Müşteri masadaki QR kodu okutup telefonundan sipariş verir, kasiyer siparişi onaylar, fiş mutfağa gider, hesap kasada parça parça ödenebilir.

Erciyes Üniversitesi BZ 313 Yazılım Mühendisliği dersinin dönem projesidir (2026, Grup 15).

![Müşteri ekranı: menü, malzeme çıkarma, sepet ve sipariş durumu](docs/kilavuz-gorselleri/musteri.png)

## Hangi sorunu çözüyor?

| Restoranın yaşadığı sorun | Kroren POS'ta |
|---|---|
| Karışık ödemede tutar hesaptan iki kez düşüyor, görevli elle düzeltiyor | Kalan tutar her zaman kayıtlardan hesaplanır; aynı ödeme iki kez kaydedilmez |
| Kasada düzeltilen sipariş eski hâliyle görünüyor | Düzeltme kasa ekranına anında yansır, mutfağa düzeltme fişi gider |
| Gün sonu rakamları tutmuyor | Nakit ve kart toplamları ayrı ayrı raporlanır |

## Kim, ne yapabiliyor?

| Kullanıcı | Yapabildikleri |
|---|---|
| **Müşteri** (giriş yok) | QR ile menüyü açma, Türkçe / İngilizce / Çince menü, malzeme çıkarma, sepet ve not, sipariş durumunu izleme |
| **Kasiyer** | Sipariş onaylama, reddetme, düzeltme ve iptal; tutar ya da ürün seçerek parçalı ödeme; masa aktarma; basılamayan fişi yeniden basma |
| **Garson** | Siparişleri, masaları ve adisyonları görüntüleme |
| **Yönetici** | Hepsi, ayrıca menü, fiyat, "tükendi" işareti, paket menü, masalar ve QR kodları, personel, gün sonu raporu |
| **Fiş programı** | Onaylanan siparişin fişini mutfak yazıcısından basma |

**Kapsam dışı:** müşteri hesabı, internetten ödeme, POS cihazı ve yazar kasa bağlantısı, yemek kartı entegrasyonu, stok adedi takibi, masa birleştirme, rezervasyon, paket servis ve internetsiz çalışma.

![Kasa ekranı: onay bekleyen sipariş ve masalar](docs/kilavuz-gorselleri/kasa.png)

## Hızlı başlangıç

Gerekenler: [Git](https://git-scm.com), [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), [Docker Desktop](https://www.docker.com/products/docker-desktop/) (açık olmalı) ve [Node.js](https://nodejs.org) 22 ya da üstü. Komutlar Windows PowerShell içindir.

> Projeyi, yolunda `#` işareti olmayan bir klasöre indirin. Ön yüz `C:\#Projeler\...` gibi yollarda açılmıyor.

**1. İndirin, veritabanını ve tabloları hazırlayın:**

```powershell
git clone https://github.com/slayytherinn/bz313-2026-grup15.git
cd bz313-2026-grup15
docker compose up -d --wait
dotnet tool install --global dotnet-ef --version 10.0.15
dotnet ef database update --project backend/src/Kroren.Api
```

**2. Arka ucu başlatın** ve terminali açık bırakın:

```powershell
dotnet run --project backend/src/Kroren.Api
```

**3. Ön yüzü başlatın** (repo klasöründe açtığınız ikinci bir terminalde):

```powershell
cd frontend
npm ci
npm run dev
```

**4. Tarayıcıda açın:**

| Ekran | Adres |
|---|---|
| Müşteri menüsü (Masa 7) | <http://localhost:5173/masa/k7Qm2xR9vLp4Tn8wYb3Hs1> |
| Personel girişi | <http://localhost:5173/giris> |
| Sağlık kontrolü | <http://localhost:5000/api/health> → `{"status":"ok","database":"ok"}` |

İlk açılışta deneme verisi kendiliğinden yüklenir: 10 masa, 6 ürün ve dört kullanıcı (`yonetici`, `kasa1`, `garson1`, `yazici`). Ortak deneme parolası [`DevelopmentSeedData.cs`](backend/src/Kroren.Api/Data/Seed/DevelopmentSeedData.cs) dosyasındaki `DemoPassword` değeridir; yalnızca yerel deneme içindir.

Kapatmak için iki terminalde `Ctrl+C`, ardından `docker compose stop`. Fiş programı, ayarlar, yedekleme ve sorun giderme için [Kurulum kılavuzu](docs/KURULUM-KILAVUZU.md)'na bakın.

## Belgeler

| Belge | Kimin için |
|---|---|
| [Kullanıcı kılavuzu](docs/KULLANICI-KILAVUZU.md) | Restoran çalışanları: ekranlar nasıl kullanılır |
| [Kurulum kılavuzu](docs/KURULUM-KILAVUZU.md) | Sistemi kuran kişi: kurulum, ayarlar, yedekleme |
| [Geliştirici belgesi](docs/GELISTIRICI-BELGESI.md) | Projeyi devralan geliştirici: mimari, kararlar, veri modeli |
| [Ortak sözleşme](docs/CONTRACT.md) | Geliştiriciler: iş kuralları, API, yetkiler, olaylar |
| [Katkı kuralları](CONTRIBUTING.md) | Ekip: dal, PR ve inceleme düzeni |
| [Gereksinim ve risk raporu](docs/Grup15_Gereksinim_ve_Risk_Raporu.pdf) | Hikâyeler, kabul ölçütleri, riskler |
| [Görüşme](docs/gorusmeler) ve [toplantı](docs/toplantilar) tutanakları | Kararların geçmişi |

## Teknolojiler ve klasörler

| Klasör | İçerik | Teknoloji |
|---|---|---|
| `backend/` | API, iş kuralları, canlı bildirim, veritabanı şeması | .NET 10, ASP.NET Core, EF Core, SignalR, PostgreSQL 17 |
| `frontend/` | Müşteri, kasa ve yönetim ekranları | React 19, TypeScript, Vite |
| `printer/` | Kasa bilgisayarında çalışan fiş programı | .NET 10 konsol uygulaması |
| `tests/load/` | Yük ve stres testleri | k6 |
| `docs/` | Sözleşme, kılavuzlar, raporlar, tutanaklar | — |

## Testler

| Takım | Test sayısı | Sonuç (25.12.2026) |
|---|---|---|
| Arka uç (gerçek PostgreSQL ile) | 607 | ✅ Hepsi geçti |
| Ön yüz | 1070 | ✅ Hepsi geçti |
| Fiş programı | 60 | ✅ Hepsi geçti |

```powershell
dotnet test backend/Kroren.slnx            # Docker Desktop açık olmalı
dotnet test printer/Kroren.Printer.slnx
cd frontend; npm test
```

Üç takım da her push ve PR'da GitHub Actions'ta çalışır; kırmızı PR birleştirilmez.

**Yük testi (22.12.2026):** 20 masa aynı anda sipariş verdiğinde en yavaş yanıt 117 ms, kasaya en geç bildirim 108 ms sürdü; hedef 2000 ms'ydi. 300 siparişin hiçbiri kaybolmadı. Ölçüm tek bilgisayarda yapıldı; ayrıntılar [`tests/load/README.md`](tests/load/README.md) içindedir.

## Bilinen kusurlar

| Sorun | Geçici çözüm |
|---|---|
| Bekleyen sipariş varken hesabın tamamı ödenirse adisyon kapanıyor, sonradan onaylanan sipariş tahsil edilemiyor ([#110](https://github.com/slayytherinn/bz313-2026-grup15/issues/110)) | Ödeme almadan önce masanın bekleyen siparişini onaylayın ya da reddedin |
| 05.00'ten önce gelip onaylanmayan sipariş, 05.00'ten sonra kasa listesinde görünmüyor; ekrandan onaylanamıyor, reddedilemiyor ve içinde bulunulan günün kapatılmasını engelliyor | Kapanışta bekleyen sipariş bırakmayın |
| Müşteri sayfayı yenileyince gönderdiği siparişin durumu ekrandan kayboluyor; aynı masadaki telefonlar birbirinin siparişini göstermiyor | Sipariş kasada durur, yeniden göndermeyin; durumunu görevliye sorun |
| Müşteri ekranında **Garson çağır** düğmesi yok; sunucu ve kasa tarafı hazır | — |
| Ürüne yüklenen fotoğraf kaldırılamıyor | Yeni bir fotoğraf yükleyerek değiştirin |

**Henüz denenmeyenler:** gerçek termal yazıcı, restoranın Wi-Fi ağı ve gerçek telefonlar.

## Ekip

| Kişi | Numara | İş kolu |
|---|---|---|
| Samet Arat | 1030510860 | Veri |
| Elif Naz Bahçeli | 1030510830 | Veri |
| Aybala Gökçe Demir | 1030510892 | Arka uç |
| Esra Acar | 1030510667 | Arka uç |
| Roaa Salem | 1030510414 | Ön yüz |
| Sude Ciğer | 1030510872 | Ön yüz |
| Ayşe Sıla Doğan | 1030510841 | Haberleşme ve donanım |
| Özge Candan | 1030510847 | Haberleşme ve donanım |

**Müşteri:** Kroren Restoran, Kayseri şubesi · yetkili Kadir Karaoğlu (iletişim yüz yüze yürütülür).
**Başlangıç:** 18 Ekim 2026. İlk sprintin hedefi, QR kodla açılan dijital menü ve temel sipariş altyapısıydı.

## Lisans

[MIT](LICENSE)
