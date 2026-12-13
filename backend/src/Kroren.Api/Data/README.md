# Data/ · veri katmanı kuralları

Bu klasör A · Veri iş koluna aittir. Varlıkların alanları ve kısıtları `docs/CONTRACT.md` Bölüm 3'tedir; bu dosya yalnızca veri kulvarının kod içi kurallarını anlatır.

## Dosya yerleşimi

| Ne | Nerede |
|---|---|
| Varlık sınıfları | `Entities/<Varlık>.cs` (namespace `Kroren.Api.Data.Entities`) |
| Yapılandırmalar | `Configurations/<Varlık>Configuration.cs` (`IEntityTypeConfiguration<T>`) |
| Ortak kod (dönüştürücüler, ad yardımcıları) | `Conventions/` |
| Migration'lar | `Migrations/` (yalnızca veri kulvarı üretir) |
| Deneme verisi (yalnızca geliştirme ortamı) | `Seed/`: değerler `DevelopmentSeedData`, yazma `DevelopmentSeeder`, ne zaman `DevelopmentSeedExtensions` |
| Enum'lar | `Shared/Contract/Enums.cs` (sözleşme dosyası; burada tekrar tanımlanmaz) |

`AppDbContext.OnModelCreating` yalnızca `ApplyConfigurationsFromAssembly` içerir. Arka uç kulvarı varlıkları kullanır, değiştirmez; eksik alan için veri kulvarına iş kaydı açar.

## Bütün modele kendiliğinden uygulananlar

`AppDbContext` içinde tek yerde tanımlıdır; yapılandırma dosyalarında tekrar yazılmaz.

| Kural | Nasıl | Örnek |
|---|---|---|
| snake_case adlar | `UseSnakeCaseNamingConvention()` (`OnConfiguring`) | `IsSoldOut` → `is_sold_out` |
| Para | Her `decimal` → `numeric(10,2)` | `Price` → `numeric(10,2)` |
| Enum'lar metin | Her enum → `text` | `OrderStatus.PendingApproval` → `'PendingApproval'` |
| Çok dilli metin | `LocalizedText` → `jsonb` | `{"tr": "Mercimek Çorbası", "en": "Lentil Soup", "zh": "扁豆汤"}` |

## Tablo adları

Tablo adı `DbSet`'in adından gelir. `DbSet`'ler şu adlarla eklenir:

| Varlık | `DbSet` adı | Tablo |
|---|---|---|
| `Category` | `Categories` | `categories` |
| `Product` | `Products` | `products` |
| `Ingredient` | `Ingredients` | `ingredients` |
| `BundleItem` | `BundleItems` | `bundle_items` |
| `DiningTable` | `DiningTables` | `dining_tables` |
| `TableSession` | `TableSessions` | `table_sessions` |
| `WaiterCall` | `WaiterCalls` | `waiter_calls` |
| `Staff` | `Staff` | `staff` |
| `Bill` | `Bills` | `bills` |
| `Order` | `Orders` | `orders` |
| `OrderItem` | `OrderItems` | `order_items` |
| `OrderItemRemovedIngredient` | `OrderItemRemovedIngredients` | `order_item_removed_ingredients` |
| `Payment` | `Payments` | `payments` |
| `AuditLog` | `AuditLogs` | `audit_logs` |
| `PrintJob` | `PrintJobs` | `print_jobs` |

Her veri PR'ı yalnızca kendi tablolarının `DbSet`'lerini ekler. EF Core migration üretirken `AppDbContext`'in tanıdığı bütün tablolara bakar; başkasının `DbSet`'i önceden eklenirse onun tablosu kurallarıyla birlikte değil, yarım oluşturulur.

## Kısıt ve indeks adları

Elle verilen adlar `Conventions/DbNames` ile üretilir:

| Tür | Biçim | Örnek |
|---|---|---|
| `CHECK` | `ck_<tablo>_<kural>` | `ck_bills_status_closed_at` |
| Benzersiz indeks | `ux_<tablo>_<sütunlar ya da kural>` | `ux_bills_table_open` |
| Diğer indeksler | `ix_<tablo>_<sütunlar>` | `ix_orders_bill_id_status` |

