# Passman

[English](../../README.md) | **Türkçe**

Tamamen çevrimdışı çalışan, açık kaynaklı ve öğretici bir parola yöneticisi.
.NET ve C# ile yazılır; Windows, macOS ve Linux'ta çalışır.

> **Durum:** İlk sürüm (0.1). Güvenlik tasarımı belgelendi ve test edildi, ancak Passman henüz bağımsız bir güvenlik incelemesinden geçmedi. Kasa dosyanızı yedekleyin ve en önemli parolalarınızı şimdilik başka bir yerde de saklayın.

## İlkeler

- **Ağa kapalı:** Passman hiçbir koşulda internete bağlanmaz. Verileriniz yalnızca kurulduğu bilgisayarda, şifreli tek bir kasa dosyasında durur.
- **Proje bazlı:** Her yazılım projesinin parolaları, API anahtarları ve notları ayrı bir bölümde tutulur.
- **Öğretici:** Kullanılan her güvenlik kararı `docs/` altında açıklanır. Uygulama da kullanıcıya parola güvenliğini öğretir.
- **Değiştirilebilir şifreleme:** Anahtar türetme ve şifreleme algoritmaları tak-çıkar bir yapıdadır; yenileri eklenebilir.
- **Tamamen .NET:** Çekirdek, arayüz (Avalonia) ve testler C# ile yazılır.
- **Çok dilli:** Uygulamanın ana dili İngilizcedir; Ayarlar bölümünden Türkçe seçilebilir. Yeni diller eklenebilir.

## Derleme

Gereksinim: [.NET 10 SDK](https://dotnet.microsoft.com/download)

```bash
dotnet build
dotnet test
```

### Sürüm paketleri

Aşağıdaki komut, `artifacts/` altında uygulamanın gereksindiği her şeyi içeren bir klasör oluşturur; çalıştırılacağı bilgisayarda .NET kurulu olması gerekmez:

```bash
dotnet publish src/Passman.Desktop -r win-x64
```

| Platform | `-r` | Başlatma |
|---|---|---|
| Windows 10/11, x64 | `win-x64` | `Passman.exe` |
| Linux, x64 | `linux-x64` | `./Passman` |
| macOS 15 veya üstü, Apple silicon | `osx-arm64` | `Passman.app` (macOS veya Linux'ta oluşturun: Windows çalıştırma iznini korumaz) |

Paketler ücretli bir sertifikayla imzalanmaz; bu yüzden indirdiğiniz bir paketi başlatırken işletim sistemi sizi uyarabilir. Yalnızca paket bu deponun GitHub Releases sayfasından geldiyse devam edin:

- **Önce dosyayı doğrulayın:** SHA-256 özeti, aynı sürüm sayfasındaki `SHA256SUMS.txt` içinde yazanla aynı olmalıdır. Windows PowerShell'de `Get-FileHash <dosya>`, Linux'ta `sha256sum <dosya>`, macOS'ta `shasum -a 256 <dosya>` kullanın. Bu, bozuk inen dosyaları yakalar; dosyayı kimin hazırladığını kanıtlamaz.
- **Windows** ("Windows kişisel bilgisayarınızı korudu"): **Ek bilgi**'yi, ardından **Yine de çalıştır**'ı seçin.
- **macOS:** Uygulamayı bir kez açmayı deneyin, ardından **Sistem Ayarları → Gizlilik ve Güvenlik** altında **Yine de Aç**'ı seçin.

## Katkı

Hata bildirimleri, öneriler, dokümantasyon ve kod katkıları memnuniyetle karşılanır.
Başlamadan önce [CONTRIBUTING.md](CONTRIBUTING.md) dosyasını okuyun.
Güvenlik açıklarını [SECURITY.md](SECURITY.md) dosyasındaki adımlarla gizli olarak bildirin.


## Belgeler

- [Geliştirme süreci ve dal koruması](development-process.md)
- [Güvenlik tasarımı](security-design.md): tehdit modeli, anahtar türetme (Argon2id, PBKDF2), AES-256-GCM, kasa dosya formatı, neden ağ erişimi yok?

## Lisans

[MIT](../../LICENSE). Passman'a eklenen üçüncü taraf içerik kendi lisansını korur: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
