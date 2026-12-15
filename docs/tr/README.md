# Passman

[English](../../README.md) | **Türkçe**

Tamamen çevrimdışı çalışan, açık kaynaklı ve öğretici bir parola yöneticisi.
.NET ve C# ile yazılır; Windows, macOS ve Linux'ta çalışır.

> **Durum:** Proje yeni başladı. Henüz kullanıma hazır bir sürüm yoktur. Gerçek parolalarınızı şimdilik burada saklamayın.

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

## Katkı

Hata bildirimleri, öneriler, dokümantasyon ve kod katkıları memnuniyetle karşılanır.
Başlamadan önce [CONTRIBUTING.md](CONTRIBUTING.md) dosyasını okuyun.
Güvenlik açıklarını [SECURITY.md](SECURITY.md) dosyasındaki adımlarla gizli olarak bildirin.


## Belgeler

- [Geliştirme süreci ve dal koruması](development-process.md)
- [Güvenlik tasarımı](security-design.md): tehdit modeli, anahtar türetme (Argon2id, PBKDF2), AES-256-GCM, kasa dosya formatı, neden ağ erişimi yok?

## Lisans

[MIT](../../LICENSE). Passman'a eklenen üçüncü taraf içerik kendi lisansını korur: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