Birincil ve yabancı anahtar adları (`pk_`, `fk_`) kendiliğinden üretilir.

## İlişkiler

- **Silme yok:** Her ilişkide `OnDelete(DeleteBehavior.Restrict)` açıkça yazılır. EF Core'un varsayılanı zincirleme silmedir (`CASCADE`); geçmiş adisyonlar ve raporlar bozulmasın diye kullanılmaz.
- **Gezinme kuralı:** Menü, masa ve personel sınıflarından (Kişi 1) sipariş, ödeme, kayıt ve fiş sınıflarına (Kişi 2) gezinme özelliği yazılmaz. Örneğin `DiningTable.Bills` ya da `Staff.Payments` yoktur; bağlantı öbür taraftan kurulur (`Bill.Table`, `Payment.RecordedBy`). Aksi hâlde Kişi 1'in migration'ı Kişi 2'nin tablolarını da oluşturur.

## Türler

- **Zaman:** `DateTimeOffset`, veritabanında `timestamptz`. Değer `TimeProvider.GetUtcNow()` ile alınır (UTC).
- **JSON içerik** (`AuditLog.OldValue`, `AuditLog.NewValue`, `PrintJob.Payload`): `JsonDocument`, veritabanında `jsonb`.
- **Kimlikler:** `int` identity. İstisnalar: `TableSession.Id` (`Guid`), `AuditLog.Id` (`long`).

## Deneme verisi

`docs/CONTRACT.md` Bölüm 9'daki ortak deneme verisi `Seed/` klasöründedir.

- Yalnızca geliştirme ortamında (`Development`) ve menü, masa ve personel tablolarının hepsi boşken yüklenir. Testlerde (`Testing`) ve sunucuda yüklenmez. `HasData` kullanılmaz.
- `Program.cs`'ten tek satırla çağrılır: `await app.SeedDevelopmentDataAsync();`
- Kimlikler sözleşmedeki numaralardır (masa = masa no, kategori 1–5, ürün 101–501). Yüklemeden sonra kimlik sayaçları en büyük kimliğe ilerletilir.
- Malzeme numaraları (sözleşmede yok): 1 Limon (101), 2 Yoğurt (301), 3 Hamur (301).
- Örnek senaryo (`DevelopmentSampleScenario`) ayrı adımdır: adisyon tablosu boşsa ve Masa 7, `kasa1`, ürün 101 ve 201 varsa yüklenir; deneme verisi önceden yüklenmiş veritabanına da eklenir. Masa 7'de açık adisyon, `kasa1`'in onayladığı 2 × Mercimek Çorbası (Limonsuz) + 1 × Ayran = 215,00 TL, "Çorbalar sıcak olsun." notu, 100,00 TL nakit ödeme (kalan 115,00 TL), iki değişiklik kaydı ve basılmış (`Printed`) fiş işi. Numaraları veritabanı verir; bütün kayıtların zamanı yükleme anıdır. Yeni masa, ürün ya da personel eklemez.
- Deneme parolası ve yöneticinin deneme onay PIN'i yalnızca `Seed/DevelopmentSeedData.cs` içindedir; veritabanına `PasswordHasher<Staff>` özetleri yazılır. Giriş ve PIN doğrulaması aynı özetleyiciyi kullanmalıdır.
- Veritabanına bağlanılamıyorsa ya da uygulanmamış migration varsa uyarı yazılır ve uygulama açılmaya devam eder.

## Testler

- Kısıt testleri `backend/tests/Kroren.Tests/Integration/Data/` altında, gerçek PostgreSQL ile yazılır; InMemory sağlayıcı kullanılmaz.
- Etiket: `Trait("Kural", "B3-<Varlık>")` (ör. `B3-Bill`); kısıt Bölüm 4'teki bir kuraldan geliyorsa ek olarak `B4-Mxx`. Bu dosyadaki ortak kuralların testleri `B1-…` etiketini taşır.
- Deneme verisi testleri `Trait("Kural", "B9-DenemeVerisi")` etiketini taşır (sözleşme Bölüm 9).
- Çalıştırma: `dotnet test backend/Kroren.slnx --filter "Kural~B3-"`
