<p align="center">
  <img src="../../src/Passman.Desktop/Assets/passman.png" alt="Passman simgesi" width="128" height="128">
</p>

# Passman

[English](../../README.md) | **Türkçe**

[![CodeQL](https://github.com/drokian/passman/actions/workflows/codeql.yml/badge.svg?branch=main)](https://github.com/drokian/passman/actions/workflows/codeql.yml)
[![Sürüm](https://img.shields.io/github/v/release/drokian/passman?include_prereleases&label=s%C3%BCr%C3%BCm)](https://github.com/drokian/passman/releases)
[![Lisans: MIT](https://img.shields.io/badge/lisans-MIT-blue)](../../LICENSE)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/download)

Tamamen çevrimdışı çalışan, açık kaynaklı ve öğretici bir parola yöneticisi.
.NET ve C# ile yazılır; Windows, macOS ve Linux'ta çalışır.

> **Durum:** Test aşaması (0.23); ilk sürüm 1.0.0 olacak. Güvenlik tasarımı belgelendi ve test edildi, ancak Passman henüz bağımsız bir güvenlik incelemesinden geçmedi. Kasa dosyanızı yedekleyin ve en önemli parolalarınızı şimdilik başka bir yerde de saklayın.

**İçindekiler:** [Neden Passman?](#neden-passman) · [Özellikler](#özellikler) · [Kısaca güvenlik](#kısaca-güvenlik) · [İndirme](#i̇ndirme) · [Kullanım](#kullanım) · [Geliştiriciler için](#geliştiriciler-için) · [Belgeler](#belgeler) · [Katkı](#katkı) · [Lisans](#lisans)

## Neden Passman?

- **Ağa kapalı:** Passman hiçbir koşulda internete bağlanmaz: hesap, eşitleme, telemetri ve güncelleme denetimi yoktur. Verileriniz bilgisayarınızdaki şifreli tek bir kasa dosyasında durur.
- **Proje bazlı:** Her yazılım projesinin parolaları, API anahtarları ve notları kendi bölümünde tutulur.
- **Öğretici:** Her güvenlik kararı, kriptografi bilgisi gerektirmeyen bir dille [`docs/`](../README.md) altında açıklanır. Uygulama da güvenlik ipuçları verir ve bir parolanın *neden* zayıf olduğunu söyler.
- **Tamamen .NET:** Çekirdek, arayüz ([Avalonia](https://avaloniaui.net/)) ve testler C# ile yazılır.

## Özellikler

**Gizli bilgileriniz**

- Projeler ve üç kayıt türü: giriş bilgisi, API anahtarı ve not
- Her kayda eklenebilen özel alanlar; yeni bir alan, siz değiştirmedikçe parola gibi gizlenir
- Bütün projelerde arama. Gizli değerlerin içinde arama yapılmaz; böylece ekranınızın başına geçen biri, gizli bir parolayı arama kutusundan tahmin edemez

**Daha iyi parolalar**

- Rastgele karakterlerden ya da rastgele kelimelerden parola üreten, sonucun ne kadar güçlü olduğunu nedeniyle birlikte gösteren üretici
- Yaygın parolaları, sözlük kelimelerini, klavye desenlerini, dizileri ve tarihleri tanıyan güç ölçer
- Fazla zayıf bir yeni ana parola kabul edilmez

**Günlük koruma**

- Gizli değerler, siz **Göster**'i seçene kadar maskeli durur
- Kopyalanan değerler 30 saniye sonra panodan temizlenir (5 ile 300 saniye arasında ayarlanabilir)
- Kasa, 5 dakika hareketsizlikten sonra kendini kilitler (1 ile 60 dakika arasında ayarlanabilir). Windows'ta, bilgisayar kilitlendiğinde ya da uykuya geçtiğinde de kilitlenir
- Kasa açıkken dosyayı başka bir program değiştirdiyse Passman üzerine yazmaz, ne yapılacağını size sorar

**Diller**

- İngilizce ve Türkçe. Dil, karşılama sayfasından ya da Ayarlar'dan değiştirilir

## Kısaca güvenlik

```
ana parola ──Argon2id──▶ anahtar şifreleme anahtarı ──açar──▶ rastgele kasa anahtarı ──AES-256-GCM──▶ verileriniz
```

| Bölüm | Passman ne kullanır? |
|---|---|
| Anahtar türetme | 64 MiB bellek, 3 geçiş ve 4 şeritle Argon2id. Dosya formatı PBKDF2-HMAC-SHA256'yı da destekler |
| Şifreleme | .NET'in kendi kriptografi kütüphanesindeki AES-256-GCM. Dosyadaki her değişiklik fark edilir |
| Anahtarlar | Verileri rastgele üretilen 256 bitlik kasa anahtarı şifreler; ana parolanızdan türetilen anahtar yalnızca kasa anahtarını korur. Ana parola değişince ikisi de yenilenir |
| Algoritma değişikliği | Kasa, hangi algoritmaları kullandığını kaydeder; böylece eski kasalar açılmaya devam ederken yenileri eklenebilir |
| Ağ | Yok. Testler, Passman'ın kendi kodunun ve birlikte dağıtılan kütüphanelerin .NET'in ağ kütüphanelerini kullanmadığını denetler; yalnızca kendi bilgisayarınızla konuşan, [incelenmiş birkaç istisna](security-design.md#10-neden-ağ-erişimi-yok) vardır |

Bir güvenlik aracı neyi **yapamayacağını** da söylemelidir. Passman sizi şunlara karşı koruyamaz:

- **Bilgisayarınızdaki zararlı yazılım:** kasa açıkken klavyenizi, ekranınızı ve belleği izleyebilir.
- **Zayıf bir ana parola:** yavaş anahtar türetme zaman kazandırır, ama tahmin edilebilir bir parolayı güvenli yapmaz.
- **Unutulan bir ana parola:** kurtarma yolu da arka kapı da yoktur.
- **Kendi kopyasını saklayan pano araçları:** Passman, pano geçmişinden değerlerini atlamasını ister, ama bir araç bunu dikkate almayabilir.

Tehdit modelinin tamamı, her seçimin gerekçesi ve kasa dosya formatının bayt bayt açıklaması [güvenlik tasarımı](security-design.md) belgesindedir.

## İndirme

Sisteminize uygun paketi [Releases sayfasından](https://github.com/drokian/passman/releases) indirin. Passman'ın gereksindiği her şey paketin içindedir; .NET kurmanız gerekmez.

| Sistem | Dosya | Başlatma |
|---|---|---|
| Windows 10/11, x64 | `Passman-<sürüm>-win-x64.zip` | `Passman.exe` |
| Linux, x64 | `Passman-<sürüm>-linux-x64.tar.gz` | `./Passman` |
| macOS 15 veya üstü, Apple silicon | `Passman-<sürüm>-osx-arm64.tar.gz` | `Passman.app` |

1. **Dosyayı doğrulayın.** SHA-256 özeti, aynı sürüm sayfasındaki `SHA256SUMS.txt` içinde yazanla aynı olmalıdır. Bu, bozuk inen dosyaları yakalar; dosyayı kimin hazırladığını kanıtlamaz.

   | Sistem | Komut |
   |---|---|
   | Windows PowerShell | `Get-FileHash <dosya>` |
   | Linux | `sha256sum <dosya>` |
   | macOS | `shasum -a 256 <dosya>` |

2. **Arşivin tamamını** istediğiniz bir klasöre çıkarın ve Passman'ı oradan başlatın. Kurulum programı yoktur.
3. **Sistem sizi uyarırsa:** paketler ücretli bir sertifikayla imzalanmaz; bu yüzden işletim sistemi ilk açılışta uyarabilir. Yalnızca dosya bu deponun Releases sayfasından geldiyse devam edin.
   - **Windows** ("Windows kişisel bilgisayarınızı korudu"): **Ek bilgi**'yi, ardından **Yine de çalıştır**'ı seçin.
   - **macOS:** Uygulamayı bir kez açmayı deneyin, ardından **Sistem Ayarları → Gizlilik ve Güvenlik** altında **Yine de Aç**'ı seçin.

Passman güncellemeleri denetlemez. Yeni sürümler Releases sayfasında yayımlanır.

## Kullanım

1. **Kasa oluşturun.** **Yeni kasa oluştur**'u seçin, ardından dosyanın yerini ve ana parolayı belirleyin. Parola en az **Orta** derece almalıdır; rastgele seçilmiş dört veya daha fazla kelime iyi bir seçimdir. Unutursanız ana parolayı kimse kurtaramaz.
2. **Her yazılım için bir proje ekleyin**, sonra kayıtlarını girin. Kayıt formundaki **Üret…** düğmesi sizin için parola üretir.
3. **Gereken değeri**, yanındaki **Kopyala** düğmesiyle kopyalayın.
4. Bilgisayarın başından kalkarken kasayı **Kilitle** düğmesiyle kilitleyin.

Kasayı kaydetmek için ayrı bir adım yoktur: bir formu kaydettiğinizde ya da bir silme işlemini onayladığınızda dosya hemen yazılır.

### Kasanızı yedekleyin

Kasanız tek bir `.passman` dosyasıdır. Düzenli olarak bir USB belleğe ya da başka bir diske kopyalayın; kopya da şifrelidir. Kasanın yanındaki `.bak` dosyası yalnızca son kayıttan önceki sürümü tutar ve aynı diskte durur; bu yüzden yedek yerine geçmez.

### Ana parolayı değiştirin

**Ayarlar → Ana parolayı değiştir…** yolunu izleyin. Kasanın daha önce aldığınız kopyaları **eski** parolayla açılmaya devam eder. Eski parolayı başkası biliyor olabilirse yeni bir kopya alın, eskilerini silin ve kasadaki parolaları da değiştirin.

## Geliştiriciler için

Gereksinim: [.NET 10 SDK](https://dotnet.microsoft.com/download)

```bash
git clone https://github.com/drokian/passman.git
cd passman
dotnet build
dotnet test
dotnet run --project src/Passman.Desktop
```

### Sürüm paketleri

Aşağıdaki komut, `artifacts/` altında uygulamanın gereksindiği her şeyi içeren bir klasör oluşturur:

```bash
dotnet publish src/Passman.Desktop -r win-x64
```

Diğer sistemler için `linux-x64` ya da `osx-arm64` kullanın. macOS paketini macOS veya Linux'ta oluşturun: Windows çalıştırma iznini korumaz.

### Depo yapısı

| Yol | İçerik |
|---|---|
| [`src/Passman.Core/`](../../src/Passman.Core) | Arayüzden bağımsız çekirdek kütüphane: kriptografi, kasa dosya formatı, veri modeli, parola araçları |
| [`src/Passman.Desktop/`](../../src/Passman.Desktop) | Masaüstü uygulaması (Avalonia, MVVM) ve İngilizce, Türkçe metinleri |
| [`tests/`](../../tests) | İkisinin testleri; kriptografi için yayımlanmış test vektörleri de içindedir |
| [`docs/`](../README.md) | Belgeler; Türkçe çeviriler `docs/tr/` altındadır |

## Belgeler

- [Güvenlik tasarımı](security-design.md): tehdit modeli, anahtar türetme (Argon2id, PBKDF2), AES-256-GCM, kasa dosya formatı, neden ağ erişimi yok?
- [Geliştirme süreci ve dal koruması](development-process.md)

Çeviriler `docs/<dil-kodu>/` altında durur.

## Katkı

Hata bildirimleri, öneriler, dokümantasyon ve kod katkıları memnuniyetle karşılanır.
Başlamadan önce [CONTRIBUTING.md](CONTRIBUTING.md) dosyasını okuyun.
Güvenlik açıklarını [SECURITY.md](SECURITY.md) dosyasındaki adımlarla gizli olarak bildirin.

## Lisans

[MIT](../../LICENSE). Passman'a eklenen üçüncü taraf içerik kendi lisansını korur: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
