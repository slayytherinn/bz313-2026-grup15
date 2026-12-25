# Geliştirici belgesi

Bu belge projeyi devralan geliştirici içindir. **Sistem nasıl kurulu ve neden böyle?** sorusunu yanıtlar. Ayrıntılı kurallar burada tekrarlanmaz:

| Aradığınız | Belge |
|---|---|
| İş kuralları, API, yetkiler, hata kodları, olaylar | [`CONTRACT.md`](CONTRACT.md) |
| Dal, commit, PR ve inceleme düzeni | [`CONTRIBUTING.md`](../CONTRIBUTING.md) |
| Kurulum, ayarlar, yedekleme | [Kurulum kılavuzu](KURULUM-KILAVUZU.md) |
| Veri katmanının kod kuralları | [`Data/README.md`](../backend/src/Kroren.Api/Data/README.md) |
| Fiş programı | [`printer/README.md`](../printer/README.md) |
| Yük testi | [`tests/load/README.md`](../tests/load/README.md) |

Belge ile kod çelişirse iş kuralları için `CONTRACT.md` geçerlidir.

**İçindekiler:** [1. Mimari](#1-mimari) · [2. Kod düzeni](#2-kod-düzeni) · [3. Veri modeli](#3-veri-modeli) · [4. Karar kaydı](#4-karar-kaydı) · [5. Eşzamanlılık](#5-eşzamanlılık) · [6. Güvenlik ve kişisel veri](#6-güvenlik-ve-kişisel-veri) · [7. Testler](#7-testler) · [8. Yeni bir özellik eklemek](#8-yeni-bir-özellik-eklemek) · [9. Açık konular](#9-açık-konular)

## 1. Mimari

```mermaid
flowchart LR
    M["Müşterinin telefonu"] -->|"REST, SignalR"| A
    K["Kasa ve yönetim ekranı"] -->|"REST, SignalR"| A
    A["Arka uç<br/>ASP.NET Core"] --> V[("PostgreSQL")]
    A -->|"SignalR: fiş işi"| F["Fiş programı<br/>kasa bilgisayarı"]
    F -->|"REST: sonuç"| A
    F -->|"ESC/POS, port 9100"| Y["Mutfak yazıcısı"]
```

- **İstemci yalnızca REST ile değişiklik yapar.** SignalR (`/hubs/restaurant`) tek yönlüdür: sunucu "bu değişti" der.
- **Doğru bilgi her zaman veritabanındadır.** Olay, kayıt başarıyla yazıldıktan sonra gönderilir. Bağlantısı kopan ekran yeniden bağlanınca listeyi REST ile baştan yükler; kaçırılan olay veri kaybettirmez.
- **Fiş programı ayrı bir programdır,** çünkü sunucu restoranın iç ağındaki yazıcıya ulaşamaz. Fiş işi veritabanında `Pending` olarak bekler, program basınca `Printed` olur.

**Bir siparişin akışı:**

```mermaid
sequenceDiagram
    actor M as Müşteri
    participant A as Arka uç
    participant K as Kasa ekranı
    participant F as Fiş programı
    M->>A: POST /api/public/sessions (QR anahtarı)
    A-->>M: masa oturumu
    M->>A: POST /api/public/orders (Idempotency-Key)
    A->>K: ReceiveNewOrder
    K->>A: POST /api/orders/{id}/approve
    Note over A: Durum, değişiklik kaydı ve fiş işi<br/>tek veritabanı işleminde yazılır
    A->>F: PrintJobCreated
    A->>M: OrderStatusChanged
    F->>A: POST /api/print-jobs/{id}/result
    K->>A: POST /api/bills/{id}/payments (Idempotency-Key)
    Note over A: Kalan 0 olunca adisyon kapanır,<br/>masa oturumları biter
    A->>M: SessionEnded
```

## 2. Kod düzeni

**Arka uç** özelliğe göre bölünmüştür (`backend/src/Kroren.Api/`):

| Klasör | İçerik |
|---|---|
| `Features/<Özellik>/` | Uç noktalar ve iş kuralları: `Auth`, `Menu`, `Tables`, `Orders`, `Payments`, `Reports`, `Printing`. Her birinin `…Module.cs` dosyası servisleri ve yolları kaydeder. |
| `Features/Common/` | `BusinessDay` (iş günü hesabı), `ApiProblems` (hata yanıtları) |
| `Data/` | Varlıklar, kısıtlar, migration'lar, deneme verisi |
| `Hubs/` | SignalR hub'ı ve olayların gönderilmesi |
| `Shared/Contract/` | Sözleşmenin kodu: enum'lar, hata kodları, olay adları, `IRestaurantNotifier` |

`Program.cs`'e iş mantığı yazılmaz. İş kodu hub'a doğrudan erişmez, `IRestaurantNotifier`'ı çağırır.

**Ön yüz** (`frontend/src/`): ekranlar `features/<özellik>/` altında, metinleri yanlarındaki `i18n/{tr,en,zh}.json` dosyalarındadır. Ortak API istemcisi, canlı bağlantı ve sözleşme sabitleri `shared/` altındadır. `npm run dev:mock` ekranları arka uç olmadan, sahte API ile açar.

**Fiş programı** (`printer/`) ayrı bir çözümdür; arka uç projesine bağlı değildir.

**Her yerde geçerli kurallar:**
- Kod İngilizce, arayüz metinleri ve belgeler Türkçe.
- Para `decimal` / `numeric(10,2)`; `float` ve `double` kullanılmaz. Ön yüzde kesin tutar hesaplanmaz, sunucudan gelir (sepetteki "tahmini toplam" dışında).
- Şimdiki zaman `TimeProvider`'dan alınır, veritabanına UTC yazılır.
- Gün hesabı `BusinessDay` ile yapılır: iş günü İstanbul saatiyle 05.00'te başlar.

## 3. Veri modeli

17 tablo vardır. Sütunlar `Data/Entities/`, kısıtlar `Data/Configurations/` altındadır.

```mermaid
erDiagram
    categories ||--o{ products : "içerir"
    products ||--o{ ingredients : "malzemesi"
    products ||--o{ bundle_items : "paketteki ürün"
    dining_tables ||--o{ table_sessions : "oturumları"
    dining_tables ||--o{ waiter_calls : "çağrıları"
    dining_tables ||--o{ bills : "adisyonları"
    bills ||--o{ orders : "siparişleri"
    bills ||--o{ payments : "ödemeleri"
    bills ||--o{ order_items : "şu an yazılı satırlar"
    orders ||--o{ order_items : "satırları"
    products ||--o{ order_items : "satılan ürün"
    order_items ||--o{ order_item_removed_ingredients : "çıkarılanlar"
    ingredients ||--o{ order_item_removed_ingredients : "çıkarılan malzeme"
    payments ||--o{ payment_items : "karşıladığı ürünler"
    order_items ||--o{ payment_items : "ödendiği ödemeler"
    orders |o--o{ print_jobs : "fişleri"
    staff ||--o{ audit_logs : "yapar"
    staff ||--o{ daily_reports : "günü kapatır"
```

Okunabilirlik için personelin sipariş, ödeme ve garson çağrısı bağlantıları çizilmemiştir.

**Bilmeniz gereken dört şey:**

1. **Adisyon ile sipariş farklıdır.** Adisyon (`bills`) masanın hesabıdır, sipariş (`orders`) tek seferde gönderilen istektir. Masa 7 önce çorba, sonra tatlı isterse bir adisyon, iki sipariş olur.
2. **Satır iki yere bağlıdır.** `order_items.order_id` satırın hangi siparişle geldiğini, `bill_id` şu an hangi masanın hesabında olduğunu gösterir. Masa aktarmada yalnızca `bill_id` değişir. Toplam her zaman `bill_id`'ye göre hesaplanır.
3. **Hesaplanan değer saklanmaz.** Toplam, ödenen, kalan ve masa durumu her istekte kayıtlardan bulunur. Tek istisna kapatılan günün raporudur (`daily_reports`).

    ```text
    toplam = onaylı siparişlerin iptal edilmemiş satırları (fiyat × adet)
    ödenen = iptal edilmemiş ödemeler
    kalan  = toplam − ödenen
    ```

4. **Kayıt silinmez.** Ürün menüden kaldırılır, masa pasifleştirilir, ödeme ve satır iptal edildi diye işaretlenir. Bütün yabancı anahtarlar `RESTRICT`'tir. `audit_logs` yalnızca eklenir.

**Kural nerede denetlenir?** Verinin doğasından gelen kurallar veritabanında da vardır (tutar sıfırdan büyük, masada tek açık adisyon, durum ile zaman alanlarının uyumu). Başka satırlara bakmayı gerektirenler yalnızca koddadır (toplam ödenenin altına düşemez, bir ürün iki kez ödenemez).

## 4. Karar kaydı

Bir kararı değiştirmeden önce nedenine bakın.

### Teknoloji

| Karar | Neden | Elenen seçenek |
|---|---|---|
| ASP.NET Core (C#) | Ekibin ortak dili; `decimal` ile kuruş kaybı olmaz | Django: ekipte deneyim yoktu, anlık bildirim ek altyapı isterdi. Node.js: sayılar kayan noktalı, para hesabında ek önlem gerekir. |
| PostgreSQL | Ücretsiz; `NUMERIC` para için kesin, `JSONB` çok dilli metin için esnek | SQL Server: Linux'ta en az 2 GB bellek ister |
| React | Sepet ve canlı masa ekranı gibi etkileşimli ekranlara uygun | Next.js: ikinci bir sunucu ortamı gerektirir |
| SignalR | ASP.NET Core ile gelir, kopan bağlantıyı yeniden kurar | — |
| Ayrı fiş programı | Sunucu, restoranın iç ağındaki yazıcıya ulaşamaz | Tarayıcıdan yazdırma, bulut yazıcı |
| Aynı alan adı, CORS kapalı | Ön yüz API'yi göreli adresle çağırır; geliştirmede Vite, canlıda web sunucusu yönlendirir | — |

### İş kuralları

| Tarih | Karar | Neden |
|---|---|---|
| 06.12.2026 | Stok adedi tutulmaz, ürün elle "tükendi" yapılır | Müşteri malzemelerin tek tek izlenemeyeceğini söyledi |
| 06.12.2026 | Masa aktarma var, masa birleştirme yok | Müşteri görüşmesi ve ekip kararı |
| 07.12.2026 | Kampanya bir paket menüdür; tek üründe indirim için fiyat değiştirilir | Ayrı kampanya tablosuna gerek kalmaz |
| 08.12.2026 | Masa PIN'i yok, QR yeterli | Sahte siparişe karşı koruma kasiyer onayıdır; QR kötüye kullanılırsa yenilenir |
| 08.12.2026 | Satır iptalinde adet sıfırlanmaz, `is_cancelled` işaretlenir | İptal edilen adet fişte ve kayıtta görünür |
| 08.12.2026 | Ödeme silinmez; aynı iş günü içinde iptal edilir ya da düzeltilir. Kasiyer yönetici PIN'i ister. | Kasadaki para hareketinin izi kalır |
| 08.12.2026 | Düzeltme ve iptal, toplamı ödenenin altına düşüremez | Kalan tutar eksiye inmez |
| 08.12.2026 | Aktarma fişi siparişe bağlanmaz | Bir aktarma birden çok siparişin satırlarını taşıyabilir |
| 10.12.2026 | Ödeme tutarla ya da ürün seçerek alınır; kalan tutar kesin bilgidir | Hesap bölüşme |
| 10.12.2026 | Rapor, gün kapatılınca bir kez kaydedilir | Kapatılan günün kayıtları artık değişmez |
| 14.12.2026 | Bütün satırlar düzeltmeyle iptal edilemez ([#124](https://github.com/slayytherinn/bz313-2026-grup15/issues/124)) | Satırı kalmamış onaylı sipariş oluşmaz, mutfağa doğru fiş gider |

Kaynaklar: [`CONTRACT.md`](CONTRACT.md) Bölüm 11, [06.12.2026 görüşme tutanağı](gorusmeler/2026-12-06.pdf) ve fizibilite çalışması. Yeni karar `karar` etiketli bir kayıtla alınır, sözleşmenin 11. bölümüne ve bu tabloya yazılır.

## 5. Eşzamanlılık

Aynı anda gelen istekler üç yolla korunur:

| Durum | Koruma |
|---|---|
| Kasiyer **Ödemeyi kaydet**'e iki kez basar | `Idempotency-Key` benzersizdir; ikinci istek yeni kayıt açmaz, ilk yanıtı alır |
| İki kasiyer aynı adisyondan ödeme alır | Adisyon satırı `SELECT … FOR UPDATE` ile kilitlenir, istekler sırayla işlenir |
| Aynı masadan iki telefon aynı anda ilk siparişi verir | Kısmi benzersiz indeks (`ux_bills_table_open`) ikinci açık adisyonu engeller |

**Kilit sırasını değiştirmeyin:** önce masalar (küçük kimlikten büyüğe), sonra adisyonlar, en son sipariş. Sıra bozulursa iki işlem birbirini sonsuza dek bekleyebilir (deadlock).

## 6. Güvenlik ve kişisel veri

- **Giriş:** JWT kullanılır. Personel oturumu 12 saat, masa oturumu 3 saat sürer. İptal edilen masa oturumu her istekte denetlenir.
- **Yetki** sunucuda denetlenir (`AuthPolicies`). Ön yüzde düğme gizlemek yalnızca kolaylıktır.
- **Parola ve PIN** yalnızca özet (hash) olarak saklanır, yanıtlarda dönmez.
- **Kapatılan personel hesabı** yeniden giriş yapamaz, ama açık oturumu süresi dolana kadar API'de geçerli kalır; personel oturumunda hesabın açık olduğu her istekte denetlenmez.

**Saklanan kişisel veri:**

| Veri | Tablo | Neden |
|---|---|---|
| Personelin adı, kullanıcı adı, parola özeti | `staff` | Giriş ve yetki |
| Personelin yaptığı işlemler | `audit_logs`, `orders`, `payments`, `waiter_calls`, `daily_reports` | Kasa hareketinin izlenmesi |
| Müşterinin sipariş notu (serbest metin) | `orders`, `print_jobs` | Siparişin hazırlanması |

Müşteriden ad, telefon ya da e-posta istenmez. Saklama süresi ve eski kayıtların silinmesi için bir karar ya da kod yoktur; KVKK aydınlatma metni de henüz hazırlanmamıştır.

## 7. Testler

| Takım | Sayı | Komut |
|---|---|---|
| Arka uç: birim ve gerçek PostgreSQL ile entegrasyon | 607 | `dotnet test backend/Kroren.slnx` (Docker açık olmalı) |
| Ön yüz: bileşen ve ekran davranışı | 1070 | `npm test` (`frontend` klasöründe) |
| Fiş programı | 60 | `dotnet test printer/Kroren.Printer.slnx` |
| Yük ve stres | — | [`tests/load/README.md`](../tests/load/README.md) |

Sayılar 25.12.2026 tarihli `main` içindir (`161a26c`, GitHub Actions). Üç takımı aynı anda çalıştırmayın; bilgisayar yavaşlayınca ön yüzde süreye bağlı bir test kalabiliyor.

Test adı hangi gereksinimi sınadığını söyler: `H4 AC2 · Kalan tutardan fazla ödeme 409 döner`. Etiketle süzülür:

```powershell
dotnet test backend/Kroren.slnx --filter "Hikaye=H4"
dotnet test backend/Kroren.slnx --filter "Kural~B4-M36"
```

## 8. Yeni bir özellik eklemek

1. **Kayıt açın** ve bir hikâyeye bağlayın.
2. **API, hata kodu ya da olay değişiyorsa önce sözleşmeyi değiştirin:** `docs/CONTRACT.md`, `Shared/Contract/` ve `frontend/src/shared/contract/`. Ayrı bir `contract/` PR'ı ister.
3. **Tablo değişiyorsa migration üretin.** Önce `main`'i dalınıza birleştirin; `main`'e girmiş migration'ı değiştirmeyin:

    ```powershell
    dotnet ef migrations add <Ad> --project backend/src/Kroren.Api --output-dir Data/Migrations
    ```

4. **Uç noktayı** ilgili `Features/<Özellik>/` klasörüne yazın ve modül dosyasına kaydedin. Birden çok tabloyu değiştiren işlem tek veritabanı işleminde olsun; olayı kayıttan sonra gönderin.
5. **Ekranı** yazın; metinleri üç dilde ekleyin.
6. **Her yanıt kodu için test** yazın. Hesaplanan yanıtın alanlarını sözleşmedeki örnekle karşılaştırın.
7. Davranış değiştiyse [Kullanıcı kılavuzu](KULLANICI-KILAVUZU.md)'nu da güncelleyin.

## 9. Açık konular

Kullanıcının gördüğü kusurlar ve geçici çözümleri [README](../README.md#bilinen-kusurlar)'dedir. Kodda bakılacak yerler:

| Konu | Yer |
|---|---|
| Müşterinin sipariş durumu sayfa yenilenince kayboluyor, masanın siparişleri listelenmiyor; uç nokta hazır | `frontend/src/features/menu/`, `GET /api/public/orders` |
| Müşteri ekranında garson çağırma düğmesi yok; uç nokta hazır | `frontend/src/features/menu/`, `POST /api/public/waiter-calls` |
| Ürün fotoğrafını kaldırma yok; yalnızca yükleme ucu var | `Features/Menu/ProductImageEndpoints.cs` |
| Bekleyen sipariş varken adisyonun kapanması | [#110](https://github.com/slayytherinn/bz313-2026-grup15/issues/110) |
| 05.00'ten önceki bekleyen siparişin listeden düşmesi | Sözleşme Bölüm 11'deki öneri |
| Yoğun yükte PostgreSQL'in 100 bağlantısının dolması | [`tests/load/README.md`](../tests/load/README.md) |
| Canlı kurulum: HTTPS, ön yüzün yayınlanması, ilk yönetici hesabı | [Kurulum kılavuzu, 8. bölüm](KURULUM-KILAVUZU.md#8-restoranda-canlı-kullanımdan-önce) |
