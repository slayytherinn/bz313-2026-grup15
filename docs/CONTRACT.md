# Kroren POS · Ortak Sözleşme

> **Sürüm:** 0.3 (taslak) · **Tarih:** 05.12.2026
> Bu dosya, dört iş kolunun birbirini beklemeden çalışabilmesi için **neyin hangi adla ve hangi biçimde** üretileceğini tanımlar: varlıklar, ortak değerler, API uç noktaları, SignalR olayları ve fiş verisi.
> **Nasıl çalışılacağı** (kim hangi klasöre dokunur, iş kayıtları, dal ve PR akışı) repo kökündeki `CONTRIBUTING.md` dosyasındadır.
> Bu dosyada değişiklik yalnızca `contract/` önekli ayrı bir PR ile yapılır ve **biri arka uçtan, biri ön yüzden iki onay** alır (`CONTRIBUTING.md`, Bölüm 5).
> **[KARAR]** ile işaretli maddeler ilk toplantıda onaylanacak; onaylanana kadar burada yazan geçerlidir.

Kaynaklar: Fizibilite raporu, Gereksinim ve Risk Raporu (H1–H15, KS-1–KS-3, işlevsel olmayan gereksinimler), durum diyagramı, veri modeli, ön yüz demosu (`kroren.zip`).

---

## 0. İş kolları ve bu sözleşmeden sorumlu oldukları

