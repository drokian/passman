# Katkıda bulunma rehberi

[English](../../CONTRIBUTING.md) | **Türkçe**

Passman'a katkı vermek istediğiniz için teşekkürler! Bu proje hem bir araç hem de bir öğrenme alanıdır; ilk katkınızı yapıyor olsanız bile yeriniz var.

## Nasıl katkı verebilirim?

- **Hata bildirin:** "Hata bildirimi" şablonuyla bir issue açın.
- **Özellik önerin:** "Özellik önerisi" şablonunu kullanın.
- **Öğretici içerik:** Anlaşılmaz bir açıklamayı düzeltin veya yeni bir konu önerin.
- **Kod yazın:** `iyi-ilk-issue` etiketli issue'lar başlamak için uygundur.

Güvenlik açıklarını **asla** herkese açık issue olarak bildirmeyin; [SECURITY.md](SECURITY.md) dosyasına bakın.

## Dal yapısı

| Dal | Amacı | Doğrudan push |
|---|---|---|
| `main` | Geliştirmenin birleştiği ana dal | Yasak, yalnızca PR |
| `test` | Sürüm adayları (`vX.Y.Z-rc.N`), yalnızca `main`'den PR | Yasak, yalnızca PR |
| `release` | Yayınlanmış sürümler (`vX.Y.Z`), yalnızca `test`'ten PR | Yasak, yalnızca PR |
| `feature/<kısa-ad>` | Yeni özellik | Serbest |
| `fix/<kısa-ad>` | Hata düzeltmesi | Serbest |
| `docs/<kısa-ad>` | Dokümantasyon | Serbest |
| `chore/<kısa-ad>` | Altyapı, bağımlılık, CI | Serbest |

Akış:

1. `main` dalından yeni bir dal açın: `git switch -c feature/password-generator main`
2. Değişikliklerinizi küçük ve anlamlı commit'lerle yapın.
3. `main` dalına Pull Request açın. CI (Windows, macOS, Linux) geçmeli, tüm yorumlar çözülmüş olmalı ve bir bakımcı PR'ı onaylamalıdır. Fork'tan gelen PR'larda CI'ın çalışmasını da önce bir bakımcı onaylar.
4. Sürümler proje sahibi tarafından `main` → `test` → `release` yönünde taşınır; etiketler ve GitHub Release otomatik oluşur.
5. Acil düzeltmeler de `main`'den `fix/...` olarak açılır; kod yalnızca tek yönde akar.

Ayrıntılar: [development-process.md](development-process.md)

## Commit mesajları

[Conventional Commits](https://www.conventionalcommits.org/tr/) biçimini kullanıyoruz:

```
feat(core): add password generator
fix(ui): correct auto-lock timeout
docs(crypto): explain Argon2id parameters
```

Sürüm numaraları [Semantic Versioning](https://semver.org/lang/tr/) kuralına uyar.

## Kod kuralları

- Hedef: .NET 10, C# (en güncel sürüm). Ortak ayarlar `Directory.Build.props` içindedir.
- Uyarılar hata sayılır; `dotnet build` uyarısız geçmelidir.
- Paket sürümleri yalnızca `Directory.Packages.props` içinde tanımlanır.
- **Ağ erişimi yasaktır.** `System.Net.*` veya internete bağlanan hiçbir bağımlılık eklenmez.
- Yeni bağımlılık eklemek istiyorsanız önce bir issue açıp gerekçesini tartışın. Her bağımlılık bir saldırı yüzeyidir.
- Şifrelemeyle ilgili her değişiklik testlerle ve `docs/` altında bir açıklamayla gelir.
- Kendi yazdığımız deneysel algoritmalar gerçek kasalarda **varsayılan olarak kullanılamaz** (bkz. [Güvenlik tasarımı § 8](security-design.md#8-değiştirilebilir-algoritmalar-ve-lab)).

## Yerelde çalıştırma

```bash
dotnet restore
dotnet build
dotnet test
```

## Dil ve çeviriler

- Kod, kod yorumları, commit mesajları, issue/PR başlıkları ve ana belgeler **İngilizce** yazılır. Issue ve PR açıklamalarını Türkçe de yazabilirsiniz.
- Belgelerin çevirileri `docs/<dil-kodu>/` altında, İngilizce belgeyle **aynı dosya adıyla** tutulur. Dil kodu ISO 639-1 iki harfli koddur (ör. `docs/tr/`, `docs/de/`).
- İngilizce bir belgeyi değiştirdiğinizde, mümkünse Türkçe çevirisini de güncelleyin; yapamıyorsanız PR açıklamasında belirtin.
- Uygulama metinleri `.resx` kaynak dosyalarında tutulur; arayüze doğrudan metin yazılmaz.

## Davranış kuralları

Bu projede herkesin saygılı davranması beklenir: [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md)
