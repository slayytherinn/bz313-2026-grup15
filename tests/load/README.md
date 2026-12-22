# Yük ve stres testleri (k6)

Gereksinim raporu Bölüm 4'teki kapasite ve anlık bildirim hedeflerini ölçer (`docs/CONTRACT.md` Bölüm 10.1, "Sistem ve yük").

| Dosya | Ne yapar |
|---|---|
| `load.js` | Yük testi: 20 masa aynı anda sipariş verir, 15 tur. Hedef tutmazsa k6 hata koduyla biter. |
| `stress.js` | Stres testi: 20 → 50 → 100 → 200 masa. Hedef yoktur, sınır aranır. |
| `check.sql` | Testten sonra veritabanında kayıp, mükerrer ve yanlış tutar arar. |
| `lib.js` | Ortak kod: giriş, masa turu, SignalR ölçümü, sonuç tablosu. |

**Bir masanın turu:** QR okutma → menü → sipariş (2 Mercimek + 1 Ayran, 215 TL) → kasiyer onayı → 100 TL nakit → 115 TL kart → adisyon kapanır. Bütün masalar siparişi aynı anda gönderir. Her beş masadan biri siparişi ve son ödemeyi aynı `Idempotency-Key` ile aynı anda iki kez gönderir (düğmeye çift basma).

**Bildirim süresi:** siparişin gönderildiği an ile kasiyerin SignalR bağlantısına `ReceiveNewOrder` olayının geldiği an arasındaki fark.

## Çalıştırma

Gerekenler: Docker Desktop, .NET SDK, k6 (`winget install --id GrafanaLabs.k6 --source winget`). Komutlar repo kökünde, PowerShell'de çalışır.

**1. Ayrı test veritabanı** (geliştirme verisine dokunulmaz):

```powershell
docker compose up -d --wait
docker exec kroren-postgres psql -U kroren -d kroren -c "CREATE DATABASE kroren_load"
dotnet ef database update --project backend/src/Kroren.Api --connection "Host=localhost;Port=5432;Database=kroren_load;Username=kroren;Password=kroren_dev"
```

**2. Arka uç**, ayrı bir terminalde, 5080 portunda ve Release olarak:

```powershell
dotnet run --project backend/src/Kroren.Api -c Release --no-launch-profile -- --environment Development --urls http://localhost:5080 --ConnectionStrings:Default "Host=localhost;Port=5432;Database=kroren_load;Username=kroren;Password=kroren_dev;Timeout=3" --Logging:LogLevel:Default Warning --Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command Warning
```

**3. Testler:** İlk çalıştırma ısınmadır, sonucu sayılmaz.

```powershell
k6 run -e TABLES=1 -e ROUNDS=1 tests/load/load.js
k6 run tests/load/load.js
k6 run tests/load/stress.js
k6 run -e STEPS=400,800 -e ROUNDS=3 -e STEP_SECONDS=25 tests/load/stress.js
```

**4. Veri kontrolü:** Önce arka ucu durdurun (Ctrl+C); stres testinden sonra bütün veritabanı bağlantılarını tutuyor olabilir. `sorunlu` sütunu her satırda 0 olmalı.

```powershell
docker cp tests/load/check.sql kroren-postgres:/tmp/check.sql
docker exec kroren-postgres psql -U kroren -d kroren_load -f /tmp/check.sql
```

**5. Temizlik:**

```powershell
docker exec kroren-postgres psql -U kroren -d kroren -c "DROP DATABASE kroren_load"
```

Arka uç günlüğündeki `duplicate key value violates unique constraint` hataları beklenir: çift gönderilen siparişi veritabanı reddeder, arka uç ilk siparişi döndürür.

## Sonuçlar: 22.12.2026

**Ortam:** Intel Core i7-13700H, 16 GB bellek, Windows 11; PostgreSQL 17.12 (Docker); k6 2.4.0; arka uç Release, commit `1b50b9f`. Arka uç, veritabanı ve k6 aynı bilgisayarda çalıştı.

### Yük testi: 20 masa, 15 tur, 300 sipariş

| Ölçüm (ms) | Ortalama | p95 | p99 | En kötü | Hedef |
|---|---|---|---|---|---|
| Sipariş gönderme | 57 | 83 | 114 | 117 | en kötü ≤ 2000 ✅ |
| Kasiyere bildirim | 45 | 72 | 103 | 108 | en kötü ≤ 2000 ✅ |
| Menü (yalnızca sunucu yanıtı) | 5 | 8 | 11 | 32 | — |
| Sipariş onayı | 50 | 60 | 65 | 71 | — |
| Ödeme | 41 | 49 | 53 | 56 | — |

Gönderilen 300, kaydedilen 300, kasaya bildirilen 300, mükerrer 0, hatalı yanıt 0.

### Stres testi: sipariş gönderme süresi

| Aynı anda sipariş veren masa | Sipariş | Ortalama | p95 | p99 | En kötü | Hatalı yanıt |
|---|---|---|---|---|---|---|
| 20 | 100 / 100 | 53 | 62 | 66 | 68 | 0 |
| 50 | 250 / 250 | 122 | 211 | 223 | 225 | 0 |
| 100 | 500 / 500 | 237 | 378 | 432 | 562 | 0 |
| 200 | 1000 / 1000 | 481 | 628 | 714 | 771 | 0 |
| 400 | 1200 / 1200 | 989 | 1187 | 1353 | 1587 | 0 |
| 800 | 2400 / 2400 | 2879 | 4184 | 4475 | 4675 | 0 |

- 2 saniye hedefi 400 masada tutuyor, 800 masada tutmuyor; sınır ikisinin arasında. Sistem sınırda yavaşlıyor, sipariş kaybetmiyor.
- **Veri kontrolü:** 5751 siparişin hepsi kayıtlı, onaylı ve ödenmiş; bütün kontroller 0.
- **Gözlem:** Stres sırasında PostgreSQL'in 100 bağlantısının hepsi doldu (`too many clients already`). Arka uç etkilenmedi, ama o sırada veritabanına başka bir program bağlanamadı.

### Bu testin göstermedikleri

- Restoran Wi-Fi'ı ve telefonlar: bildirim (en az 15 sipariş) ve menünün 3 saniyede açılması (en az 3 telefon) rapora göre gerçek cihazlarda ayrıca ölçülür.
- Uzun süreli kullanım: testler yaklaşık birer dakika sürdü.
- Çok sayıda açık müşteri ekranı: SignalR'a yalnızca bir kasiyer bağlandı.
