# Katkı kuralları

Bu repoda sekiz kişi aynı anda çalışıyor. Aşağıdaki kurallar, kimsenin bir başkasının işini bozmaması ve herkesin işinin GitHub'da izlenebilmesi içindir. Kod yazmaya başlamadan önce bu dosyayı ve [`docs/CONTRACT.md`](docs/CONTRACT.md) dosyasını okuyun.

## 1. Başlangıç

Gerekenler: .NET 10 SDK, Docker Desktop, Git. Ön yüz için ayrıca Node.js.

```powershell
git clone https://github.com/slayytherinn/bz313-2026-grup15.git
cd bz313-2026-grup15
docker compose up -d                          # yerel PostgreSQL
dotnet build backend/Kroren.slnx
dotnet test backend/Kroren.slnx
dotnet run --project backend/src/Kroren.Api   # http://localhost:5000/api/health
```

`/api/health` adresi `{"status":"ok","database":"ok"}` döndürüyorsa ortamınız hazırdır.

## 2. İş kayıtları (Issues)

Bütün işler GitHub Issues üzerinden yürür. Üç tür kayıt vardır:

| Tür | Örnek | Kime atanır | Ne zaman kapanır |
|---|---|---|---|
| **Kullanıcı hikâyesi** | `H3 · Kasiyer siparişi onaylar veya reddeder` | Kimseye | Bütün alt görevleri kapanınca |
| **Görev** | `Sipariş onay ve ret uç noktaları` | **Tek kişiye** | Onu çözen PR birleşince |
| **Karar / süreç** | `Kimlik doğrulama yöntemi`, `KT3 demo provası` | Kararı veya işi yürüten tek kişiye | Sonuç kayda yazılınca |

**Görev açarken:**
1. Önce Issues sekmesinde arayın; benzer bir kayıt varsa yenisini açmayın.
2. **New issue → Görev** şablonunu kullanın. İlk satıra bağlı olduğu hikâyeyi yazın: `Hikâye: #3`. Hiçbir hikâyeye bağlanmayan görev açılmaz.
3. Görevi kendinize atayın (Assignee). Bir görevin tek sorumlusu olur.
4. Etiket olarak iş kolunuzu (`veri`, `backend`, `frontend`, `haberlesme`) ve hikâyenin önceliğini (`must`, `should`, `could`) seçin.
5. Görevi hikâyenin "Alt işler" listesine ekleyin.
6. Görev bir kişinin 1–2 günde bitireceği büyüklükte olmalı; daha büyükse bölün.

**Aynı anda en fazla 2 göreviniz** olsun. Yeni görev almadan önce eldekini bitirin ya da bekleyen bir PR'ı inceleyin.

Bir iş başka bir işi veya kararı bekliyorsa kayda `engelli` etiketini ekleyin ve neyi beklediğini yorum olarak yazın.

## 3. İş kolları ve klasörler

Herkes yalnızca kendi iş kolunun klasörlerinde değişiklik yapar. Başka bir klasörde değişiklik gerekiyorsa o iş kolunun sahibine iş kaydı açın.

