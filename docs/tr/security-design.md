# Güvenlik tasarımı

[English](../security-design.md) | **Türkçe**

> **Durum:** İncelemeye açık taslak (format sürümü 1). Kriptografi (bölüm 3–5), kasa dosya formatı (bölüm 6), açma ve kaydetme (bölüm 7) ile parola üretici ve güç ölçer (bölüm 11) `Passman.Core` içinde; pano, ekran ve oturum korumaları (bölüm 9) masaüstü uygulamasında kodlandı. Henüz kodlanmayanlar: daha güçlü anahtar türetme ayarları ve "ölç" düğmesi (bölüm 3), kasanın ayarlarını yükseltme seçeneği ve Lab (bölüm 8), şifreli dışa aktarma dosyası (bölüm 10). Bu belgedeki değişiklikler de kod gibi pull request ile yapılır.

Bu belge Passman'ın gizli bilgilerinizi nasıl koruduğunu ve her kararın *neden* alındığını anlatır. Bir ders gibi yazıldı: kriptografi bilgisi olmadan okuyup bir parola yöneticisinin nasıl çalıştığını anlayabilmelisiniz.

Teknik terimlerin İngilizcelerini parantez içinde verdik, çünkü kaynakların ve kodun büyük çoğunluğu İngilizcedir.

## İçindekiler