| İş kolu | Kişiler | Bu sözleşmenin hangi kısmını uygular |
|---|---|---|
| A · Veri | Samet, Elif | Bölüm 3 (varlıklar, kısıtlar), Bölüm 9 (deneme verisi) |
| B · Arka uç | Aybala, Esra | Bölüm 5 (API), Bölüm 6 (iş kuralları) |
| C · Ön yüz | Roaa, Sude | Bölüm 5'i çağırır, Bölüm 7'yi dinler |
| D · Haberleşme ve donanım | Ayşe Sıla, Özge | Bölüm 7 (SignalR hub'ı), Bölüm 8 (fiş programı) |

**Kimse kimseyi beklemez:**
- C, B hazır olana kadar Bölüm 5'teki örnek yanıtları döndüren sahte API katmanıyla çalışır (demoda bu katman zaten var).
- B, A'nın ilk teslimine kadar Bölüm 3'teki varlık tanımlarını esas alır.
- D, yazıcı gelene kadar Bölüm 8'deki örnek fiş verisini PDF'e veya konsola basar.
- Bütün örnekler Bölüm 9'daki deneme verisini kullanır; böylece herkesin sahte verisi birbirini tutar.

---

## 1. Genel biçim kuralları

| Konu | Kural |
|---|---|
| Kod dili | Sınıf, alan, uç nokta ve JSON adları **İngilizce**. Arayüz metinleri ve ekip belgeleri Türkçe. |
| JSON adları | `camelCase` (`tableNo`, `unitPrice`). ASP.NET Core varsayılanı. |
| C# adları | `PascalCase` sınıf ve özellikler (`Order.UnitPrice`). |
| Veritabanı adları | `snake_case` tablo ve sütunlar (`order_items.unit_price`). **[KARAR]** EF Core'da `EFCore.NamingConventions` paketiyle `UseSnakeCaseNamingConvention()`. |
| Para | C#'ta `decimal`, PostgreSQL'de `NUMERIC(10,2)`, JSON'da en fazla 2 ondalıklı **sayı** (`215.00`). `float`/`double` yok. **Ön yüz tutar hesaplamaz**; toplam, ödenen ve kalan her zaman sunucudan gelir. |
| Tarih ve saat | ISO 8601, UTC, sonunda `Z` (`"2026-12-05T16:42:00Z"`). Ön yüz Europe/Istanbul saatine çevirerek gösterir. Tarih tek başına gerekiyorsa `YYYY-MM-DD`. |
| Kimlikler | Tam sayı (`int`), veritabanı üretir. Ekranda sipariş numarası `#` + 4 hane olarak gösterilir (`42` → `#0042`); bu biçimlendirme yalnızca ön yüzde yapılır. |
| Çok dilli metin | `{ "tr": "...", "en": "...", "zh": "..." }`. `tr` zorunlu, diğerleri boş olabilir. Ön yüz seçilen dil boşsa `tr`'yi gösterir (H12). PostgreSQL'de `JSONB`. |
| Sabit değerler (enum) | JSON'da **metin** olarak gider (`"PendingApproval"`), sayı olarak değil. ASP.NET Core'da `JsonStringEnumConverter`. |
| Zaman | Şimdiki zaman `TimeProvider` üzerinden alınır; `DateTime.Now` ve `DateTime.UtcNow` kullanılmaz. Testler zamanı sabitleyebilir. |
| Kimlik doğrulama | **[KARAR]** JWT: `Authorization: Bearer <token>`. SignalR'da `?access_token=<token>`. Token içeriği Bölüm 1.4'te. |
| Ön yüz–arka uç bağlantısı | **[KARAR]** Ön yüz API'yi göreli adresle çağırır (`/api/...`, `/hubs/...`). Geliştirmede Vite proxy bu istekleri `http://localhost:5000`'e yönlendirir; arka uç CORS açmaz. Canlıda ön yüz ve arka uç aynı alan adından sunulur. |
| QR adresi | **[KARAR]** Masadaki QR kodun içindeki adres: `<ön yüz adresi>/masa/<qrKey>` (ör. `https://kroren.example/masa/k7Qm2xR9vLp4Tn8wYb3Hs1`). Ön yüz bu sayfada PIN'i ister ve `POST /api/public/sessions`'ı çağırır. QR görseli ön yüzde bu adresten üretilir. Arka uç ön yüz adresini `appsettings` içindeki `App:PublicBaseUrl` ayarından okur. |
| Tekrarlanan istek koruması | Sipariş gönderme ve ödeme kaydında `Idempotency-Key` başlığı zorunlu (ön yüz her işlem için bir UUID üretir). Aynı anahtarla gelen ikinci istek yeni kayıt oluşturmaz, ilk yanıtı döndürür. |

### 1.1 Hata yanıtı

Bütün hatalar ASP.NET Core'un `ProblemDetails` biçimindedir, ek olarak makinece okunabilir bir `code` alanı taşır:

```json
{
  "status": 409,
  "title": "Ödeme tutarı kalan tutardan fazla olamaz.",
  "code": "AMOUNT_EXCEEDS_REMAINING",
  "detail": "Kalan tutar 115.00, girilen tutar 150.00."
}
```

Ön yüz kullanıcıya gösterilecek mesajı `code` alanına göre seçer; `title` yalnızca yedektir.

Bazı hatalar ek bilgiyi `details` alanında taşır:

```json
{
  "status": 409,
  "title": "Stok yetersiz.",
  "code": "STOCK_INSUFFICIENT",
  "details": [ { "productId": 201, "productName": "Ayran", "requested": 2, "available": 1 } ]
}
```

| `code` | `details` |
|---|---|
| `STOCK_INSUFFICIENT` | Yetmeyen her ürün için `productId`, `productName` (Türkçe), `requested`, `available` |
| `PRODUCT_UNAVAILABLE` | Menüde olmayan veya tükenmiş ürünler için `productId`, `productName` |
| `DUPLICATE_VALUE` | `{ "field": "no" }` gibi, çakışan alanın adı |
| `VALIDATION_FAILED` | `details` yok; alan bazında hatalar ASP.NET Core'un standart `errors` alanındadır |

| HTTP kodu | Ne zaman |
|---|---|
| 400 | İstek biçimi veya alan değeri geçersiz (boş sepet, negatif fiyat). `errors` alanında alan bazında hatalar olabilir. |
| 401 | Giriş yapılmamış, token veya masa oturumu geçersiz, PIN yanlış. |
| 403 | Giriş yapılmış ama rol yetmiyor (kasiyer fiyat değiştirmeye çalışıyor). |
| 404 | Kayıt yok (geçersiz QR anahtarı dahil). |
| 409 | İstek, kaydın **mevcut durumuyla** çelişiyor (zaten onaylanmış sipariş, kalan tutardan fazla ödeme, yetersiz stok). |
| 429 | Çok sık deneme (yanlış PIN sınırı). |

### 1.2 Hata kodları

| `code` | HTTP | Anlamı |
|---|---|---|
| `VALIDATION_FAILED` | 400 | Alan değerleri geçersiz |
| `EMPTY_CART` | 400 | Siparişte hiç ürün yok |
| `INVALID_CREDENTIALS` | 401 | Kullanıcı adı veya parola hatalı |
| `INVALID_TABLE_PIN` | 401 | Masa PIN'i hatalı veya boş |
| `TABLE_SESSION_REQUIRED` | 401 | Masa oturumu yok veya süresi dolmuş |
| `FORBIDDEN_ROLE` | 403 | Rol bu işlem için yetkili değil |
| `TABLE_NOT_FOUND` | 404 | QR anahtarı geçersiz |
| `NOT_FOUND` | 404 | Diğer kayıtlar |
| `PRODUCT_UNAVAILABLE` | 409 | Ürün menüde değil veya stokta yok |
| `INGREDIENT_NOT_REMOVABLE` | 409 | Çıkarılamaz bir malzeme çıkarılmak istendi |
| `STOCK_INSUFFICIENT` | 409 | Onay sırasında stok yetmiyor (`details` alanında ürün bazında) |
| `ORDER_NOT_PENDING` | 409 | Onay veya ret için sipariş "onay bekliyor" durumunda değil |
| `ORDER_NOT_EDITABLE` | 409 | Sipariş düzeltilemez veya iptal edilemez durumda |
| `AMOUNT_EXCEEDS_REMAINING` | 409 | Ödeme tutarı kalan tutardan fazla |
| `BILL_CLOSED` | 409 | Adisyon kapanmış |
| `DUPLICATE_VALUE` | 409 | Benzersiz olması gereken bir değer zaten kullanılıyor (masa numarası, kullanıcı adı) |
| `TABLE_HAS_OPEN_BILL` | 409 | Açık adisyonu olan masa pasifleştirilemez |
| `PRINT_JOB_NOT_FAILED` | 409 | Yalnızca `Failed` durumundaki fiş işi yeniden gönderilebilir |
| `PRINT_JOB_NOT_PENDING` | 409 | Fiş programı, `Pending` olmayan bir iş için mevcut durumla çelişen bir sonuç bildirdi (Bölüm 8.2) |
| `TOO_MANY_ATTEMPTS` | 429 | Çok sayıda yanlış PIN denemesi |

### 1.3 Alan sınırları

**[KARAR]** Sınırın dışındaki değer `400 VALIDATION_FAILED` döner. Sınır değer testleri bu tabloya göre yazılır (Bölüm 10).

| Alan | Kural |
|---|---|
| Sipariş satırı adedi | 1–20 |
| Siparişteki satır sayısı | 1–30 |
| Müşteri notu (`customerNote`) | Boş olabilir, en fazla 200 karakter |
| Ret, düzeltme ve iptal nedeni (`reason`) | **Zorunlu**, 3–200 karakter |
| Ürün fiyatı | 0,01–99.999,99; en fazla 2 ondalık basamak |
| Ödeme tutarı | 0'dan büyük, kalan tutardan büyük olamaz, en fazla 2 ondalık basamak |
| Stok adedi | 0–9.999 |
| Masa numarası | 1–999, benzersiz |
| Masa PIN'i | Tam 4 rakam |
| Ürün ve kategori adı | `tr` zorunlu, her dil en fazla 100 karakter |
| Ürün açıklaması | Her dil en fazla 500 karakter |
| Ürün görseli | JPEG veya PNG, en fazla 2 MB |
| Kullanıcı adı | 3–32 karakter; harf, rakam, nokta, alt çizgi; benzersiz |
| Parola | En az 8 karakter |

### 1.4 Token içeriği

| Token | Claim'ler | Süre |
|---|---|---|
| Personel (`POST /api/auth/login`) | `sub` = personel kimliği, `name` = kullanıcı adı, rol = `StaffRole` değeri (ASP.NET Core rol claim'i; `RequireRole` ile denetlenir) | **[KARAR]** 12 saat |
| Masa oturumu (`POST /api/public/sessions`) | `sub` = oturum kimliği (`TableSession.Id`), rol = `TableSession`, `table_id`, `table_no` | **[KARAR]** 3 saat (Bölüm 4, madde 15) |

- SignalR tarayıcıda başlık gönderemediği için token `?access_token=` ile gelir. **B · Arka uç** (`Features/Auth/`), JWT ayarında `/hubs` ile başlayan isteklerde bu parametreyi okur (`JwtBearerEvents.OnMessageReceived`).
- Masa oturumu token'ıyla gelen her istekte (REST ve hub bağlantısı) oturumun iptal edilmemiş olduğu sunucuda kontrol edilir (Bölüm 4, madde 19).

---

## 2. Ortak değerler

Bu değerler arka uçta `backend/src/Kroren.Api/Shared/Contract/`, ön yüzde `frontend/src/shared/contract/` içinde **birebir aynı adlarla** tanımlanır. Başka bir ad kullanılmaz.

### 2.1 Roller (`StaffRole`)
| Değer | Kim | Ne yapabilir |
|---|---|---|
| `Manager` | Yönetici | Her şey; menü, fiyat, stok, personel, rapor, değişiklik geçmişi |
| `Cashier` | Kasiyer | Sipariş onay/ret/düzeltme/iptal, ödeme kaydı, masa ve adisyon görüntüleme |
| `Waiter` | Garson | Masaları, siparişleri ve adisyonları **görüntüleme**; garson çağrısını kapatma |
| `Printer` | Kasa bilgisayarındaki fiş programı | Yalnızca fiş işlerini alma ve sonucunu bildirme |

Müşteri bir rol değildir; masa oturumuyla (Bölüm 5.1) işlem yapar.

### 2.2 Sipariş durumu (`OrderStatus`)
| Değer | Durum diyagramındaki karşılığı |
|---|---|
| `PendingApproval` | Kasiyer Onayı Bekliyor |
| `Approved` | Onaylandı (fişin durumu ayrıca `PrintJobStatus` ile izlenir) |
| `Rejected` | Reddedildi |
| `Cancelled` | Onaydan sonra iptal edildi |

"Sepet" durumu yalnızca ön yüzde vardır; sunucuya gitmez.
"Mutfağa iletildi" = `Approved` + siparişin son fiş işi `Printed`. "Yazdırma hatası" = `Approved` + son fiş işi `Failed`.

İzin verilen geçişler (başka geçiş yok):
```
PendingApproval → Approved    (kasiyer onaylar)
PendingApproval → Rejected    (kasiyer reddeder)
Approved        → Cancelled   (kasiyer iptal eder)
```

### 2.3 Diğer değerler
| Tür | Değerler |
|---|---|
| `BillStatus` (adisyon) | `Open`, `Closed` |
| `PaymentMethod` | `Cash`, `Card` |
| `PrintJobType` | `New` (yeni sipariş), `Update` (onaylanmış siparişte düzeltme), `Cancel` (iptal) |
| `PrintJobStatus` | `Pending`, `Printed`, `Failed` |
| `TableStatus` (hesaplanır, saklanmaz) | `Empty` (açık adisyon yok), `Occupied` (açık adisyon var), `HasPendingOrder` (onay bekleyen sipariş var) |
| `WaiterCallStatus` | `Open`, `Closed` |
| `SessionEndReason` | `BillClosed` (adisyon kapandı), `QrRenewed` (QR yenilendi), `TableDeactivated` (masa pasifleşti) |
| `Language` | `tr`, `en`, `zh` |
| `AuditAction` | `OrderApproved`, `OrderRejected`, `OrderItemsChanged`, `OrderCancelled`, `PaymentRecorded`, `PriceChanged`, `StockChanged`, `ProductMenuChanged` |

---

## 3. Varlıklar (A iş kolu)

Ödev 2 veri modelinin kod karşılığıdır. Alan adları C# özellik adıdır; veritabanında `snake_case` olur.

| Varlık (C#) | Veri modeli | Alanlar | Kısıtlar |
|---|---|---|---|
| `DiningTable` | Masa | `Id`, `No` (int), `QrKey` (string), `PinHash`, `IsActive` | `No` ve `QrKey` benzersiz. `QrKey` tahmin edilemez, en az 22 karakter rastgele. |
| `Category` | Kategori | `Id`, `Name` (çok dilli), `SortOrder` | |
| `Product` | Ürün | `Id`, `CategoryId`, `Name` (çok dilli), `Description` (çok dilli), `Price` (decimal), `Stock` (int), `ImageUrl`, `IsOnMenu`, `IsFeatured`, `Allergens` (string[]) | `Price > 0`, `Stock >= 0`. Silinmez; `IsOnMenu = false` yapılır. |
| `Ingredient` | Malzeme | `Id`, `ProductId`, `Name` (çok dilli), `IsRemovable` | |
| `Bill` | Adisyon | `Id`, `TableId`, `Status`, `OpenedAt`, `ClosedAt` | Bir masada aynı anda **en fazla bir** `Open` adisyon (kısmi benzersiz indeks). |
| `Order` | Sipariş | `Id`, `BillId`, `Status`, `CustomerNote`, `CreatedAt`, `DecidedAt`, `DecidedByStaffId`, `RejectReason`, `IdempotencyKey` | `IdempotencyKey` benzersiz. |
| `OrderItem` | Sipariş satırı | `Id`, `OrderId`, `ProductId`, `ProductNameTr` (o anki Türkçe ad), `UnitPrice` (o anki fiyat), `Quantity`, `IsCancelled` | `Quantity > 0`. `UnitPrice` ve `ProductNameTr` sipariş anında kopyalanır, sonra değişmez. |
| `OrderItemRemovedIngredient` | Çıkarılan malzeme | `OrderItemId`, `IngredientId` | Birleşik birincil anahtar. |
| `Payment` | Ödeme | `Id`, `BillId`, `Method`, `Amount`, `RecordedAt`, `RecordedByStaffId`, `IdempotencyKey` | `Amount > 0`. `IdempotencyKey` benzersiz. |
| `Staff` | Personel | `Id`, `Username`, `FullName`, `Role`, `PasswordHash`, `IsActive` | `Username` benzersiz. Parola yalnızca özet olarak saklanır. |
| `AuditLog` | Değişiklik kaydı | `Id`, `At`, `StaffId`, `EntityType`, `EntityId`, `Action`, `OldValue` (JSONB), `NewValue` (JSONB), `Note` | Yalnızca eklenir; güncellenmez, silinmez. |
| `TableSession` | — (yeni) | `Id` (Guid), `TableId`, `CreatedAt`, `ExpiresAt`, `RevokedAt`, `RevokeReason` (`SessionEndReason`) | Masa oturumu token'ının `sub` değeri `Id`'dir. |
| `PrintJob` | — (yeni) | `Id`, `OrderId`, `Type`, `Status`, `Payload` (JSONB, Bölüm 8), `CreatedAt`, `PrintedAt`, `Attempts`, `LastError` | |
| `WaiterCall` | — (yeni, Could) | `Id`, `TableId`, `Status`, `CreatedAt`, `ClosedAt`, `ClosedByStaffId` | Bir masada en fazla bir `Open` çağrı. |

`PrintJob`, `WaiterCall`, `TableSession`, masa PIN'i ve `IdempotencyKey` alanları Ödev 2 veri modelinde yoktu; gereksinim raporundaki H6, H7 ve işlevsel olmayan gereksinimler (PIN, mükerrer ödeme) için eklendi. Ödev 3'teki veritabanı şemasında gösterilecek.

---

## 4. İş kuralları ve hesaplar (B iş kolu uygular, herkes bilir)

1. **Adisyon açılışı:** Müşteri sipariş gönderdiğinde masanın `Open` adisyonu yoksa yenisi açılır; sipariş ona bağlanır.
2. **Adisyon toplamı:** `Approved` durumundaki siparişlerin `IsCancelled = false` satırlarının `UnitPrice × Quantity` toplamı. `PendingApproval`, `Rejected` ve `Cancelled` siparişler toplama girmez.
3. **Ödenen:** Adisyonun ödemelerinin toplamı.
4. **Kalan:** `Toplam − Ödenen`. **Hiçbir yerde saklanmaz**, her istekte hesaplanır.
5. **Adisyon kapanışı:** Bir ödeme kaydedildikten sonra kalan `0.00` olursa adisyon `Closed` olur. Kapanmış adisyona sipariş veya ödeme eklenmez.
6. **Fiyat:** Sipariş oluşturulurken ürünün o anki fiyatı `OrderItem.UnitPrice`'a kopyalanır. Fiyat değişikliği yalnızca yeni siparişleri etkiler (H8).
7. **Stok düşümü:** Onay anında, tek bir veritabanı işleminde (transaction) yapılır. Herhangi bir üründe stok yetmezse **hiçbir şey düşülmez**, sipariş onaylanmaz, `409 STOCK_INSUFFICIENT` döner (H9). Kasiyer siparişi düzeltip tekrar onaylar.
8. **Stok iadesi:** Onaylanmış siparişte satır iptali, adet azaltma veya sipariş iptalinde ilgili adet stoğa geri eklenir.
9. **Tükendi:** `Stock = 0` olan ürün menüde görünür ama `isAvailable = false` döner; sepete eklenemez.
10. **Düzeltme:** `PendingApproval` ve `Approved` siparişlerde yapılabilir. `Approved` siparişte yapılan her düzeltme bir `AuditLog` kaydı ve bir `Update` fiş işi üretir.
11. **Fiş:** Onay, `New` tipinde bir fiş işi oluşturur. Aynı fiş işi en fazla bir kez `Printed` olur (H6).
12. **Mükerrer istek:** Aynı `Idempotency-Key` ile ikinci istek gelirse yeni kayıt oluşmaz, ilk isteğin yanıtı aynen döner (KS-3, 3b).
13. **Değişiklik kaydı:** `AuditAction` listesindeki her işlem bir `AuditLog` kaydı oluşturur: kim, ne zaman, eski ve yeni değer.
14. **Masa PIN'i:** **[KARAR]** 4 haneli. Aynı masada 5 yanlış denemeden sonra 5 dakika boyunca `429 TOO_MANY_ATTEMPTS`.
15. **Masa oturumu:** **[KARAR]** 3 saat geçerli. Masanın adisyonu kapanınca o masanın oturumları da geçersiz olur.
16. **PIN saklama:** PIN özet (hash) olarak saklanır; sistem PIN'i kimseye geri gösteremez. Yönetici PIN'i belirlerken yeni değeri kendisi girer ve masa kartına yazar. Unutulan PIN yeniden belirlenir.
17. **QR yenileme:** Yeni QR anahtarı üretildiğinde eski anahtar geçersiz olur; eski QR ile açılmış masa oturumları da sona erer. Açık adisyon ve siparişler etkilenmez.
18. **Masa kaldırma:** Masa silinmez, `IsActive = false` yapılır. Açık adisyonu olan masa pasifleştirilemez; bu durumda `409 TABLE_HAS_OPEN_BILL` döner.
19. **Oturum iptali:** Adisyon kapanınca, QR yenilenince veya masa pasifleşince o masanın açık bütün `TableSession` kayıtları `RevokedAt` ve `RevokeReason` alır. Ardından:
    - O oturumların REST istekleri `401 TABLE_SESSION_REQUIRED` döner.
    - `table-{tableId}` grubuna `SessionEnded` olayı gönderilir (Bölüm 7). İstemci bağlantıyı kapatır ve "Oturumunuz sona erdi, lütfen QR kodu tekrar okutun" gösterir.
    - Hub, iptal edilmiş oturumla gelen yeni bağlantıyı reddeder.

---

## 5. API uç noktaları (B uygular, C çağırır)

Temel adres: `/api`. Öncelik sütunu, gereksinim raporundaki MoSCoW önceliğidir; **önce `Must` olanlar yazılır.**

### 5.1 Müşteri (masa oturumuyla, giriş yok)

| Metot ve yol | Ne yapar | Yanıtlar | Öncelik |
|---|---|---|---|
| `POST /api/public/sessions` | QR anahtarı ve PIN ile masa oturumu açar | 200, 401 `INVALID_TABLE_PIN`, 404 `TABLE_NOT_FOUND`, 429 | Must |
| `GET /api/public/menu` | Menüdeki kategoriler ve ürünler | 200, 401 | Must |
| `POST /api/public/orders` | Sipariş gönderir (`Idempotency-Key` zorunlu) | 201, 400 `EMPTY_CART`, 401, 409 `PRODUCT_UNAVAILABLE` / `INGREDIENT_NOT_REMOVABLE` | Must |
| `GET /api/public/orders` | Bu masanın açık adisyonundaki siparişler ve durumları | 200, 401 | Could |
| `POST /api/public/waiter-calls` | Garson çağırır; açık çağrı varsa onu döndürür | 201 (yeni), 200 (zaten açık), 401 | Could |

Masa oturumu, yanıttaki `tableSessionToken` ile taşınır: `Authorization: Bearer <tableSessionToken>`.

**`POST /api/public/sessions`**
```json
// istek
{ "qrKey": "k7Qm2xR9vLp4Tn8wYb3Hs1", "pin": "4821" }
// 200
{ "tableSessionToken": "eyJ...", "tableId": 7, "tableNo": 7, "expiresAt": "2026-12-05T19:42:00Z" }
```

**`GET /api/public/menu`** — 200
```json
{
  "categories": [
    {
      "id": 1,
      "name": { "tr": "Çorbalar", "en": "Soups", "zh": "汤" },
      "sortOrder": 1,
      "products": [
        {
          "id": 101,
          "name": { "tr": "Mercimek Çorbası", "en": "Lentil Soup", "zh": "扁豆汤" },
          "description": { "tr": "Limon ile servis edilir.", "en": "", "zh": "" },
          "price": 90.00,
          "imageUrl": "/images/products/101.jpg",
          "isAvailable": true,
          "isFeatured": false,
          "allergens": [],
          "ingredients": [
            { "id": 1001, "name": { "tr": "Limon", "en": "Lemon", "zh": "柠檬" }, "isRemovable": true }
          ]
        }
      ]
    }
  ]
}
```
Yalnızca `isOnMenu = true` olan ürünler gelir. Stok sayısı müşteriye gönderilmez, yalnızca `isAvailable`.

**`POST /api/public/orders`**
```json
// istek  (başlık: Idempotency-Key: 6f1c...-uuid)
{
  "items": [
    { "productId": 101, "quantity": 2, "removedIngredientIds": [] },
    { "productId": 201, "quantity": 1, "removedIngredientIds": [] }
  ],
  "customerNote": "Çorbalar sıcak olsun."
}
// 201  → Bölüm 5.5'teki Order nesnesi, "status": "PendingApproval"
```

### 5.2 Kimlik doğrulama (personel)

| Metot ve yol | Ne yapar | Yanıtlar | Öncelik |
|---|---|---|---|
| `POST /api/auth/login` | Kullanıcı adı ve parola ile giriş | 200, 401 `INVALID_CREDENTIALS` | Must |
| `GET /api/auth/me` | Giriş yapmış kullanıcının bilgisi | 200, 401 | Must |

```json
// POST /api/auth/login istek
{ "username": "kasa1", "password": "..." }
// 200
{ "accessToken": "eyJ...", "expiresAt": "2026-12-06T02:00:00Z",
  "user": { "id": 2, "username": "kasa1", "fullName": "Ayşe Kaya", "role": "Cashier" } }
```

### 5.3 Kasa ve salon (Cashier, Manager; görüntüleme için Waiter da)

| Metot ve yol | Ne yapar | Roller | Yanıtlar | Öncelik |
|---|---|---|---|---|
| `GET /api/tables` | Masalar, durumları ve açık adisyon özetleri | M, C, W | 200 | Must |
| `GET /api/orders?status=PendingApproval&date=2026-12-05&tableNo=7` | Siparişleri listeler; üç filtre de isteğe bağlı. `date` verilmezse bugün (Europe/Istanbul). Yeniden eskiye sıralı. | M, C, W | 200 | Must |
| `GET /api/orders/{id}` | Tek sipariş | M, C, W | 200, 404 | Must |
| `POST /api/orders/{id}/approve` | Onaylar: stok düşer, fiş işi oluşur | M, C | 200, 403, 409 `ORDER_NOT_PENDING` / `STOCK_INSUFFICIENT` | Must |
| `POST /api/orders/{id}/reject` | Reddeder (`{ "reason": "..." }`) | M, C | 200, 403, 409 `ORDER_NOT_PENDING` | Must |
| `PUT /api/orders/{id}/items` | Satır adetlerini düzeltir; adet `0` = satır iptali | M, C | 200, 403, 409 `ORDER_NOT_EDITABLE` / `STOCK_INSUFFICIENT` | Should |
| `POST /api/orders/{id}/cancel` | Onaylanmış siparişi iptal eder | M, C | 200, 403, 409 `ORDER_NOT_EDITABLE` | Should |
| `GET /api/bills/{id}` | Adisyon: satırlar, ödemeler, toplam, ödenen, kalan | M, C, W | 200, 404 | Must |
| `POST /api/bills/{id}/payments` | Ödeme kaydeder (`Idempotency-Key` zorunlu) | M, C | 201, 400, 403, 409 `AMOUNT_EXCEEDS_REMAINING` / `BILL_CLOSED` | Must |
| `GET /api/waiter-calls?status=Open` | Açık garson çağrıları | M, C, W | 200 | Could |
| `POST /api/waiter-calls/{id}/close` | Çağrıyı kapatır | M, C, W | 200, 404 | Could |
| `POST /api/print-jobs/{id}/retry` | Başarısız fişi yeniden gönderir (Bölüm 8.2) | M, C | 200, 401, 403, 404, 409 `PRINT_JOB_NOT_FAILED` | Must |

`Waiter` rolüyle onay, ret, düzeltme, iptal veya ödeme denemesi `403 FORBIDDEN_ROLE` döner.

**`PUT /api/orders/{id}/items`**
```json
{ "items": [ { "orderItemId": 5002, "quantity": 0 } ], "reason": "Müşteri ayranı istemedi." }
```

**`POST /api/bills/{id}/payments`**
```json
// istek  (başlık: Idempotency-Key: 9a2e...-uuid)
{ "method": "Cash", "amount": 100.00 }
// 201
{ "payment": { "id": 7001, "method": "Cash", "amount": 100.00, "recordedAt": "2026-12-05T17:10:00Z",
               "recordedBy": { "id": 2, "fullName": "Ayşe Kaya" } },
  "bill": { /* Bölüm 5.5'teki Bill nesnesi, güncel kalanla */ } }
```

### 5.4 Yönetim (yalnızca Manager)

| Metot ve yol | Ne yapar | Öncelik |
|---|---|---|
| `GET /api/categories`, `POST /api/categories`, `PUT /api/categories/{id}` | Kategori yönetimi | Must |
| `GET /api/products` | Menüde olmayanlar dahil bütün ürünler (stok sayısıyla) | Must |
| `POST /api/products`, `PUT /api/products/{id}` | Ürün ekleme ve düzenleme (fiyat dahil) | Must |
| `PATCH /api/products/{id}/menu` | Menüden kaldırma veya geri ekleme (`{ "isOnMenu": false }`) | Must |
| `PUT /api/products/{id}/stock` | Stok adedini ayarlar (`{ "stock": 20 }`) | Should |
| `POST /api/products/{id}/ingredients`, `PUT /api/ingredients/{id}` | Malzeme yönetimi | Should |
| `POST /api/tables` | Masa ekler (`{ "no": 11, "pin": "1234" }`); QR anahtarı sunucuda üretilir. 409 `DUPLICATE_VALUE` | Must |
| `PUT /api/tables/{id}` | Masa numarasını, PIN'ini veya aktifliğini değiştirir (`{ "no": 11, "pin": "5678", "isActive": true }`; alanlar isteğe bağlı). 409 `DUPLICATE_VALUE` / `TABLE_HAS_OPEN_BILL` | Must |
| `POST /api/tables/{id}/qr` | Yeni QR anahtarı üretir, eskisini geçersiz kılar (Bölüm 4, madde 17) | Must |
| `GET /api/tables/{id}/qr` | Masanın QR adresini döner: `{ "tableNo": 7, "qrUrl": "https://kroren.example/masa/k7Qm2xR9vLp4Tn8wYb3Hs1" }` | Must |
| `POST /api/products/{id}/image` | Ürün görseli yükler (`multipart/form-data`, alan adı `file`); `{ "imageUrl": "/images/products/101.jpg" }` döner | Must |
| `GET /api/staff`, `POST /api/staff`, `PATCH /api/staff/{id}` | Personel hesapları. `PATCH` gövdesi: `{ "fullName": "...", "role": "Cashier", "isActive": true, "newPassword": "..." }`; alanlar isteğe bağlı, `newPassword` parola sıfırlamadır. 409 `DUPLICATE_VALUE` | Must |
| `GET /api/orders/{id}/history` | Siparişin değişiklik geçmişi | Should |
| `GET /api/reports/daily?date=2026-12-05` | Gün sonu raporu | Should |

Ürün ve masa silme uç noktası **yoktur** (`DELETE` yazılmaz); ikisi de pasifleştirilir.

`GET /api/tables` (Bölüm 5.3) yöneticiye pasif masaları da döner; diğer rollere yalnızca aktif masaları.

**`GET /api/orders/{id}/history`** — 200
```json
{
  "orderId": 42,
  "entries": [
    {
      "at": "2026-12-05T16:45:00Z",
      "staff": { "id": 2, "username": "kasa1", "fullName": "Ayşe Kaya" },
      "action": "OrderItemsChanged",
      "description": "1 × Ayran çıkarıldı",
      "amountChange": -35.00,
      "reason": "Müşteri ayranı istemedi."
    }
  ]
}
```
Değişiklik yoksa `entries` boş listedir; ön yüz "Bu siparişte değişiklik yapılmadı" yazar (H10). `amountChange`, değişikliğin adisyon toplamına etkisidir; tutarı değiştirmeyen kayıtlarda `0.00`.

**`GET /api/reports/daily`** — 200
```json
{
  "date": "2026-12-05",
  "cashTotal": 600.00, "cardTotal": 350.00, "grandTotal": 950.00,
  "orderCounts": { "approved": 14, "rejected": 1, "cancelled": 0 },
  "products": [ { "productId": 101, "name": "Mercimek Çorbası", "quantity": 12, "revenue": 1080.00 } ]
}
```
Gün, Europe/Istanbul saatine göre 00:00–23:59'dur. Ödemesi olmayan günde toplamlar `0.00`, `products` boş liste.

### 5.5 Ortak yanıt nesneleri

**Order**
```json
{
  "id": 42,
  "tableNo": 7,
  "billId": 310,
  "status": "PendingApproval",
  "createdAt": "2026-12-05T16:42:00Z",
  "decidedAt": null,
  "decidedBy": null,
  "rejectReason": null,
  "customerNote": "Çorbalar sıcak olsun.",
  "printStatus": null,
  "items": [
    { "id": 5001, "productId": 101, "productName": { "tr": "Mercimek Çorbası", "en": "Lentil Soup", "zh": "扁豆汤" },
      "unitPrice": 90.00, "quantity": 2, "lineTotal": 180.00, "isCancelled": false,
      "removedIngredients": [ { "id": 1001, "name": { "tr": "Limon", "en": "Lemon", "zh": "柠檬" } } ] },
    { "id": 5002, "productId": 201, "productName": { "tr": "Ayran", "en": "Ayran", "zh": "酸奶饮料" },
      "unitPrice": 35.00, "quantity": 1, "lineTotal": 35.00, "isCancelled": false,
      "removedIngredients": [] }
  ],
  "total": 215.00
}
```
`removedIngredients`: müşterinin çıkardığı malzemeler; her öğe malzemenin kimliği ve çok dilli adıdır.
`printStatus`: siparişin son fiş işinin durumu (`Pending`, `Printed`, `Failed`) ya da onaylanmadıysa `null`.

**Bill**
```json
{
  "id": 310, "tableNo": 7, "status": "Open", "openedAt": "2026-12-05T16:42:00Z", "closedAt": null,
  "orders": [ /* Order nesneleri */ ],
  "payments": [ { "id": 7001, "method": "Cash", "amount": 100.00, "recordedAt": "...", "recordedBy": { "id": 2, "fullName": "Ayşe Kaya" } } ],
  "total": 215.00, "paid": 100.00, "remaining": 115.00
}
```

**Table** (`GET /api/tables` listesinin öğesi)
```json
{ "id": 7, "no": 7, "status": "HasPendingOrder", "openBillId": 310, "total": 215.00, "remaining": 115.00, "hasOpenWaiterCall": false }
```

---

## 6. Yetki özeti

| İşlem | Müşteri (masa oturumu) | Waiter | Cashier | Manager |
|---|---|---|---|---|
| Menüyü görme, sipariş gönderme | ✓ (yalnız kendi masası) | — | — | — |
| Sipariş ve adisyon görüntüleme | yalnız kendi masası | ✓ | ✓ | ✓ |
| Onay, ret, düzeltme, iptal | — | — | ✓ | ✓ |
| Ödeme kaydı | — | — | ✓ | ✓ |
| Menü, fiyat, stok, personel | — | — | — | ✓ |
| Masa ekleme, PIN, QR yenileme | — | — | — | ✓ |
| Rapor ve değişiklik geçmişi | — | — | — | ✓ |

Yetki denetimi **her zaman sunucuda** yapılır. Ön yüzde düğmeleri gizlemek yalnızca kullanım kolaylığıdır.

---

## 7. SignalR olayları (D uygular, C dinler)

Hub adresi: `/hubs/restaurant`. Sunucu, bağlanan istemciyi kimliğine göre gruplara ekler:

| Grup | Kim |
|---|---|
| `staff` | `Manager`, `Cashier`, `Waiter` |
| `printer` | `Printer` |
| `table-{tableId}` | O masanın müşteri oturumları |
| `tables` | Bütün masaların müşteri oturumları (SignalR'da joker karakterle gruba yayın yapılamadığı için) |

Müşteri oturumu hem `table-{tableId}` hem `tables` grubuna eklenir. Gruplama `RestaurantHub.OnConnectedAsync` içinde, token'daki role göre yapılır (D).

İstemci hub'a **olay göndermez**; bütün değişiklikler REST uç noktalarıyla yapılır, sunucu sonucu olay olarak yayınlar.

| Olay | Kime | Ne zaman | Veri |
|---|---|---|---|
| `ReceiveNewOrder` | `staff` | Müşteri sipariş gönderince | Order nesnesi |
| `OrderStatusChanged` | `staff`, `table-{id}` | Onay, ret, iptal, düzeltme | `{ orderId, tableNo, status, printStatus }` |
| `PaymentRecorded` | `staff` | Ödeme kaydedilince | `{ billId, tableNo, paymentId, method, amount, remaining, billStatus }` |
| `TableStatusChanged` | `staff` | Masa durumu değişince | Table nesnesi |
| `StockUpdated` | `staff`, `tables` | Stok veya `isAvailable` değişince | `{ productId, isAvailable }` |
| `WaiterCalled` | `staff` | Garson çağrılınca | `{ callId, tableNo, createdAt }` |
| `PrintJobCreated` | `printer` | Fiş işi oluşunca | PrintJob nesnesi (Bölüm 8) |
| `PrintJobStatusChanged` | `staff` | Fiş basılınca, hata verince veya yeniden gönderilince | `{ printJobId, orderId, tableNo, status, lastError }` |
| `SessionEnded` | `table-{id}` | Masa oturumları iptal edilince (Bölüm 4, madde 19) | `{ tableNo, reason }` |

### 7.1 Olayların yayınlanması

B'nin kodu hub'a doğrudan erişmez (`IHubContext` kullanmaz). Olaylar `Shared/Contract/IRestaurantNotifier` arayüzü üzerinden yayınlanır; arayüzü D uygular (`Hubs/RestaurantNotifier.cs`).

| Arayüz metodu | Olay |
|---|---|
| `NewOrderAsync(order)` | `ReceiveNewOrder` |
| `OrderStatusChangedAsync(tableId, payload)` | `OrderStatusChanged` |
| `PaymentRecordedAsync(payload)` | `PaymentRecorded` |
| `TableStatusChangedAsync(table)` | `TableStatusChanged` |
| `StockUpdatedAsync(payload)` | `StockUpdated` |
| `WaiterCalledAsync(payload)` | `WaiterCalled` |
| `PrintJobCreatedAsync(printJob)` | `PrintJobCreated` |
| `PrintJobStatusChangedAsync(payload)` | `PrintJobStatusChanged` |
| `SessionEndedAsync(tableId, payload)` | `SessionEnded` |

Olay verilerinin tipleri `Shared/Contract/RealtimePayloads.cs` içindedir. Tam nesne taşıyan üç olayda (sipariş, masa, fiş işi) veri, Bölüm 5.5 ve 8'deki nesnelerdir.

- Olay, veritabanı işlemi **başarıyla kaydedildikten sonra** yayınlanır. Kaydı geri alınan bir işlem için olay gönderilmez.
- Olay gönderilemezse işlem geri alınmaz; hata günlüğe yazılır. İstemciler yeniden bağlanınca listeleri REST ile yeniden yükledikleri için veri kaybolmaz.
- Testlerde `IRestaurantNotifier` sahte bir uygulamayla değiştirilerek hangi olayın hangi veriyle çağrıldığı doğrulanır.

### 7.2 Bağlantı kopması

Bağlantı koparsa istemci otomatik yeniden bağlanır (`withAutomaticReconnect`) ve ardından ilgili listeleri REST ile **yeniden yükler**. Bağlantı yokken kaçırılan olaylar tekrar gönderilmez (H5: kesinti sırasında gelen siparişler kaybolmadan listelenir).

---

## 8. Fiş işi ve fiş programı (D iş kolu)

Kasa bilgisayarındaki fiş programı `Printer` rolüyle giriş yapar, hub'ın `printer` grubuna bağlanır ve şu uç noktaları kullanır:

| Metot ve yol | Ne yapar | Roller | Yanıtlar | Öncelik |
|---|---|---|---|---|
| `GET /api/print-jobs?status=Pending` | Program açılınca veya yeniden bağlanınca bekleyen işleri alır | Printer | 200, 401, 403 | Must |
| `POST /api/print-jobs/{id}/result` | Sonucu bildirir: `{ "success": true }` ya da `{ "success": false, "error": "Kağıt bitti" }` | Printer | 200, 400, 401, 403, 404, 409 `PRINT_JOB_NOT_PENDING` | Must |
| `POST /api/print-jobs/{id}/retry` | Başarısız işi yeniden gönderir (Bölüm 5.3) | Manager, Cashier | 200, 401, 403, 404, 409 `PRINT_JOB_NOT_FAILED` | Must |

Program, `Printed` olarak bildirdiği bir işi **bir daha basmaz** (iş `id`'sini hatırlar). Basılamazsa kasiyer ekranında uyarı çıkar (`PrintJobStatusChanged`), kasiyer `retry` ile yeniden gönderir (H6, KS-2 3a).

**PrintJob nesnesi** (fiş Türkçe basılır; bu yüzden ürün adları yalnızca Türkçe gelir)
```json
{
  "id": 9001,
  "type": "New",
  "orderId": 42,
  "tableNo": 7,
  "createdAt": "2026-12-05T16:43:10Z",
  "lines": [
    { "name": "Mercimek Çorbası", "quantity": 2, "previousQuantity": null, "removedIngredients": ["Limon"] },
    { "name": "Ayran", "quantity": 1, "previousQuantity": null, "removedIngredients": [] }
  ],
  "note": "Çorbalar sıcak olsun."
}
```
### 8.1 Fiş türleri ve satırlar

| Tür | Başlık | `lines` | Satırın basılışı |
|---|---|---|---|
| `New` | — | Siparişin bütün satırları; `previousQuantity` = `null` | `2 × Mercimek Çorbası` |
| `Update` | `DÜZELTME` | Yalnızca değişen satırlar; `quantity` yeni adet, `previousQuantity` eski adet. `note` düzeltme nedenidir. | Adet değiştiyse `Ayran: 2 → 1`; `quantity` = 0 ise `İPTAL: 1 × Ayran` |
| `Cancel` | `İPTAL` | Siparişin iptal edilen bütün satırları; `quantity` = 0, `previousQuantity` iptalden önceki adet. `note` iptal nedenidir. | `İPTAL: 2 × Mercimek Çorbası` |

Çıkarılan malzemeler her türde satırın altına `- Limonsuz` biçiminde basılır.
- Fişte fiyat yazmaz; mutfak fişidir.
- Fiş en geç 5 saniye içinde basılmalı, Türkçe karakterler doğru çıkmalıdır (işlevsel olmayan gereksinim).

### 8.2 Sonuç bildirimi ve yeniden basma

| Durum | Ne olur |
|---|---|
| İş `Pending`, program `success: true` bildirir | İş `Printed` olur; `PrintedAt` yazılır; `Attempts` 1 artar; `PrintJobStatusChanged` yayınlanır. 200 |
| İş `Pending`, program `success: false` bildirir | İş `Failed` olur; `LastError` yazılır; `Attempts` 1 artar; `PrintJobStatusChanged` yayınlanır, kasiyer ekranında uyarı çıkar. 200 |
| Aynı sonuç ikinci kez bildirilir (ağ hatası yüzünden tekrar): `Printed` + başarılı veya `Failed` + başarısız | Hiçbir şey değişmez, olay yayınlanmaz. 200 |
| Mevcut durumla çelişen sonuç: `Printed` + başarısız veya `Failed` + başarılı | Hiçbir şey değişmez. 409 `PRINT_JOB_NOT_PENDING` |
| Kasiyer `retry` yapar, iş `Failed` | **Aynı iş** (aynı `id`) `Pending` olur; `Attempts` değişmez; `LastError` korunur. İş, aynı nesneyle `printer` grubuna `PrintJobCreated` olarak yeniden gönderilir; `PrintJobStatusChanged` yayınlanır. 200 |
| Kasiyer `retry` yapar, iş `Failed` değil | 409 `PRINT_JOB_NOT_FAILED` |

Program, `Printed` olarak bildirdiği iş `id`'lerini hatırlar ve aynı işi bir daha basmaz. Aynı iş `PrintJobCreated` ile ikinci kez gelirse (ör. yeniden bağlanma sonrası) yalnızca durumu `Pending` ise basar.

### 8.3 Fiş programının kimliği

- Program `yazici` kullanıcısıyla (`Printer` rolü) `POST /api/auth/login` üzerinden giriş yapar.
- Kullanıcı adı ve parola kasa bilgisayarında, git'e girmeyen `printer/appsettings.local.json` dosyasında durur. Repoya gerçek parola girmez.
- Program token'ın süresi dolmadan (en geç 10 dakika kala) ya da herhangi bir istekte 401 alınca yeniden giriş yapar ve SignalR bağlantısını yeni token'la yeniden kurar.
- Fiş programı backend çözümünün parçası değildir; `printer/` altında kendi çözüm dosyası (`Kroren.Printer.slnx`) ve test projesi vardır.

---

## 9. Ortak deneme verisi (A iş kolu üretir, herkes kullanır)

Sahte API'ler, testler ve demolar bu değerleri kullanır; böylece herkesin örneği birbirini tutar. Gereksinim raporundaki örneklerle aynıdır.

| Tür | Kayıtlar |
|---|---|
| Masalar | 1–10 numaralı masalar, hepsi aktif. Masa 7: `qrKey = "k7Qm2xR9vLp4Tn8wYb3Hs1"`, PIN `4821`. Diğer masaların PIN'i deneme verisinde masa numarasının 4 haneye sıfırla tamamlanmış hâlidir (Masa 3: `0003`, Masa 10: `0010`). |
| Kategoriler | 1 Çorbalar · 2 Ana Yemekler · 3 İçecekler · 4 Tatlılar |
| Ürünler | 101 Mercimek Çorbası 90,00 TL, stok 50 (malzeme: Limon, çıkarılabilir) · 201 Ayran 35,00 TL, stok 3 (H9 örneği) · 301 Mantı 180,00 TL, stok 20 (malzeme: Yoğurt çıkarılabilir, Hamur çıkarılamaz) |
| Personel | `yonetici` (Manager) · `kasa1` Ayşe Kaya (Cashier) · `garson1` (Waiter) · `yazici` (Printer). Deneme parolaları yalnızca seed dosyasında durur, repoya gerçek parola girmez. |
| Örnek senaryo | Masa 7: 2 Mercimek + 1 Ayran = **215,00 TL**; 100,00 TL nakit sonrası kalan **115,00 TL** (H2, H4). |

Deneme verisi geliştirme ortamında uygulama açılırken yüklenir; üretim ortamında yüklenmez.

---

## 10. Doğrulama: test sözleşmesi

Bu sözleşmedeki her uç nokta, her yanıt kodu ve her iş kuralı otomatik bir testle doğrulanır. **Testi olmayan iş bitmiş sayılmaz.**

### 10.1 Test türleri

| Tür | Neyi doğrular | Nerede | Kim yazar |
|---|---|---|---|
| Birim | Bölüm 4'teki iş kuralları ve hesaplar (kalan tutar, stok, adisyon kapanışı, fiyatın satıra kopyalanması) | `backend/tests/Kroren.Tests/Unit/<Özellik>/` | Kodu yazan |
| Entegrasyon | Bölüm 5'teki uç noktalar: her yanıt kodu, yetki (401/403), veritabanıyla birlikte | `backend/tests/Kroren.Tests/Integration/<Özellik>/` | Kodu yazan |
| SignalR | Bölüm 7'deki olayların doğru gruba, doğru veriyle gitmesi; gruplama ve oturum iptali | `Integration/Hubs/` | D · Haberleşme |
| Fiş uç noktaları | Bölüm 8.2'deki durum geçişleri ve yanıt kodları | `Unit/Printing/`, `Integration/Printing/` | D · Haberleşme |
| Fiş | Bölüm 8'deki fiş metninin üretimi (yazıcısız) | `printer/` test projesi | D · Haberleşme |
| Ön yüz bileşen | Kabul ölçütlerindeki ekran davranışları | `frontend/` | C · Ön yüz |
| Sistem ve yük | İşlevsel olmayan gereksinimler: 20 eşzamanlı sipariş, 2 sn bildirim, 3 sn menü | Ayrı görev (k6) | Ekip |
| Kabul | Gereksinim raporundaki KS-1, KS-2, KS-3 senaryoları, müşteriyle | El ile, Hafta 12 | Ekip ve müşteri |

### 10.2 Kapsama kuralları
1. **Her kabul ölçütü** (gereksinim raporundaki H1–H15'in başarılı, olumsuz ve yetki ölçütleri) en az bir otomatik testle karşılanır. Otomatikleştirilemeyen ölçüt (ör. gerçek yazıcıda basım süresi) için el ile deneme adımları ilgili PR'a yazılır.
2. **Her uç nokta için Bölüm 5'te listelenen her yanıt kodu** bir entegrasyon testiyle doğrulanır.
3. **Bölüm 4'teki her iş kuralı** birim testiyle, sınır değerleriyle birlikte doğrulanır.
4. Mükerrer istek (`Idempotency-Key`) ve aynı siparişe art arda onay, ödeme ve sipariş için ayrıca test edilir.

### 10.3 İzlenebilirlik
Her test, karşıladığı hikâyeyi ve kabul ölçütünü adında ve etiketlerinde taşır:

```csharp
[Fact(DisplayName = "H4 AC2 · Kalan tutardan fazla ödeme 409 döner")]
[Trait("Hikaye", "H4"), Trait("AC", "AC2"), Trait("Tur", "Entegrasyon")]
```

Hikâyeye bağlı olmayan kural testleri `Trait("Kural", "B4-M7")` (Bölüm 4, madde 7) etiketini taşır. Bir hikâyenin testleri şöyle listelenir:

```powershell
dotnet test backend/Kroren.slnx --filter "Hikaye=H4"
```

Gereksinim → kod → test izlenebilirlik tablosu (Ödev 3, test stratejisi) bu adlardan çıkarılır.

### 10.4 Ortak kurallar
- Testler Bölüm 9'daki deneme verisinin değerlerini kullanır; her test kendi verisini oluşturur ve başka teste bağlı olmaz.
- Entegrasyon testleri gerçek PostgreSQL ile çalışır: `Infrastructure/KrorenApiFactory`, Testcontainers üzerinden geçici bir `postgres:17` kabı açar. EF Core InMemory sağlayıcısı kullanılmaz. Testleri çalıştırmak için Docker açık olmalıdır.
- Şimdiki zaman `TimeProvider` ile alınır; testler zamanı sabitler.
- **[KARAR]** Ön yüz testleri: Vitest ve React Testing Library.

### 10.5 Sürekli entegrasyon
`.github/workflows/test.yml`, her push ve her PR'da derleme ve bütün testleri çalıştırır. **Testleri kırmızı olan PR birleştirilmez.** `main` dalının koruma ayarında bu kontrol "zorunlu" yapılır.

---

## 11. Sürüm notları ve açık kararlar

- [ ] Veritabanı adlandırması: `snake_case` + `EFCore.NamingConventions` (Bölüm 1)
- [ ] Kimlik doğrulama: JWT (Bölüm 1)
- [ ] Token süreleri: personel 12 saat, masa oturumu 3 saat (Bölüm 1.4)
- [ ] Masa PIN'i uzunluğu ve deneme sınırı (Bölüm 4, madde 14)
- [ ] Masa oturumu süresi (Bölüm 4, madde 15)
- [ ] Onaylanmış siparişte müşteri ekleme yapabilir mi, yoksa her ekleme yeni sipariş mi? (Bu sözleşmede: her gönderim yeni bir sipariştir.)
- [ ] Ön yüz test araçları: Vitest ve React Testing Library (Bölüm 10.4)
- [ ] Ön yüz–arka uç bağlantısı: Vite proxy, arka uçta CORS yok (Bölüm 1)
- [ ] QR adresinin biçimi: `<ön yüz adresi>/masa/<qrKey>` (Bölüm 1)
- [ ] Alan sınırları (Bölüm 1.3)
- [ ] Masa birleştirme ve adisyon taşıma yok varsayıldı (veri modeli varsayımı); müşteriye sorulacak.

## Ek · Ön yüz demosunun bu sözleşmeye uyarlanması (C iş kolu)

Demo (`kroren.zip`) bu sözleşmeden önce yazıldı. Gerçek API'ye geçerken şunlar değişmeli:

| Demoda | Sözleşmede |
|---|---|
| `OrderStatus = 'pending' \| 'preparing' \| 'completed' \| 'rejected'` | `PendingApproval`, `Approved`, `Rejected`, `Cancelled` + ayrı `printStatus` |
| Ödeme türü `'Nakit' \| 'Kart'` | `PaymentMethod`: `Cash`, `Card` (ekranda Türkçe gösterilir) |
| Rol `'Kasiyer' \| 'Yonetici'` | `Cashier`, `Manager` (+ `Waiter`, `Printer`) |
| `LocalizedString` anahtarları `TR`, `EN`, `ZH` | `tr`, `en`, `zh` |
| Sipariş kimliği `"#0142"` (metin) | `42` (sayı); `#0042` biçimi yalnızca ekranda |
| `createdAt: "19:42"` | ISO 8601 UTC |
| `deleteProduct()` | `PATCH /api/products/{id}/menu` (ürün silinmez) |
| `OrderItem.notes` (serbest metin malzeme notu) | `removedIngredientIds` + sipariş düzeyinde `customerNote` |
| Ön yüzde hesaplanan toplamlar | Sunucudan gelen `total`, `paid`, `remaining` |
| SignalR olay adları | Aynı kalır; `PrintJobCreated` ve `PrintJobStatusChanged` eklendi |
| `API_BASE_URL = 'http://localhost:5000/api'` | Göreli `/api`; `vite.config.ts` içinde `/api` ve `/hubs` için proxy (Bölüm 1) |
| Menü adresi `/menu?masa=7` | `/masa/<qrKey>`; masa numarası oturum yanıtından gelir |