| İş kolu | Kod | Testler |
|---|---|---|
| A · Veri (Samet, Elif) | `backend/src/Kroren.Api/Data/` | `backend/tests/Kroren.Tests/Unit/Data/`, `backend/tests/Kroren.Tests/Integration/Data/` |
| B · Arka uç (Aybala, Esra) | `backend/src/Kroren.Api/Features/` (`Printing/` hariç) | `backend/tests/Kroren.Tests/Unit/<Özellik>/`, `backend/tests/Kroren.Tests/Integration/<Özellik>/` (Auth, Menu, Tables, Orders, Payments, Reports) |
| C · Ön yüz (Roaa, Sude) | `frontend/` | `frontend/` içindeki testler |
| D · Haberleşme ve donanım (Ayşe Sıla, Özge) | `backend/src/Kroren.Api/Hubs/`, `backend/src/Kroren.Api/Features/Printing/`, `printer/`, `docker-compose.yml` | `backend/tests/Kroren.Tests/Integration/Hubs/`, `backend/tests/Kroren.Tests/Unit/Printing/`, `backend/tests/Kroren.Tests/Integration/Printing/`, `printer/` içindeki testler |
| Herkes | `docs/` | — |
| **Ortak** (değişiklik ayrı `chore/` PR'ı ile) | `Program.cs`, `backend/Kroren.slnx`, `backend/tests/Kroren.Tests/Infrastructure/`, `.github/`, `global.json`, `.gitattributes`, `.editorconfig` | — |

**Ortak dosyalar için özel kurallar:**
- `Program.cs`: Yeni kod eklenmez. Her özellik kendi klasöründeki `…Module.cs` dosyasını doldurur.
- `Kroren.slnx`: Fiş programı kendi çözüm dosyasını (`printer/Kroren.Printer.slnx`) kullanır; backend çözümüne proje eklenmez.
- `.github/workflows/`: Yeni bir test adımı (ör. fiş programının testleri) ayrı bir `chore/` PR'ı ile eklenir.
- SignalR olayları: Arka uç kodu hub'a doğrudan erişmez; `Shared/Contract/IRestaurantNotifier` arayüzünü çağırır (`docs/CONTRACT.md` Bölüm 7.1).
- `AppDbContext.cs` ve `Data/Migrations/`: Yalnızca A · Veri değiştirir. Göçü yalnızca A oluşturur; iki kişi aynı anda göç oluşturmaz.
- `Shared/Contract/`, `frontend/src/shared/contract/`, `docs/CONTRACT.md`: Sözleşmedir; değişiklik Bölüm 5'teki kurala tabidir.
- `package.json`, `*.csproj`: Yeni paket ayrı ve küçük bir PR ile eklenir.

## 4. Dal, commit ve PR

```powershell
git checkout main
git pull origin main
git checkout -b feat/21-orders-onay-ret      # önek / iş kaydı no / kısa ad
# ... çalışın, küçük commit'ler atın ...
git fetch origin
git merge origin/main                         # PR'dan önce main'deki yenilikleri alın
git push -u origin feat/21-orders-onay-ret
```

| Dal öneki | Ne için |
|---|---|
| `feat/` | yeni özellik |
| `fix/` | hata düzeltme |
| `db/` | şema veya göç (yalnızca A · Veri) |
| `contract/` | sözleşme değişikliği |
| `docs/` | belge, tutanak |
| `chore/` | proje ayarları, araçlar |

**PR kuralları:**
- `main`'e doğrudan push yapılamaz; her değişiklik PR ile girer.
- PR açıklaması `Closes #<görev no>` ile başlar. PR birleşince görev kendiliğinden kapanır.
- Açıklamada ne yapıldığı, hangi kabul ölçütlerinin karşılandığı ve nasıl denendiği yazılır.
- İşe başlar başlamaz **Draft PR** açın; böylece herkes kimin hangi dosyalarda çalıştığını görür.
- Bir PR tek bir işi kapsar ve küçük olur (yaklaşık 300 satırı geçmez).
- Dal en geç **2 gün** içinde birleştirilir.
- PR'dan önce `git diff --stat` ile değişen dosyalara bakın; işinizle ilgisiz dosya varsa çıkarın.
- Birleştikten sonra dal silinir; eski dalda çalışmaya devam edilmez.

## 5. Sözleşme değişikliği

`docs/CONTRACT.md` ve `Shared/Contract/` gibi sözleşme dosyalarındaki bir ad veya biçim, birden fazla iş kolunun kodunu etkiler. Bu yüzden:
- Değişiklik `contract/` önekli ayrı bir PR ile yapılır; içine özellik kodu karışmaz.
- PR, **biri arka uçtan biri ön yüzden iki onay** alır.
- Sözleşme PR'ı birleşmeden ona dayanan kod birleştirilmez.

## 6. İnceleme

- PR incelerken: kod çalışıyor mu, **karşılanan her kabul ölçütü ve her yanıt kodu için test var mı**, sözleşmeye uyuyor mu, başka iş kolunun klasörüne dokunulmuş mu?
- Ödeme ve kalan tutar hesaplarını değiştiren PR'lar iki kişi tarafından incelenir.
- Bekleyen PR'lar yeni görevden önce gelir: yarım kalan iş, yeni işten pahalıdır.

## 7. Testler

Testler hem projenin güvencesi hem de değerlendirmenin önemli bir parçası. Ayrıntılı kurallar [`docs/CONTRACT.md`](docs/CONTRACT.md) Bölüm 10'da; kısaca:

- **Her kabul ölçütüne en az bir test.** Görevinizin karşıladığı her başarılı akış, olumsuz durum ve yetki ölçütü otomatik bir testle doğrulanır.
- **Her uç noktanın her yanıt kodu test edilir:** başarılı yanıt, her hata kodu, giriş yokken 401, yanlış rolle 403.
- **Test, hikâyeyi adında taşır:** `DisplayName = "H4 AC2 · Kalan tutardan fazla ödeme 409 döner"` ve `Trait("Hikaye", "H4")`. Böylece hangi gereksinimin hangi testle doğrulandığı görünür.
- **Gövde üç bölümdür:** `// Verilen`, `// Ne zaman`, `// O zaman`; kabul ölçütüyle aynı sırada.
- **Gerçek veritabanı:** Entegrasyon testleri Docker'da geçici bir PostgreSQL ile çalışır (`KrorenApiFactory`). Testleri çalıştırırken Docker Desktop açık olmalı.
- **Kod ve testi aynı PR'da gelir.** Testsiz PR incelemeye gönderilmez.
- **Kırmızı testi susturmayın.** Başarısız bir testi silmek, atlamak (`Skip`) veya beklenen değeri çıktıya göre değiştirmek yasaktır; test yanlışsa nedenini PR'da açıklayın.
- **Testler her push ve PR'da GitHub Actions'ta otomatik çalışır.** Testleri kırmızı olan PR birleştirilmez.

```powershell
dotnet test backend/Kroren.slnx                          # hepsi
dotnet test backend/Kroren.slnx --filter "Hikaye=H4"     # tek bir hikâyenin testleri
```

## 8. Bitti tanımı

Bir görev şu durumda bitmiş sayılır:
- [ ] Kayıttaki "Bitti sayılır" maddelerinin hepsi sağlandı
- [ ] Karşılanan her kabul ölçütü ve her yanıt kodu için test var
- [ ] Bütün testler yerelde ve GitHub Actions'ta geçiyor
- [ ] En az bir ekip üyesi PR'ı inceledi ve onayladı
- [ ] PR `main`'e birleştirildi

## 9. Çakışma çıkarsa

- Çakışmayı GitHub'ın web düzenleyicisinde değil, kendi bilgisayarınızda `git merge origin/main` sonrasında çözün.
- Çakışan dosya başka bir iş koluna aitse kendiniz seçim yapmayın; dosyanın sahibiyle birlikte çözün.
- Göç çakışmasında: kendi göçünüzü kaldırın, `main`'i alın, göçü yeniden oluşturun.
- `package-lock.json` çakışmasında: `main`'deki hâlini alın ve `npm install` çalıştırın.