1. [Genel resim](#1-genel-resim)
2. [Tehdit modeli](#2-tehdit-modeli)
3. [Ana paroladan anahtara](#3-ana-paroladan-anahtara)
4. [Bir yerine iki anahtar](#4-bir-yerine-iki-anahtar)
5. [Şifreleme: AES-256-GCM](#5-şifreleme-aes-256-gcm)
6. [Kasa dosya formatı](#6-kasa-dosya-formatı)
7. [Kasayı açmak ve kaydetmek](#7-kasayı-açmak-ve-kaydetmek)
8. [Değiştirilebilir algoritmalar ve Lab](#8-değiştirilebilir-algoritmalar-ve-lab)
9. [Bellekte, panoda ve ekranda gizli bilgiler](#9-bellekte-panoda-ve-ekranda-gizli-bilgiler)
10. [Neden ağ erişimi yok?](#10-neden-ağ-erişimi-yok)
11. [Parola üretmek ve değerlendirmek](#11-parola-üretmek-ve-değerlendirmek)
12. [Kriptografiyi test etmek](#12-kriptografiyi-test-etmek)
13. [Sözlük](#13-sözlük)
14. [Kaynaklar](#14-kaynaklar)

---

## 1. Genel resim

Passman tüm gizli bilgilerinizi bilgisayarınızdaki **tek bir dosyada** tutar. Bu dosyaya *kasa* (vault) diyoruz. Kasa şifrelidir. Okumak için **ana parolanız** (master password) gerekir ve Passman bu parolayı hiçbir yerde saklamaz.

```
ana parola ──KDF──▶ anahtar şifreleme anahtarı (KEK)
                               │ açar
                               ▼
                       kasa anahtarı (rastgele)
                               │ çözer
                               ▼
          projeleriniz, parolalarınız, API anahtarlarınız ve notlarınız
```

Bu belgedeki her şey bu resmin bir ayrıntısıdır.

## 2. Tehdit modeli

*Tehdit modeli* iki soruyu dürüstçe yanıtlar: kime karşı savunuyoruz ve onlar neler yapabilir? Neyi **yapamadığını** söylemeyen bir güvenlik aracı sahte bir güven duygusu verir.

### Passman neye karşı korur?

| Tehdit | Nasıl |
|---|---|
| Biri kasa dosyanızı kopyalar (çalınan dizüstü, kaybolan yedek disk, bulut klasörü sızıntısı) | Dosya AES-256-GCM ile şifrelidir. Ana parola olmadan rastgele baytlardan ibarettir. |
| Biri çalınan dosyayla ana parolanızı çevrimdışı tahmin etmeye çalışır | Her tahmin bilerek yavaş ve çok bellek isteyen bir fonksiyondan (Argon2id) geçmek zorundadır. Bu, milyarlarca parolayı denemeyi pratikte imkânsız kılar, **ana parola güçlüyse**. |
| Biri dosyayı değiştirir (bozmak veya veri yerleştirmek için) | AES-GCM, şifrelenmemiş başlık dahil herhangi bir bayttaki değişikliği fark eder. Değiştirilmiş dosya açılmaz. |
| Aynı bilgisayardaki başka bir kullanıcı hesabı dosyayı okur | Kasa dosyası yalnızca sahibinin okuyabileceği izinlerle oluşturulur (Linux ve macOS'ta `0600`, Windows'ta kullanıcının profil klasörü). |
| Bir gizli bilgi ağ üzerinden sızar | Passman'da hiç ağ kodu yoktur ([bölüm 10](#10-neden-ağ-erişimi-yok)). |
| Biri daha sonra kilidi açık bilgisayarınıza oturur | Passman belirli bir süre işlem yapılmazsa kendini kilitler (Windows'ta bilgisayar kilitlendiğinde ya da uykuya geçtiğinde de) ve kopyalamadan sonra panoyu temizler. |

### Passman neye karşı koruyamaz?

| Tehdit | Neden |
|---|---|
| Kasa açıkken sizin kullanıcınızla çalışan kötü amaçlı yazılım (tuş kaydedici, ekran görüntüsü alan, belleği okuyan programlar) | Aynı hesabı zaten kontrol eden bir saldırgana karşı yazılım savunma yapamaz. Sisteminizi güncel tutun, güvenmediğiniz programları çalıştırmayın. |
| Zayıf bir ana parola | Hiçbir algoritma `123456`'yı kurtaramaz. Yavaş anahtar türetme zaman kazandırır; tahmin edilebilir bir parolayı güvenli hale getiremez. |
| Unutulan ana parola | **Kurtarma yoktur.** Bilerek arka kapı bırakılmadı: sizin için bir arka kapı, saldırgan için de bir arka kapıdır. |
| Birinin sizi kasayı açmaya zorlaması | Yazılımın kapsamı dışında. |
| İşletim sisteminin pano geçmişi ve pano eşitleme araçları | Passman kendi kopyasını temizler ve pano geçmişinin (Windows'ta Win+V) ve pano yöneticilerinin onu atlaması için işaretler, ancak bu işarete uymayan bir araç kendi kopyasını tutabilir. Bkz. [bölüm 9](#9-bellekte-panoda-ve-ekranda-gizli-bilgiler). |
| Başka bir yere yapıştırdığınız bilgiler | Parola başka bir programa girdikten sonra sorumluluk o programdadır. |

## 3. Ana paroladan anahtara

AES tam olarak 256 bitlik, rastgele görünen bir anahtar ister. Ana parolanız ne rastgeledir ne de 256 bittir. **Anahtar türetme fonksiyonu** (key derivation function, KDF) birini diğerine dönüştürür.

İyi bir parola KDF'si **bilerek pahalıdır**. Bilgisayarınız onu kasayı açarken bir kez çalıştırır (yaklaşık yarım saniye). Saldırgan ise onu *her tahmin için* bir kez çalıştırmak zorundadır. Yarım saniyeyi milyarlarca tahminle çarpınca saldırı pratikte imkânsız hale gelir.

### Tuz (salt)

Passman anahtarı türetmeden önce **tuz** denen 16 rastgele bayt üretir ve bunu şifrelenmeden kasa başlığına yazar. Tuz gizli değildir. Görevi her kasayı benzersiz kılmaktır: saldırgan "parola → anahtar" tablosunu bir kez hesaplayıp herkese karşı kullanamaz, çünkü her tuz için ayrı bir tablo gerekir.

### Parola metninden baytlara

KDF metinle değil, baytlarla çalışır. Aynı parola farklı bayt dizileriyle saklanabilir: `ü` tek bir kod noktası (U+00FC) ya da `u` ve ardından gelen birleştirici iki nokta (U+0075 U+0308) olabilir. Bazı sistemler, özellikle macOS, ikinci biçimi üretir. Passman baytları yazıldığı gibi kullansaydı, Windows'ta oluşturulan bir kasa macOS'ta doğru parolayı reddedebilirdi.

Bu yüzden Passman türetmeden önce ana parolayı her zaman **Unicode Normalleştirme Biçimi C'ye (NFC)** çevirir, ardından **UTF-8** olarak kodlar. Bu kural kasa format sürümü 1'in parçasıdır ve bu sürüm için asla değişmez. Geçerli Unicode olmayan bir parola (örneğin eşi olmayan bir surrogate) sessizce değiştirilmez, reddedilir.

### Argon2id (varsayılan)

Argon2, 2015'te Parola Özetleme Yarışması'nı (Password Hashing Competition) kazandı ve RFC 9106 ile standartlaştırıldı. En önemli özelliği **bellek-zor** (memory-hard) olmasıdır: her tahmin büyük bir bellek bloğu ister (biz 64 MiB kullanıyoruz). Saldırganlar GPU'ları ve özel çipleri sever, çünkü binlerce ucuz tahmini paralel çalıştırabilirler. Ama bu binlerce tahminin her birine ucuza 64 MiB hızlı bellek veremezler. Argon2**id**, hem GPU saldırılarına hem de yan kanal saldırılarına dayanıklı olan çeşittir.

Varsayılan parametreler (RFC 9106'nın ikinci önerilen seçeneği):

| Parametre | Değer | Anlamı |
|---|---|---|
| Bellek | 64 MiB (65.536 KiB) | Her türetmede kullanılan bellek |
| İterasyon | 3 | Bu bellek üzerinden geçiş sayısı |
| Paralellik | 4 | Paralel hesaplanan şerit sayısı |
| Tuz | 16 rastgele bayt | Her kasa ve her ana parola değişikliğinde yenilenir |
| Çıktı | 32 bayt | Anahtar şifreleme anahtarı (KEK) |

Yeni kasalar her zaman bu varsayılanları kullanır; uygulamada bunları değiştiren bir ayar henüz yoktur. Ayarlar'da daha güçlü seçenekler ve kasanın sizin bilgisayarınızda ne kadar sürede açıldığını gösteren bir "ölç" düğmesi planlanıyor. Passman, OWASP'ın alt sınırının (19 MiB, 2 iterasyon, paralellik 1) altındaki parametrelerle kasa oluşturmayı reddeder.

**.NET notu:** .NET'te hazır bir Argon2 yoktur. Passman, tamamen C# ile yazılmış (yerel kod içermeyen) `Konscious.Security.Cryptography.Argon2` NuGet paketini kullanır. Kabul edilmeden önce bu uygulamanın resmi RFC 9106 test vektörünü birebir üretmesi gerekir ([bölüm 12](#12-kriptografiyi-test-etmek)). 1.3.1 sürümü 13.12.2026'da RFC 9106 Argon2id vektörüyle denendi ve birebir eşleşti; test paketindeki bilinen cevaplı (known-answer) bir test bunu kalıcı olarak denetler.

### PBKDF2-HMAC-SHA256 (yerleşik alternatif)

PBKDF2 daha eskidir (RFC 8018) ve bellek-zor **değildir**: yalnızca HMAC-SHA256'yı çok sayıda tekrarlar. GPU'lar onu verimli çalıştırır, bu yüzden işe yaraması için çok yüksek iterasyon sayısı gerekir. Passman onu destekler, çünkü .NET'in içinde hazır gelir (`Rfc2898DeriveBytes.Pbkdf2`), bağımlılık gerektirmez ve Argon2id ile karşılaştırma yapmak için iyi bir ders malzemesidir.

| Parametre | Değer |
|---|---|
| İterasyon | 600.000 (OWASP'ın PBKDF2-HMAC-SHA256 önerisi) |
| Tuz | 16 rastgele bayt |
| Çıktı | 32 bayt |

Passman, 600.000'den az PBKDF2 iterasyonuyla kasa oluşturmayı reddeder.

### Kötü niyetli dosyalara karşı koruma

Biri size, bilgisayarınızı kilitlemek için saçma parametrelerle (örneğin 1 TiB bellek) hazırlanmış bir kasa dosyası gönderebilir. Passman herhangi bir türetme yapmadan önce parametreleri üst sınırlarla karşılaştırır (Argon2id: en fazla 1 GiB bellek, 10 iterasyon, 16 paralellik; PBKDF2: en fazla 10.000.000 iterasyon) ve bunların dışındaki dosyaları reddeder. Sınırlar bilerek dar tutulmuştur: parametreler parola doğrulanmadan önce okunur, dolayısıyla sınırın izin verdiği her şeyi hazırlanmış bir dosya da dayatabilir. Bu sınırlarda en kötü durum (1 GiB, 10 iterasyon, tek şerit) güncel bir masaüstü bilgisayarda yaklaşık 10 saniye, yavaş bir dizüstünde bir dakikadan az sürer ve gereken bellek sıradan bir bilgisayara sığar; yine de varsayılanların yaklaşık 16 katı güçlü ayarlara yer kalır. Sıfır iterasyon, sıfır şerit (lane) ya da RFC 9106'nın gerektirdiği şerit başına 8 KiB'tan az Argon2id belleği gibi anlamsız değerleri de reddeder.

Yukarıdaki alt sınırlar yalnızca kasa **oluşturulurken** veya ana parola değiştirilirken uygulanır. Bu sınırların altında kalan mevcut bir kasa, bu bölümdeki sınırlar içinde olduğu sürece açılır: sonraki bir sürüm alt sınırları yükseltirse, eski kasaların yükseltilebilmesi için açılmaya devam etmesi gerekir.

## 4. Bir yerine iki anahtar

Passman verilerinizi doğrudan parolanızdan türetilen anahtarla şifrelemez. Bunun yerine:

1. Kasa oluşturulurken Passman `RandomNumberGenerator` ile rastgele 256 bitlik bir **kasa anahtarı** üretir.
2. Verileriniz **kasa anahtarıyla** şifrelenir.
3. Kasa anahtarının kendisi, ana parolanızdan türetilen **anahtar şifreleme anahtarıyla** (key-encryption key, KEK) şifrelenir ("sarılır", wrap) ve dosyaya yazılır.

Bu ek adım neden var?

- **Ana parolayı değiştirmek ucuz ve güvenlidir.** Yalnızca 32 baytlık kasa anahtarı yeni KEK ile yeniden sarılır.
- **Kasa anahtarı gerçekten rastgeledir.** İnsanın seçtiği bir parolanın zayıflığını taşımaz.
- **Geleceğe hazırlar:** örneğin aynı kasa anahtarını saran ikinci bir açma yöntemi (donanım anahtarı gibi) eklenebilir.

Ana parolayı değiştirdiğinizde Passman ayrıca **yeni bir kasa anahtarı** üretir ve verileri yeniden şifreler. Kasa küçük olduğu için bunun maliyeti neredeyse sıfırdır. Böylece dosyanın eski bir kopyası ve eski parola, sonradan yazılan hiçbir şeyi çözemez.

Ana parolayı değiştirirken kasa zaten açık olsa bile **mevcut** parola yeniden sorulur; böylece kilidi açık bırakılmış bir bilgisayarın başına geçen biri sizi kasanızın dışında bırakamaz. Değişiklikten sonra Passman `vault.passman.bak` yedeğini siler ([bölüm 7](#7-kasayı-açmak-ve-kaydetmek)), çünkü o yedek eski parolayla hâlâ açılır: parola sızdığı için değiştirildiyse bu yedek her şeyi açığa çıkarırdı. Bir dosyayı silmek baytlarını diskten kazımaz; daha önce aldığınız kopyalar da bundan etkilenmez.

## 5. Şifreleme: AES-256-GCM

AES, dünyada en yaygın kullanılan ve en çok incelenen blok şifredir. **GCM** (Galois/Counter Mode) onu *kimlik doğrulamalı şifrelemeye* (authenticated encryption) dönüştürür. Şunları üretir:

- **şifreli metin** (ciphertext): verileriniz, okunamaz halde
- 16 baytlık bir **etiket** (tag): şifreli metnin *ve* korumak istediğimiz ek verilerin (associated data, AAD) kriptografik sağlama toplamı

Şifre çözülürken önce etiket kontrol edilir. Şifreli metinde veya ek veride tek bir bit değiştiyse ya da anahtar yanlışsa çözme başarısız olur ve **hiçbir açık metin döndürülmez**. Passman bu yüzden şifrelenmemiş başlığın tamamını ek veri olarak kullanır: kimse KDF parametrelerinizi sessizce zayıflatamaz veya tuzu değiştiremez.

.NET bunu `System.Security.Cryptography.AesGcm` ile sunar; arkasında işletim sisteminin denetlenmiş kriptografi kütüphanesi vardır.

### Nonce kuralı

Her AES-GCM şifrelemesi 12 baytlık bir **nonce** ("number used once", bir kez kullanılan sayı) ister. Asla çiğnenmemesi gereken tek kural: **aynı anahtarla aynı nonce'u asla iki kez kullanma.** Bu kural çiğnenirse iki açık metnin XOR'u açığa çıkabilir ve saldırgan sahte etiket üretebilir.

Passman'ın yaklaşımı:

- Her şifrelemede (her anahtar sarmada ve her kayıtta) `RandomNumberGenerator` ile **yeni ve rastgele 12 baytlık nonce**.
- Bir kasa anahtarı, rastgele nonce'lar için güvenli sınırdan çok daha az kullanılır (NIST SP 800-38D anahtar başına 2³² şifrelemeye izin verir; günde 100 kez kaydedilen bir kasanın bu sınıra yaklaşması 100.000 yıldan uzun sürer).
- Kasa anahtarı ana parola her değiştiğinde yenilenir ve sayaç sıfırlanır.

## 6. Kasa dosya formatı

Dosyaların uzantısı genellikle `.passman` olur. Tüm tam sayılar **little-endian**'dır. Format sürümü 1:

| Konum (offset) | Boyut (bayt) | Alan | Notlar |
|---|---|---|---|
| 0 | 4 | Sihirli sayı (magic) | ASCII `PSMV`; dosyanın bir Passman kasası olduğunu gösterir |
| 4 | 2 | Format sürümü | `1` |
| 6 | 2 | Bayraklar | `0`; ileride kullanmak için ayrıldı |
| 8 | 1 | Şifre kimliği | `1` = AES-256-GCM |
| 9 | 1 | KDF kimliği | `1` = Argon2id, `2` = PBKDF2-HMAC-SHA256 |
| 10 | 2 | KDF parametre uzunluğu *P* | Sonraki alanın uzunluğu |
| 12 | *P* | KDF parametreleri | Argon2id: bellek KiB (u32), iterasyon (u32), paralellik (u32) = 12 bayt. PBKDF2: iterasyon (u32) = 4 bayt |
| 12+*P* | 1 | Tuz uzunluğu *S* | `16` |
| 13+*P* | *S* | Tuz | Rastgele |
| *H* = 13+*P*+*S* | 12 | Anahtar sarma nonce'u | Rastgele |
| *H*+12 | 48 | Sarılmış kasa anahtarı | 32 bayt şifreli metin + 16 bayt etiket |
| *H*+60 | 12 | Yük (payload) nonce'u | Rastgele, her kayıtta yeni |
| *H*+72 | 4 | Yük uzunluğu *N* | Şifreli yükün etiket hariç uzunluğu |
| *H*+76 | *N* | Şifreli yük | Kasanın şifrelenmiş içeriği |
| *H*+76+*N* | 16 | Yük etiketi | |

Ek veri (her etiketin ayrıca koruduğu baytlar):

- **Anahtar sarma:** 0. konumdan tuzun sonuna kadar tüm baytlar (0 ile *H*−1 arası).
- **Yük:** 0. konumdan yük uzunluğu alanının sonuna kadar tüm baytlar (0 ile *H*+75 arası).

Böylece dosyadaki şifrelenmemiş her bayt en az bir etiketle korunur.

Okuyucu şunları reddetmelidir: 256 MiB'tan büyük bir dosya (dosya belleğe okunmadan önce denetlenir; Passman böyle bir dosyayı yazmayı da reddeder), bilinmeyen sihirli sayı, bilmediği bir format sürümü, sıfır olmayan bayraklar, bilinmeyen şifre veya KDF kimliği, [bölüm 3](#kötü-niyetli-dosyalara-karşı-koruma)'teki sınırların dışındaki parametreler, 16'dan farklı bir tuz uzunluğu, 4 KiB'ın pozitif bir katı olmayan yük uzunluğu *N*, dosyanın sonunu aşan her uzunluk ve yük etiketinden sonra gelen fazladan baytlar. Bu denetimler herhangi bir anahtar türetilmeden önce yapılır; uzunluklar, onlar için bellek ayrılmadan önce gerçek dosya boyutuyla karşılaştırılır.

### Yük (payload)

Şifrelemeden önce yük, `System.Text.Json` ile kaynak üretimi (source generation, yansıma olmadan) kullanılarak üretilen UTF-8 JSON'dur. Kendi `schemaVersion` alanı vardır; böylece veri modeli ikili formattan bağımsız olarak gelişebilir:

```json
{
  "schemaVersion": 1,
  "createdUtc": "2026-12-13T16:00:00Z",
  "settings": { "autoLockMinutes": 5, "clipboardClearSeconds": 30 },
  "projects": [
    {
      "id": "0b8e…",
      "name": "my-web-app",
      "description": "Production and staging secrets",
      "entries": [
        {
          "id": "51f2…",
          "kind": "login",
          "title": "Database (production)",
          "username": "app_user",
          "secret": "…",
          "url": "postgres://db.example.internal",
          "notes": "",
          "fields": [ { "name": "Port", "value": "5432", "isSecret": false } ],
          "createdUtc": "…",
          "modifiedUtc": "…"
        }
      ]
    }
  ]
}
```

Şema sürümü 1'deki kayıt türleri: `login` (giriş bilgisi), `apiKey` (API anahtarı), `note` (not). Diğer her şey özel alanlarla (fields) tutulur.

Şema sürümü 1'in kuralları:

- Özellik adları camelCase'tir; kimlikler GUID metinleri, tarihler UTC'de, `Z` sonekiyle ISO 8601 (`2026-12-13T16:00:00Z`) biçimindedir (saat farkı içeren ya da saat dilimi olmayan tarih reddedilir); kayıt türleri yukarıdaki adlarla yazılır. Tür adı yerine sayı reddedilir, çünkü sayılar koddaki enum sırasına bağlıdır.
- JSON yapısındaki her değişiklik `schemaVersion`'ı artırır. Okuyucu yükte her şeyden önce `schemaVersion`'a bakar: kendisininkinden yeni bir sürümü (uygulama kasanın daha yeni bir Passman ile oluşturulduğunu söyler) ve `schemaVersion` içermeyen bir yükü reddeder.
- Okuyucu **bilinmeyen özellikleri** reddeder. Aksi hâlde eski bir Passman, yenisinin yazdığı bir kasayı açar ve bir sonraki kayıtta tanımadığı alanları sessizce silerdi.
- Okuyucu, aynı nesnede iki kez geçen bir özelliği reddeder; böylece hangi değerin geçerli olduğu hiçbir zaman belirsiz kalmaz.
- Okuyucu, değer gereken yerde `null`'ı ve eksik zorunlu değerleri de reddeder (`createdUtc`; projenin `id` ve `name` alanları; kaydın `id`, `kind`, `title`, `createdUtc` ve `modifiedUtc` alanları; özel alanın `name` alanı). Diğer özellikler yazılmayabilir; o zaman varsayılan değerlerini alırlar (boş metin, boş liste, varsayılan ayarlar).
- `settings.autoLockMinutes` 1 ile 60, `settings.clipboardClearSeconds` 5 ile 300 arasında olmalıdır. Aralık dışındaki bir değer reddedilmez, çünkü tek bir ayar yüzünden gizli bilgilerinize erişiminiz kesilmemelidir: uygulama onun yerine varsayılanı (5 dakika, 30 saniye) kullanır. Ayarlar ekranı yalnızca aralık içindeki değerleri yazar.
- JSON, işi bitince sıfırlanan pinned tamponlara yazılır ([bölüm 9](#9-bellekte-panoda-ve-ekranda-gizli-bilgiler)).

JSON şifrelenmeden önce sıfır baytlarla bir sonraki 4 KiB katına kadar (en az bir 4 KiB'lık blok) doldurulur (padding). Böylece dosya boyutu yalnızca kabaca ne kadar veri sakladığınızı gösterir. Şifre çözüldükten sonra dolgu, sondaki sıfır baytlar atılarak kaldırılır; JSON metni hiçbir zaman sıfır baytla bitmediği için bu belirsizlik yaratmaz. Yük sıkıştırılmaz: gizli bilgileri şifrelemeden önce sıkıştırmak onlar hakkında bilgi sızdırabilir.

## 7. Kasayı açmak ve kaydetmek

### Açmak

1. 256 MiB'tan büyük bir dosyayı okumadan reddet. Başlığı oku ve doğrula (sihirli sayı, sürüm, kimlikler, sınırlar).
2. Ana parola ve tuzdan, kayıtlı KDF ve parametrelerle KEK'i türet.
3. Kasa anahtarını AES-GCM ile aç. **Etiket kontrolü başarısız olursa ya parola yanlıştır ya da dosya değiştirilmiştir.** Passman ikisi için de tek bir mesaj gösterir ("Ana parola yanlış veya dosya hasarlı"), çünkü aradaki farkı gerçekten bilemez. Ardından KEK'i sıfırlar.
4. Yükü kasa anahtarıyla çöz, dolguyu kaldır ve JSON'u ayrıştır. Yükün etiket kontrolü başarısız olursa 3. adımdaki mesajın aynısı gösterilir.
5. KEK'i sıfırla. Kasa anahtarını yalnızca kasa açık olduğu sürece bellekte tut.
6. Kaydederken başkalarının yaptığı değişiklikleri fark edebilmek için dosya baytlarının SHA-256 özetini aklında tut (aşağıya bakın).

### Kaydetmek

1. JSON'u üret, doldur ve kasa anahtarı ile **yeni** bir yük nonce'u kullanarak şifrele.
2. Yeni dosyanın tamamını **aynı klasördeki** geçici bir dosyaya yaz (örneğin `vault.passman.tmp`). Linux ve macOS'ta bu dosya `0600` izniyle oluşturulur (`FileStreamOptions.UnixCreateMode`), böylece bir an bile başkaları tarafından okunamaz. Bir çökmeden kalmış `.tmp` dosyası önce silinir.
3. Diske yazıldığından emin ol (`FileStream.Flush(flushToDisk: true)`).
4. Kasa dosyasını yeniden oku ve SHA-256 özetini, bu oturumun dosyayı açtığında ya da en son kaydettiğinde aklında tuttuğu özetle karşılaştır. Farklıysa ya da dosya yoksa **kaydı reddet** (`VaultChangedOnDiskException`): bu arada kasayı başka biri değiştirmiştir (aşağıya bakın).
5. Önceki sürümü `vault.passman.bak` olarak sakla, sonra geçici dosyayı tek adımda asıl dosyanın yerine taşı (`File.Replace` / üzerine yazmalı `File.Move`).
6. Linux ve macOS'ta **klasörü** de diske yazdır (klasör üzerinde `fsync`). Bir dosyayı yeniden adlandırmak dosyayı değil klasörü değiştirir; bu adım olmazsa kayıttan hemen sonraki bir elektrik kesintisi eski kasayı geri getirebilir. Hiçbir şey bozulmaz ama son kayıt kaybolur. .NET bu iş için bir klasörü açamadığından Passman C kütüphanesinin `open`, `fsync` ve `close` fonksiyonlarını doğrudan çağırır; bu, Passman'daki tek doğrudan sistem çağrısıdır. Windows'ta böyle bir adıma gerek yoktur (NTFS üst verisini günlükler).
7. Linux ve macOS'ta, bir şey değiştirmiş olabileceğine karşı dosya iznini yeniden `0600` yap (`File.SetUnixFileMode`).
8. Az önce yazılan baytların SHA-256 özetini aklında tut.

6. ve 7. adımlar elden geldiğince yapılır: yeni dosya yerine geçtiği anda kayıt başarılı olmuştur, bu yüzden bu adımlardaki bir hata yok sayılır. Bazı dosya sistemlerinde (örneğin USB bellekteki FAT) Unix izinleri yoktur ya da klasör diske yazdırılamaz.

Kaydetmek KDF'i çalıştırmaz: başlık ve sarılmış kasa anahtarı aynı kalır, yalnızca yük nonce'u ve şifreli metin değişir. Herhangi bir adım başarısız olursa geçici dosya silinir ve diskteki kasa değişmez.

**4. adım neden var?** Aynı kasa iki yerde açıksa (Passman'ın iki kopyası ya da dosyayı değiştiren Dropbox gibi bir eşitleme aracı), aksi halde son kaydeden kazanır ve diğerinin değişikliklerini sessizce siler. Reddedilen bir kayıt görünür, kaybolan bir değişiklik görünmez. Hiçbir şey kendiliğinden birleştirilmez: reddedilen oturum kaydedilmemiş değişikliklerini bellekte tutar, ne yapılacağına kullanıcı karar verir.

- Karşılaştırılan, dosyanın değiştirilme zamanı değil içeriğidir. Zaman damgaları kaba olabilir (FAT'te 2 saniye) ya da eşitleme araçlarınca kopyalanabilir; oysa her kayıt yeni ve rastgele bir nonce yazar, dolayısıyla iki kayıt asla aynı baytları üretmez.
- Açıkça söylenmesi gereken bir sınır: kontrol etmek ve yerine koymak tek değil iki adımdır. Aynı birkaç milisaniye içinde yapılan iki kayıttan biri yine kaybolabilir. Bir kilit dosyası bu boşluğu kapatırdı, ama bir çökmeden geride kalan kilit kasanın açılmasını engellerdi; bu yüzden Passman kilit dosyası kullanmaz. Önceki sürüm yine `.bak` olarak saklanır.

### Farklı adla kaydetmek

Reddedilen bir kayıttan sonra kullanıcı değişikliklerini **Farklı kaydet** ile koruyabilir: kasa yeni bir dosyaya yazılır, başkasının kaydettiği sürüm eski dosyada olduğu gibi kalır. İkisi de eksiksiz birer kasadır; hiçbir şey kaybolmaz.

1. Zaten bir dosya bulunan bir yolu reddet: Passman açmadığı bir dosyanın üzerine asla yazmaz.
2. Yeni dosyayı yeni bir kasa gibi yaz (kaydetmenin 1–3. ve 6–7. adımları, ardından ad bu arada alınmışsa başarısız olan bir taşıma). `.bak` oluşmaz, çünkü yeni dosyanın önceki bir sürümü yoktur.
3. Oturum, ancak dosya yazıldıktan sonra yeni dosyaya geçer: sonraki kayıtlar yeni dosyaya gider ve onun SHA-256 özetiyle kontrol edilir.

Yeni dosyanın başlığı eskisiyle aynıdır, bu yüzden aynı ana parola onu açar. Bu, kasa dosyasını kopyalamakla aynıdır: başlık yeniden şifrelenmez, kopyalanır; dolayısıyla hiçbir nonce iki kez kullanılmaz. Yük ise her kayıtta olduğu gibi yeni ve rastgele bir nonce ile yeniden şifrelenir. KDF çalışmaz.

Diğer seçenek **Diskteki sürümü yeniden yükle**dir: kaydedilmemiş değişiklikleri atar, kasayı kilitler ve ana parolayı yeniden sorar. Bellekteki anahtar yeniden kullanılmaz, çünkü diğer oturum ana parolayı değiştirmiş olabilir.

### Ana parolayı değiştirmek

1. Ana parola alt sınırının altındaki yeni bir parolayı reddet ([bölüm 11](#ana-parola-alt-sınırı)). Bu, herhangi bir anahtar türetilmeden önce, ilk iş olarak kontrol edilir.
2. Mevcut parolayı, açarken olduğu gibi, kasa anahtarını onunla açarak doğrula.
3. Yeni bir kasa anahtarı, tuz ve nonce'lar üret; yeni anahtarı yeni paroladan türetilen KEK ile sar.
4. Yeni başlık ve anahtarla yukarıdaki gibi kaydet. Dosya başka biri tarafından değiştirilmişse parola değişikliği reddedilir (kaydetme, 4. adım) ve başka hiçbir şey olmaz.
5. Bellekteki anahtarı ancak dosya yazıldıktan sonra yenisiyle değiştir ve eskisini sıfırla. Kaydetme başarısız olursa kasa hem diskte hem bellekte eski parolada kalır.
6. Eski parolanın açtığı `vault.passman.bak` dosyasını sil ([bölüm 4](#4-bir-yerine-iki-anahtar)). Sonraki kayıt yeni bir yedek oluşturur. Silme başarısız olsa da parola değişikliği tamamlanmış sayılır.

Yeni parola, öncekiyle aynı KDF'yi ve parametreleri kullanır. Eski bir kasa, yeni kasalar için bugün geçerli olan alt sınırın altındaysa ([bölüm 3](#3-ana-paroladan-anahtara)) uygulama bunların yerine güncel varsayılanı kullanır.

Anahtarları türetmek biraz sürer, bu yüzden uygulama bunu arka planda yapar. İşlem bitene kadar kasa kilitlenemez ve pencere kapatılamaz: otomatik kilitlenme veya kapatma, sonucu bekler. Yarıda kilitlemek, kilitli görünen bir kasanın belleğinde yeni bir anahtar bırakabilirdi.

Neden bu kadar dikkat? Yazma ortasında elektrik kesilirse elinizde ya eski kasa ya da yeni kasa kalmalı, **asla yarım yazılmış bir dosya değil**. Yedeği olmayan bozuk bir kasa, içindeki tüm parolaları kaybetmek demektir.

## 8. Değiştirilebilir algoritmalar ve Lab

Kriptografi eskir. Bugün sorunsuz olan bir algoritmanın on yıl sonra değiştirilmesi gerekebilir. Passman, eski kasaları bozmadan yeni algoritmalar eklenebilecek şekilde tasarlandı:

- Anahtar türetme bir arayüzün arkasındadır (`IKeyDerivationFunction`). Her uygulamanın sayısal bir kimliği vardır; kendi parametre bloğunu okur, yazar ve kendi sınırlarını doğrular.
- Şifrelerin de kimlikleri vardır; ileride yeni bir şifre aynı şekilde eklenebilir.
- Başlık, kasanın hangi algoritmaları kullandığını kaydeder. Eski kasalar açılmaya devam eder. Ayarlar'da, kasayı yeniden şifreleyen bir "güncel önerilen ayarlara yükselt" seçeneği planlanıyor.

### Lab

Algoritmaları incelemek ve tasarlamak bu projenin öğretici hedefinin bir parçasıdır. Deneysel algoritmalar, kendi testleri ve performans ölçümleriyle ayrı bir derlemede (`Passman.Lab`) yaşar ve orada Argon2id ve PBKDF2 ile karşılaştırılabilir.

**Kural:** Lab algoritmaları `128`–`255` arasındaki ayrılmış kimlikleri kullanır. `Passman.Core`, üretimde kullanılabilecek algoritma kimliklerinin derlenmiş bir izin listesini tutar ve **başka bir kimlikle gerçek kasa oluşturmayı veya açmayı reddeder**. Masaüstü uygulaması `Passman.Lab`'a hiç referans vermez.

Neden bu kadar katı? Kriptografide bir algoritmayı değerlendirmek için en kötü konumdaki kişi onu tasarlayandır. Herkes kendisinin kıramadığı bir şifre tasarlayabilir. Bir algoritma ancak başka uzmanların yıllarca süren açık saldırıları başarısız olduktan sonra güven kazanır. AES, SHA-2 ve Argon2'nin hepsi açık uluslararası yarışmalardan veya yıllar süren analizlerden geçti. Bir Lab algoritması ancak bağımsız ve kamuya açık kriptanalizden sonra üretime geçebilir ve bu karar herkese açık bir issue'da verilir.

## 9. Bellekte, panoda ve ekranda gizli bilgiler

### Bellek

Kasa açıkken gizli bilgileriniz bellektedir; bu kaçınılmazdır. Passman, ne kadar süre ve nerede kaldıklarını azaltır:

- Anahtarlar (KEK, kasa anahtarı) sabitlenmiş (pinned) `byte[]` dizilerinde tutulur (`GC.AllocateArray<byte>(32, pinned: true)`). Böylece çöp toplayıcı (garbage collector) nesneleri taşırken geride kopya bırakamaz. Gerekmedikleri anda `CryptographicOperations.ZeroMemory` ile silinirler.
- Kilitlenince kasa anahtarı sıfırlanır ve çözülmüş veriler bırakılır.
- Gizli değerlerin karşılaştırılması `CryptographicOperations.FixedTimeEquals` ile yapılır; böylece geçen süre kaç baytın eşleştiğini ele vermez.

Dürüst bir sınırlama: .NET `string` nesneleri silinemez ve arayüzdeki metin kutuları string ile çalışır. Bu yüzden ana parola ve ekranda gösterilen gizli bilgiler, çöp toplayıcı o belleği geri alana kadar bir süre string olarak bulunur. `SecureString` kullanılmaz, çünkü Microsoft artık önermiyor: Windows dışındaki sistemlerde şifrelenmez ve kullanılabilmesi için zaten normal bir string'e dönüşmesi gerekir. Çalışan bir programı belleğini okuyan bir saldırgandan korumak tehdit modelinin dışındadır ([bölüm 2](#2-tehdit-modeli)).

### Pano

- Kasadan kopyalanan her değer (kullanıcı adı, gizli bilgi, URL, özel alanlar) aynı şekilde ele alınır. Kullanıcı adı bile saldırgana yardım eder; her şey için tek kural da anlaşılması daha kolaydır.
- Kopyalanan değer 30 saniye sonra (ayarlanabilir) panodan temizlenir. Bunu **yalnızca pano hâlâ Passman'ın kopyasını içeriyorsa** yapar; böylece sizin başka bir şey kopyaladıysanız onu silmez. "Passman'ın kopyası", Passman'ın panoya koyduğu öğenin kendisi ya da aynı metin demektir. İkinci kontrol, panonun kime ait olduğunu söyleyemeyen platformlar içindir; başka yerden kopyalanmış aynı değeri silmenin zararı yoktur. Passman metni karşılaştırmak için değerin ikinci bir kopyasını değil, SHA-256 özetini tutar.
- Kasa kilitlenince veya uygulama kapanınca da pano temizlenir. Pencereyi kapattığınızda pencere, pano kontrol edilene kadar bekler; uygulamayı işletim sistemi sonlandırırsa (örneğin oturum kapatılırken) temizleme yalnızca başlatılır.
- Kopyalanan değerler, pano geçmişinden ve pano yöneticilerinden onları atlamalarını isteyen işaretler taşır:
  - Windows: `ExcludeClipboardContentFromMonitorProcessing` ile 0 değerli `CanIncludeInClipboardHistory` ve `CanUploadToCloudClipboard`. Bunlar değeri pano geçmişinin (Win+V) ve bulut panosunun dışında tutar.
  - macOS: `org.nspasteboard.ConcealedType` ([nspasteboard.org](http://nspasteboard.org/)); pek çok pano yöneticisi buna uyar.
  - Linux: `secret` değerli `x-kde-passwordManagerHint`; değeri KDE'nin pano geçmişinin dışında tutar.
- Bu işaretler bir ricadır, garanti değildir: onları dikkate almayan bir araç yine de kopya tutabilir. Uygulama bunu her kopyalamada belirtir.
- Passman bir kopyayı panoya hiçbir zaman "flush" etmez; yani uygulama kapandıktan sonra kalması için bilerek bir şey yapmaz.

### Ekran ve oturum

- Gizli bilgiler varsayılan olarak maskelenir; birini göstermek bilinçli bir eylemdir. Maske sabit uzunluktadır, bu yüzden bir gizli bilginin ne kadar uzun olduğunu göstermez.
- Yeni özel alan gizli olarak başlar. Bir port numarasını görünür yapmayı unutmak zararsızdır; bir token'ı gizlemeyi unutmak ise onu ekranda okunur ve aranabilir bırakırdı.
- Arama, gizli bilgilerin içine asla bakmaz (parolalar, API anahtarları, Not türündeki kayıtların metni, gizli özel alanlar). Aksi halde kilidi açık bir ekranın başındaki herkes, arama kutusuna tahminler yazıp hangi kayıtların eşleştiğine bakarak gizli bir parolanın içeriğini öğrenebilirdi.
- Kasa 5 dakika işlem yapılmazsa (ayarlanabilir) otomatik kilitlenir.
  - Passman penceresindeki klavye ve fare girdileri etkinlik sayılır. Kilitlenme, Kilitle düğmesinde olduğu gibi panodaki kopyalanmış değeri de temizler ve açık formu kapatır.
  - Hareketsiz geçen süre iki saatle ölçülür ve kasa, ikisinden biri süre dolduğunu söylediği anda kilitlenir: bilgisayarın saati geri alınsa bile kasayı açık tutmayan monoton bir saat ve bilgisayar uykudayken de ilerleyen duvar saati. Böylece uykudan önce açık bırakılan kasa, uyandıktan kısa süre sonra kilitlenir. Süre dolduktan sonra gelen girdi etkinlik sayılmaz; kasayı kilitler ve kendisi yok sayılır.
  - Windows'ta kasa şu durumlarda da hemen kilitlenir: oturum kilitlendiğinde (`Win+L` ya da kilit ekranı), başka bir kullanıcıya geçildiğinde veya uzak masaüstü oturumu kapatıldığında ve bilgisayar uykuya ya da hazırda bekletmeye geçtiğinde. Uykudan önce kilitlenmek önemlidir, çünkü hazırda bekletme belleği diske yazar. Passman, Windows'tan bu olayları kendi penceresine bildirmesini ister; Windows reddederse hareketsizlik süresi geçerli kalır.
  - Linux ve macOS'ta yalnızca hareketsizlik süresi geçerlidir. Linux'ta uykuyu zamanında öğrenmek için sistemin mesaj veri yoluna ek bir bağlantı gerekir; macOS'ta ise ekranın kilitlendiğini öğrenmenin belgelenmiş bir yolu yoktur. Böyle bir bilgisayarın başından kalkmadan önce kasayı kendiniz kilitleyin ya da kısa bir hareketsizlik süresi seçin.
  - Değişiklikler kaydedilemediyse kasa kendini kilitlemez: onları kaybetmeye onay verecek kimse yoktur. Sayfa neden açık kaldığını söyler.
- Passman gizli bilgileri asla loglara, hata raporlarına veya geçici dosyalara yazmaz ve "son görüntülenenler" geçmişi tutmaz.

### Kasanın dışında saklananlar

Kilitlenme ve pano süreleri şifreli kasanın içinde saklanır; böylece kimse düz bir dosyayı düzenleyerek onları zayıflatamaz. Arayüz dilinin ise kasa açılmadan önce bilinmesi gerekir; bu yüzden kasanın dışında tutulan tek ayar odur: işletim sisteminin uygulama ayarları klasöründeki küçük bir JSON dosyası (Windows'ta `%APPDATA%\Passman\preferences.json`). Dosyada yalnızca dil bulunur: hiçbir gizli bilgi, hatta kasanın yolu bile yoktur; yani kasanızın nerede olduğunu kimseye söylemez. Dosya yoksa veya bozuksa Passman İngilizce açılır.

## 10. Neden ağ erişimi yok?

Passman **hiçbir ağ bağlantısı kurmaz**: eşitleme yok, güncelleme kontrolü yok, telemetri yok, hata raporu gönderme yok, web sitesi simgesi indirme yok.

- **Daha küçük saldırı yüzeyi.** Ağla hiç konuşmayan kod ağ üzerinden saldırıya uğrayamaz.
- **Ele geçirilecek sunucu yok.** Milyonlarca kasayı tutan bir Passman sunucusu yoktur, dolayısıyla toplu çalınacak bir şey de yoktur.
- **Doğrulaması kolay.** "Ağ yok" basit ve kontrol edilebilir bir sözdür. Testler, Passman derlemelerinin ağ kütüphanelerine referans vermediğini doğrular ve herkes bunu bir güvenlik duvarıyla teyit edebilir.

Sürüm paketinde yine de `System.Net.Http.dll` gibi dosyalar görürsünüz. Bunlar .NET çalışma ortamına aittir; ayrıca kurmanız gerekmesin diye çalışma ortamı pakete bütün olarak eklenir. Dosyaların orada bulunması kullanıldıkları anlamına gelmez. Testlerin denetlediği, uygulamadaki diğer bütün .NET kütüphaneleridir: Hiçbiri ağ kütüphanelerine referans veremez. Tek istisna, Avalonia'nın incelenmiş ve yalnızca kendi bilgisayarınızla konuşan birkaç parçasıdır (geliştiriciler için tasarım önizlemesi ve Linux'ta masaüstünün mesaj veri yolu).

Bilerek kabul edilen bedeller:

- **Yedekleme sizin işiniz.** `.passman` dosyanızı düzenli olarak bir USB belleğe veya başka bir diske kopyalayın. Dosya şifreli olduğu için kopyası da asıl dosya kadar güvenlidir.
- **Güncellemeler elle yapılır.** Yeni sürümler GitHub Releases sayfasında duyurulur.
- **Cihazlar arası taşıma elle yapılır**, şifreli bir dışa aktarma dosyasıyla (planlanıyor).

## 11. Parola üretmek ve değerlendirmek

### Üretici

- Yalnızca kriptografik olarak güvenli `RandomNumberGenerator` kullanır; tahmin edilebilir olan `System.Random` asla kullanılmaz. CA5394 analizör kuralı Passman kodunda hata düzeyindedir, yani `System.Random` orada derlenmez.
- Karakterleri `RandomNumberGenerator.GetInt32(n)` ile seçer; bu, *modulo yanlılığını* (modulo bias, bazı karakterlerin diğerlerinden daha sık çıkması) önler.
- Seçenekler: uzunluk (4 ile 256 arası, varsayılan 16), karakter kümeleri, birbirine benzeyen karakterleri (`l`, `1`, `I`, `O`, `0`) hariç tutma ve kelime listesinden oluşturulan parola cümleleri (passphrase).
- Karakter kümeleri: küçük harf (26), büyük harf (26), rakam (10) ve 32 ASCII noktalama karakteri; toplam 94.
- "Seçilen her kümeden en az bir karakter" kuralı varsayılan olarak açıktır, çünkü birçok web sitesi bunu ister. Bir kümeyi içermeyen parola atılır ve yeniden çekilir; böylece izin verilen her parola eşit olasılıkta kalır. (Önce her kümeden bir karakter koyup karıştırmak eşit dağılım vermezdi.) Entropisi içerme-dışlama ilkesiyle tam olarak hesaplanır: 16 karakter için 104,9 yerine 104,6 bittir.
- Parola cümleleri: **EFF büyük kelime listesinden** (7.776 kelime, CC BY, bkz. `THIRD-PARTY-NOTICES.md`; değiştirilmeden gömülü ve SHA-256 özetiyle denetlenir) 3 ile 20 arası kelime (varsayılan 6); boşlukla ya da harf içermeyen başka bir metinle ayrılır, istenirse kelimelerin baş harfi büyük yazılır. Tüm kelimeleri büyük harfle başlatmak entropi eklemez, bu yüzden bildirilen sayı dürüst kalır.
- Sonucun entropisini bit olarak, açıklamasıyla birlikte gösterir. Çekirdek sayılar döndürür (alfabe veya liste boyutu, uzunluk, bit); uygulama bunları kullanıcının dilinde cümlelere çevirir.
- Uygulamada üretici, kayıt formunun içinde açılır. Değeri açık metin olarak gösterir, çünkü üreticiyi açmak bilinçli bir eylemdir ve neyi seçtiğinizi görmeniz gerekir. Değer orada seçilemez: bu yolla kopyalamak panonun otomatik temizlenmesini atlatırdı ([bölüm 9](#9-bellekte-panoda-ve-ekranda-gizli-bilgiler)). Kaydın alanı ancak **Kullan** dediğinizde, kasa ise ancak formu kaydettiğinizde değişir. Değerin yanında gösterilen derece, kesin entropiyi aşağıdaki güç ölçerin eşikleriyle değerlendirir. Seçilen seçenekler hatırlanmaz.

### Bir paragrafta entropi

Bir parola *N* olasılık arasından tamamen rastgele seçildiyse log₂(*N*) bit entropisi vardır ve saldırganın ortalama *N*/2 tahmin yapması gerekir. 94 yazdırılabilir karakterden oluşan 16 karakterlik bir parolanın entropisi 16 × log₂(94) ≈ 105 bittir. 7.776 kelimelik bir listeden seçilmiş 6 kelimelik bir parola cümlesinin entropisi 6 × log₂(7776) ≈ 77,5 bittir. Her ek bit saldırganın işini iki katına çıkarır.

### Güç ölçer

Entropi formülleri yalnızca *rastgele üretilmiş* parolalar için geçerlidir. İnsanların seçtiği parolalar uzunluklarının düşündürdüğünden çok daha zayıftır (`P@ssw0rd2026!` 13 karakterdir ama her saldırganın sözlüğünde vardır). Bu yüzden güç ölçer ayrıca yaygın parolalara, sözlük kelimelerine, klavye desenlerine (`qwerty`), tekrar eden ve ardışık karakterlere, yıllara ve tarihlere, yaygın harf değişimlerine (`a` yerine `@`) bakar. Parolanın yalnızca zayıf *olduğunu* değil, *neden* zayıf olduğunu da açıklar.

Nasıl tahmin eder (`PasswordStrengthEstimator`, zxcvbn'in fikrini daha küçük bir biçimde izler):

1. Parolanın, saldırganın tek parça olarak tahmin edeceği her bölümünü bulur ve ona bir maliyet verir; maliyet, gereken tahmin sayısının log₂'sidir: yaygın bir parola, en yaygın 10.000 parolalık listedeki (zxcvbn'den, bkz. `THIRD-PARTY-NOTICES.md`) sırasının log₂'si kadar; EFF listesinden bir kelime log₂ 7.776 ≈ 12,9 bit; bir yıl (1900–2099) log₂ 200 ≈ 7,6 bit; bir tarih yaklaşık 16 bit; ardışık karakterler, tekrarlar ve klavye sıraları birkaç bit tutar. Bir kelimedeki büyük harfler alışılmış kalıplarda (ilk harf, son harf, tümü büyük) bir bit, harf yerine kullanılan her benzer sembol (`a` yerine `@`, `o` yerine `0`, `i` ya da `l` yerine `1`) bir bit ekler.
2. Kelimeler arasındaki ayırıcı az tutar: boşluk bir bit, `-`, `_`, `.` veya `,` log₂ 5 bit. `correcthorsebatterystaple` yerine `correct horse battery staple` yazmak saldırgan için neredeyse hiçbir şey değiştirmez, bu yüzden dereceyi yükseltmemelidir. Geri kalan her karakter, parolanın kullandığı alfabenin log₂'si kadar tutar (örneğin harf ve rakam için 62).
3. Parolanın tamamını örtmenin en ucuz yolu tahmindir, çünkü saldırgan en kolay yolu seçer. Bu sayede içinde rastlantıyla `abc` geçen rastgele bir parola yalnızca bu rastlantının kazandırdığı birkaç biti kaybeder.

Sonuç entropi olarak değil, tahmini deneme sayısının log₂'si olarak bildirilir ve beş basamakta derecelendirilir. Eşikler, hızlı bir özet fonksiyonuyla korunan bir dosyaya çevrimdışı saldırıyı varsayar; bu, Passman dışında saklanan parolalar için en kötü durumdur:

| Derece | Tahmini deneme sayısı |
|---|---|
| Çok zayıf | 2²⁰'den az (yaklaşık bir milyon) |
| Zayıf | 2⁴⁰'tan az (yaklaşık bir trilyon) |
| Orta | 2⁶⁰'tan az |
| Güçlü | 2⁸⁰'den az |
| Çok güçlü | 2⁸⁰ veya daha fazla |

Gerekçeler konumlarıyla birlikte kod olarak (eşleşen metin asla değil) ve yalnızca derece "güçlü"nün altındayken döndürülür; böylece güçlü bir üretilmiş parolada zararsız ayrıntılar için uyarı gösterilmez. Desen araması yalnızca ilk 100 karakterde yapılır, bu sayede ölçer her tuş vuruşunda çalışabilir.

Ölçerin üretilmiş bir parola cümlesi için verdiği sayı, üreticinin hesapladığı kesin entropiden farklıdır (bölüm 11, "Üretici"): ölçer cümlenin üretildiğini bilmez, bu yüzden her kelimeyi içinde geçtiği en ucuz listeye göre fiyatlandırır ve bazı EFF kelimeleri aynı zamanda yaygın paroladır.

Açıkça söylenmesi gereken sınırlar: tek bir İngilizce kelime listesi (isim yok, Türkçe kelime yok), yalnızca ABD klavye sıraları ve birçok deseni birleştirmenin ek maliyeti yok. Bu yüzden iki listede de olmayan bir kelimeden kurulmuş bir parola, örneğin `Tr0ub4dour&3`, gerçek bir saldırganın sözlüğünün vereceğinden daha yüksek değerlendirilir.

### Ana parola alt sınırı

Ölçer yeni parolayı **orta** derecenin altında değerlendirirse, yani tahmini deneme sayısı 2⁴⁰'tan azsa, Passman kasa oluşturmayı ya da ana parolayı değiştirmeyi reddeder. Kural `MasterPasswordPolicy` içindedir ve `Passman.Core` onu kendisi kontrol eder; böylece hiçbir arayüz ya da başka bir çağıran onu atlayamaz.

Neden uyarı değil de kesin bir kural? Ana parola, geri kalan her şeyi koruyan tek sırdır. Kasa dosyasının bir kopyasını ele geçiren herkes (çalınan bir dizüstü, bir yedek, eşitlenen bir klasör) parolaları çevrimdışı, donanımının izin verdiği hızda deneyebilir ve Passman bunu hiç öğrenmez. Yavaş KDF her denemeyi pahalı kılar, ama ilk denenecekler arasındaki bir parolayı kurtaramaz: `P@ssw0rd2026!` çok zayıf sayılır ve KDF ne olursa olsun saniyeler içinde düşer. EFF listesinden rastgele dört kelime (`correct horse battery staple`) geçer; üç kelime geçmez.

KDF alt sınırları gibi ([bölüm 3](#kötü-niyetli-dosyalara-karşı-koruma)) bu kural da yalnızca parola **seçilirken** uygulanır. Daha zayıf parolalı mevcut bir kasa yine açılır; böylece eski bir sürümle ya da ölçerin sonradan daha düşük değerlendirdiği bir parolayla oluşturulmuş bir kasa asla kilitli kalmaz, düzeltmenin yolu parolasını değiştirmektir.

## 12. Kriptografiyi test etmek

Kriptografik kod sessizce hata yapar: yanlış çıktı da rastgele görünür. Bu yüzden her yapı taşı, güvenilmeden önce yayımlanmış **bilinen cevap test vektörleriyle** (known-answer test vectors) test edilir:

| Bileşen | Test vektörleri |
|---|---|
| Argon2id | RFC 9106, bölüm 5.3 |
| PBKDF2-HMAC-SHA256 | RFC 7914, bölüm 11 |
| AES-256-GCM | NIST CAVP GCM test vektörleri ve GCM spesifikasyonunun (McGrew & Viega) 13–16 numaralı test durumları |
| Kasa formatı | Depoya eklenmiş, test parolası herkese açık örnek bir kasa; gelecekteki her sürüm bu kasayı açabilmelidir |

Ayrıca zorunlu testler:

- Yanlış parola hiçbir veri döndürmeden başarısız olur.
- Kasa dosyasının (başlık, sarılmış anahtar, yük veya etiket) **herhangi tek bir baytını** değiştirmek açmayı başarısız kılar.
- Kesik dosyalar, aşırı büyük uzunluklar ve sınır dışı KDF parametreleri, aşırı bellek kullanmadan reddedilir.
- Aynı verinin iki kaydı farklı nonce'lar ve farklı şifreli metinler üretir.
- Bir Lab algoritma kimliği `Passman.Core` tarafından reddedilir.
- Yarıda kesilen bir kayıt, önceki kasayı sağlam bırakır.
- Orta derecenin altında değerlendirilen bir ana parola, oluşturmada ve değiştirmede, herhangi bir anahtar türetilmeden önce reddedilir.
- Dosya açıldıktan sonra başka bir oturum onu değiştirmiş ya da silmişse kayıt reddedilir ve ne diskte ne de bellekte bir şey değişir.
- Farklı kaydet var olan bir dosyanın üzerine asla yazmaz, eski dosyayı değiştirmez ve sonuç aynı parolayla açılır.

## 13. Sözlük

| Terim | Anlamı |
|---|---|
| AAD / ek veri (associated data) | Şifrelenmeyen ama kimlik doğrulama etiketiyle değişikliğe karşı korunan veri |
| Kimlik doğrulamalı şifreleme (authenticated encryption) | Kurcalamayı da tespit eden şifreleme (AES-GCM bunlardan biridir) |
| Entropi | Tahmin edilemezliğin bit cinsinden ölçüsü |
| KDF | Anahtar türetme fonksiyonu: parolayı anahtara dönüştürür |
| KEK | Anahtar şifreleme anahtarı: ana paroladan türetilen ve yalnızca kasa anahtarını sarmak için kullanılan anahtar |
| Bellek-zor (memory-hard) | Her hesaplama için çok bellek gerektiren; paralel donanım saldırılarını pahalı kılan |
| Nonce | Belirli bir anahtarla yalnızca bir kez kullanılması gereken değer |
| Tuz (salt) | Her türetmeyi benzersiz kılan, rastgele ve gizli olmayan değer |
| Etiket (tag) | Kimlik doğrulamalı şifrelemenin ürettiği kısa kriptografik sağlama toplamı |
| Kasa anahtarı (vault key) | Verilerinizi şifreleyen rastgele anahtar |

## 14. Kaynaklar

- RFC 9106: Argon2 Memory-Hard Function for Password Hashing — <https://www.rfc-editor.org/rfc/rfc9106>
- RFC 8018: PKCS #5 v2.1 (PBKDF2) — <https://www.rfc-editor.org/rfc/rfc8018>
- RFC 7914, bölüm 11: PBKDF2-HMAC-SHA256 test vektörleri — <https://www.rfc-editor.org/rfc/rfc7914#section-11>
- NIST SP 800-38D: Galois/Counter Mode — <https://csrc.nist.gov/pubs/sp/800/38/d/final>
- OWASP Password Storage Cheat Sheet — <https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html>
- .NET kriptografi modeli — <https://learn.microsoft.com/dotnet/standard/security/cryptography-model>
- `SecureString` neden kullanılmamalı — <https://github.com/dotnet/platform-compat/blob/master/docs/DE0001.md>
- EFF zarla üretilen parola cümleleri ve kelime listeleri — <https://www.eff.org/dice>
- Wheeler, *zxcvbn: Low-Budget Password Strength Estimation*, USENIX Security 2016 — <https://www.usenix.org/conference/usenixsecurity16/technical-sessions/presentation/wheeler>
