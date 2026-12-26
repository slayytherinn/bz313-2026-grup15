# Kullanıcı kılavuzu

Bu kılavuz restoranda sistemi kullananlar içindir: müşteri, kasiyer, garson ve yönetici. Teknik bilgi gerektirmez. Kurulum için [Kurulum kılavuzu](KURULUM-KILAVUZU.md)'na bakın.

**İçindekiler:** [Bir siparişin yolculuğu](#bir-siparişin-yolculuğu) · [Müşteri](#müşteri) · [Kasiyer](#kasiyer) · [Garson](#garson) · [Yönetici](#yönetici) · [Sorun çıkarsa](#sorun-çıkarsa)

## Bir siparişin yolculuğu

1. Müşteri masadaki QR kodu okutur, ürünleri seçer ve siparişi gönderir.
2. Sipariş, sayfa yenilenmeden kasa ekranına düşer.
3. Kasiyer onaylar. Mutfakta fiş basılır, tutar masanın hesabına eklenir.
4. Müşteri telefonunda "Kasiyer onayladı" yazısını görür.
5. Hesap kasada ödenir. Kalan 0 olunca adisyon kendiliğinden kapanır.

İki sözcük sık geçiyor:
- **Sipariş:** Müşterinin tek seferde gönderdiği ürünler.
- **Adisyon:** Masanın hesabı. Bir adisyonda birden fazla sipariş olabilir.

**Onaylanmayan sipariş hesaba girmez ve mutfağa gitmez.**

---

## Müşteri

![Müşteri ekranı: menü, malzeme çıkarma, sepet ve sipariş durumu](kilavuz-gorselleri/musteri.png)

1. **QR kodu okutun.** Menü tarayıcıda açılır; uygulama indirmek ya da üye olmak gerekmez.
2. **Dili seçin.** Üstteki **TR**, **EN** ve **中文** düğmeleriyle değiştirilir.
3. **Ürün ekleyin.** İstemediğiniz malzeme varsa önce "Çıkarmak istediğiniz malzemeler" altından işaretleyin, sonra **Sepete Ekle**'ye basın. "Tükendi" yazan ürün eklenemez.
4. **Sepeti kontrol edin.** Sepet sayfanın en altındadır. Adedi **−** ve **+** ile değiştirin, ürünü **Sil** ile çıkarın.
5. **Not yazın** (isteğe bağlı). Örneğin "Mantı acısız olsun." Not, kasada ve mutfak fişinde görünür.
6. **Siparişi Gönder**'e basın.

Sipariş numarası ve durumu sepetin altında görünür:

| Yazı | Anlamı |
|---|---|
| Onay bekleniyor | Kasiyer henüz bakmadı |
| Kasiyer onayladı | Sipariş mutfakta |
| Siparişiniz onaylanmadı | Kasiyer siparişi reddetti; görevliye sorun |
| Siparişiniz iptal edildi | Sipariş sonradan iptal edildi |

- Aynı masadan yeniden sipariş verebilirsiniz; hepsi aynı hesaba yazılır.
- Gönderilen siparişi yalnızca kasiyer değiştirebilir.
- Sayfayı yenilerseniz sipariş durumu ekrandan kaybolur, ama sipariş kasada durur. Yeniden göndermeyin.
- Hesap ödenince ya da 3 saat geçince oturum biter. Yeni sipariş için QR kodu tekrar okutun.
- Ödeme kasada yapılır; telefondan ödeme alınmaz.

---

## Kasiyer

### Giriş

Tarayıcıda personel giriş sayfasını açın, kullanıcı adınızı ve parolanızı yazıp **Giriş yap**'a basın. Oturum 12 saat açık kalır. İşiniz bitince **Çıkış yap**'a basın.

### Kasa ekranı

![Kasa ekranı: onay bekleyen sipariş ve masalar](kilavuz-gorselleri/kasa.png)

Solda onay bekleyen siparişler, sağda masalar vardır.

| Masanın görünümü | Anlamı |
|---|---|
| Boş | Açık hesap yok |
| Dolu, "Kalan 115,00 TL" | Açık hesap var; masaya basınca adisyon açılır |
| Onay bekleyen sipariş var | Önce soldaki siparişe bakın |
| Pasif | Masa kullanımda değil |

Üstteki **Çevrim içi** yazısı, siparişlerin anında düştüğünü gösterir. **Yeniden bağlanıyor** yazarsa birkaç saniye bekleyin; bağlantı gelince liste kendiliğinden yenilenir.

### Siparişe karar verme

| Düğme | Ne olur |
|---|---|
| **Onayla** | Fiş mutfağa gider, tutar hesaba eklenir |
| **Düzelt** | Adetleri değiştirirsiniz. Adedi 0 yapmak ürünü çıkarır. Bir neden yazmanız gerekir. |
| **Reddet** | Sipariş hesaba girmez, fiş basılmaz. Bir neden yazmanız gerekir. |

Siparişte o anda satılamayan bir ürün varsa onay geçmez ve ürünün adı yazılır. Ürünü **Düzelt** ile çıkarın ya da siparişi reddedin.

### Ödeme alma

Masaya basıp adisyonu açın.

![Adisyon ekranı: ürünler, ödeme alma ve ödemeler](kilavuz-gorselleri/adisyon.png)

> Ödeme almadan önce masanın bekleyen siparişi olup olmadığına bakın. Varsa önce onaylayın ya da reddedin.

**Tutar girerek** (örneğin 215 TL'lik hesabın 100 TL'si nakit):
1. **Tutar girerek**'i, sonra **Nakit** ya da **Kart**'ı seçin.
2. Tutarı yazın. Hepsi ödenecekse **Kalanın tamamı**'na basın.
3. **Ödemeyi kaydet**'e basın. Kalan tutar hemen güncellenir.

**Ürün seçerek** (herkes kendi yediğini ödeyecekse):
1. **Ürün seçerek**'i seçin.
2. **+** ile ödenecek adetleri belirleyin. Tutarı sistem hesaplar.
3. **Ödemeyi kaydet**'e basın.

- Kart ödemesini POS cihazından ayrıca çekin; sistem POS'a bağlı değildir.
- Bağlantı koparsa önce **Ödemeler** listesine bakın. Ödeme listede yoksa aynı düğmeye yeniden basın; ödeme iki kez kaydedilmez.
- Kalan 0 olunca adisyon kapanır ve masa boşalır.

### Onaylanmış siparişi düzeltme ya da iptal etme

Adisyonda **Siparişleri düzelt** bölümünü kullanın:
- **Düzelt:** Adetleri değiştirir. Mutfağa "DÜZELTME" fişi gider.
- **İptal et:** Siparişin tamamını iptal eder. Mutfağa "İPTAL" fişi gider.

İkisinde de neden yazılır ve işlem adınızla kaydedilir. Yeni toplam, ödenmiş tutarın altına düşecekse sistem izin vermez; önce ödeme iptal edilmelidir.

### Ödemeyi düzeltme ya da iptal etme

Adisyondaki **Ödemeler** bölümünde, yanlış girilen ödemenin altındaki düğmeleri kullanın:

| Durum | Düğme |
|---|---|
| Nakit yerine kart girildi ya da ödeme ikiye bölünecek | **Ödemeyi düzelt** |
| Ödeme hiç alınmamalıydı | **Ödemeyi iptal et** |

İkisi de **yöneticinin 4 rakamlı onay PIN'ini** ister. Yalnızca ödemenin alındığı iş günü içinde yapılabilir. İptal edilen ödeme silinmez, üstü çizili olarak listede kalır.

### Masa aktarma

Müşteri masa değiştirirse adisyonda **Başka masaya aktar**'a basın. **Bütün ürünler** ya da **Seçilen ürünler**'i ve hedef masayı seçip **Aktar**'a basın. Mutfağa masa değişikliği fişi gider.

Ödeme alınmış ya da onay bekleyen siparişi olan adisyon aktarılamaz.

### Fiş basılamazsa

Kasa ekranında "Fiş basılamadı, yazıcıyı kontrol edin" uyarısı çıkar. Yazıcının açık olduğuna, kağıdına ve kablosuna bakın, sonra **Yeniden bas**'a basın.

### Geçmiş siparişler

Kasa ekranındaki **Geçmiş siparişler** bağlantısından iş gününü ve isterseniz masa numarasını seçip **Göster**'e basın.

> **İş günü** gece yarısında değil, **05.00'te** değişir. Gece 01.30'da alınan ödeme bir önceki günün raporuna yazılır.

---

## Garson

Kendi hesabınızla girince kasa ekranını görürsünüz: bekleyen siparişler, masalar ve adisyonlar. Onaylama, düzeltme, ödeme alma ve aktarma yalnızca kasiyer ve yöneticide açıktır.

---

## Yönetici

Girişten sonra **Yönetim** sayfası açılır. Soldaki menüden bölümler arasında geçersiniz. **Kasa ve salon** ile kasa ekranına geçip kasiyerin yaptığı her işi yapabilirsiniz; ödeme iptalinde sizden PIN istenmez.

### Kategoriler

Menüdeki başlıklardır (Çorbalar, İçecekler gibi). **Yeni kategori** ile ekleyin. **Sıra** alanındaki küçük numara menüde üstte görünür. Türkçe ad zorunludur; İngilizce ya da Çince adı boş bırakırsanız müşteriye Türkçesi gösterilir. İçinde ürün olmayan kategori müşteri menüsünde görünmez.

### Ürünler

![Ürünler ekranı](kilavuz-gorselleri/urunler.png)

| Yapmak istediğiniz | Nasıl |
|---|---|
| Yeni ürün | **Ürün ekle** → ad, kategori ve fiyat → **Kaydet** |
| Fiyat değiştirme | **Düzenle**. Yeni fiyat yalnızca sonraki siparişlere uygulanır, açık hesaplar değişmez. |
| Malzemesi bitti | **Tükendi işaretle**. Ürün menüde görünür ama sipariş edilemez. Gelince işareti kaldırın. |
| Artık satılmayacak | **Menüden kaldır**. Ürün silinmez, geçmiş hesaplar bozulmaz. |
| Müşteri malzeme çıkarabilsin | **Malzemeler** → malzemeyi ekleyin → **Çıkarılabilir**'i işaretleyin |
| Fotoğraf | **Görsel** → en fazla 2 MB JPEG ya da PNG seçin → **Yükle**. Yüklenen fotoğraf kaldırılamaz, yenisi yüklenerek değiştirilir. |
| Menünün en üstünde göster | **Düzenle** → **Öne çıkar** |
| Kampanyalı menü | **Ürün ekle** → **Paket menü** → 2–10 ürünün adedini girin. Önce "Kampanyalı Menüler" adlı bir kategori olmalı. |

### Masalar ve QR

![Masanın QR kodu](kilavuz-gorselleri/masa-qr.png)

- **Masa ekle** ile yeni masa açın, sonra **QR kodu** → **Yazdır** ile kodu basıp masaya koyun.
- Bir QR kodun fotoğrafı dışarıda kötüye kullanılıyorsa **QR'ı yenile**'ye basın. Eski kod hemen geçersiz olur; yenisini yazdırıp masaya koyun. Açık hesap etkilenmez.
- Kullanılmayan masayı **Pasifleştir** ile kapatın. Açık hesabı olan masa pasifleştirilemez.

### Personel ve onay PIN'i

![Personel ekranı](kilavuz-gorselleri/personel.png)

- **Personel ekle:** Kullanıcı adı, ad soyad, rol ve en az 8 karakterlik bir parola girin. Herkesin kendi hesabı olsun; işlemler hesap adıyla kaydedilir.
- **İşten ayrılan:** **Hesabı kapat**. Hesap silinmez, ama yeniden giriş yapamaz. O sırada açık bir oturumu varsa en geç 12 saat içinde sona erer; bilgisayardan çıkış yapıldığını kontrol edin.
- **Parolasını unutan:** **Düzenle** → yeni parola yazın.
- **Onay PIN'im:** Kasiyerin ödeme iptali ve düzeltmesi için istediği 4 rakam. PIN'i kasiyere söylemek yerine ekrana kendiniz yazın.

### Gün sonu raporu

![Gün sonu raporu](kilavuz-gorselleri/rapor.png)

**Raporlar** bölümünde bir iş gününün nakit, kart ve toplam satışını, sipariş sayılarını ve ürün satışlarını görürsünüz. Kart toplamını POS cihazının gün sonu çıktısıyla, nakit toplamını kasadaki parayla karşılaştırın. Bu rapor Z raporunun yerine geçmez.

**Günü kapat** raporu o anki hâliyle kaydeder. **Geri alınamaz.** Kapatmadan önce:
1. Doğru günü seçtiğinizden emin olun.
2. Bütün masaların hesabını kapatın ve onay bekleyen sipariş bırakmayın. Açık hesap ya da bekleyen sipariş varken sistem bugünü kapatmaz.

Restoran kapanınca 05.00'i beklemeden kapatabilirsiniz. Bugünü kapattıysanız saat 05.00'e kadar masalardan yeni sipariş alınmaz ve o günün ödemeleri değiştirilemez. Kapatmayı unuttuğunuz geçmiş bir günü, tarihini seçerek sonradan kapatabilirsiniz.

Kapatılan günün raporunda "Bu gün kapatıldı" yazısı, saat ve kapatan kişi görünür.

### İptaller

**Raporlar** → **İptaller**, seçilen günde iptal edilen sipariş ve ödemeleri tutarı, nedeni ve iptal eden kişiyle gösterir. Düzeltilen ödemeler ayrı toplanır, çünkü yerlerine yenisi girilmiştir.

---

## Sorun çıkarsa

| Ne görüyorsunuz? | Ne yapmalı? |
|---|---|
| Müşteri: "Masa bulunamadı." | QR kod eski ya da masa pasif. Masaya güncel QR kodu yazdırıp koyun. |
| Müşteri: "Masa oturumunuz sona erdi." | QR kod tekrar okutulur. |
| Müşteri: "Restoran şu anda sipariş almıyor." | O iş günü kapatılmış; saat 05.00'ten sonra açılır. |
| Kasa: "Yeniden bağlanıyor" yazısı geçmiyor | İnternet ya da ağ bağlantısına bakın, sayfayı yenileyin. |
| Kasa: "Kullanıcı adı veya parola hatalı" | Büyük-küçük harfe dikkat edin. Olmazsa yönetici yeni parola versin. |
| Kasa: "Yapılmadı: toplam, ödenen tutarın altına düşer." | Önce ödemeyi iptal edin, sonra siparişi düzeltin. |
| Kasa: "Ödeme yalnızca kaydedildiği iş günü içinde değiştirilebilir." | Ödeme önceki güne ait, sistemden değiştirilemez. Yöneticiye bildirin. |
| Rapor: "Gün kapatılamadı: açık adisyon ya da onay bekleyen sipariş var." | Kasa ekranında dolu masaların hesabını kapatın, bekleyen siparişleri onaylayın ya da reddedin. |
| "Bu sayfa gösterilemedi." | **Tekrar dene**'ye basın. Sürerse sistemi kuran kişiye haber verin. |
