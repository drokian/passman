# Geliştirme süreci

[English](../development-process.md) | **Türkçe**

Bu belge, kodun çalışma dalından sürüme nasıl gittiğini, sürümlerin nasıl numaralandığını ve dalların nasıl korunduğunu anlatır.

## Özet

- Üç uzun ömürlü dal: `main` → `test` → `release`.
- Kod **yalnızca tek yönde** akar. Acil düzeltmeler dahil her değişiklik önce `main`'e girer, sonra `test`'e, oradan `release`'e taşınır.
- `test`'e her birleştirme `vX.Y.Z-rc.N` etiketi alır ve GitHub'da **pre-release** (sürümden önce denenecek sürüm adayı) olarak yayımlanır. `release`'e her birleştirme `vX.Y.Z` etiketi alır ve GitHub Release olarak yayımlanır.
- CI her PR'da çalışır ve geçmesi zorunludur.
- Sürümler [Anlamsal Sürümleme](https://semver.org/lang/tr/) (`MAJOR.MINOR.PATCH`) kurallarına uyar. İlk sürüm `0.1.0`.

## Akış

```mermaid
flowchart LR
    F["feature/*, fix/*, docs/*, chore/*"] -- "PR (squash)" --> M[main]
    M -- "PR 'Promote to test: X.Y.Z' (merge commit)" --> T[test]
    T -- "PR 'Release X.Y.Z' (merge commit)" --> R[release]
    T -. "vX.Y.Z-rc.N etiketi + pre-release" .-> TP["sürüm adayı"]
    R -. "vX.Y.Z etiketi + GitHub Release" .-> RP["sürüm"]
```

| Dal | Kimden PR alır | Birleştirme yöntemi | Etiket | GitHub Release |
| --- | --- | --- | --- | --- |
| `main` | Kısa ömürlü dallar (`feature/*`, `fix/*`, `docs/*`, `chore/*`) | Squash | Yok | Yok |
| `test` | Yalnızca `main` | Merge commit | `vX.Y.Z-rc.N` | Pre-release |
| `release` | Yalnızca `test` | Merge commit | `vX.Y.Z` | Release |

### Neden böyle

- **Düzeltmeler neden `main`'den gider?** `release`'ten açılıp yalnızca oraya birleşen bir düzeltme `main`'de olmaz. Bir sonraki aktarım ya çakışır ya da düzeltmeyi sessizce geri alır. Geri birleştirme (`release → main`) bir gün unutulur ve dallar birbirinden kopar. Tek yönlü akışta bu sorun hiç oluşmaz ("upstream first").
- **Uzun ömürlü dallar arasında neden merge commit?** Squash, `test`'te `main`'de olmayan bir commit üretir. İki dalın geçmişi ayrılır ve sonraki her aktarımda aynı değişiklikler yeniden çakışır. Merge commit ile `test` her zaman "`main`'in daha önceki bir hâli + birleştirme commit'leri" olarak kalır.
- **Masaüstü uygulamasında neden `test` dalı?** Passman'ın deploy edileceği bir sunucu yok. "Test ortamı" sürüm adayının kendisidir: sürümden önce denenen şey pre-release derlemesidir.
- **`main`'e neden squash?** Her PR anlamlı tek bir commit olur; PR başlığı ([Conventional Commits](https://www.conventionalcommits.org/tr/) biçiminde) commit mesajı olur.

### Acil düzeltme

Ayrı bir yol yoktur; aynı yol hızlı yürütülür:

1. `main`'den `fix/<konu>` dalı → PR → `main` (CI yeşil, squash).
2. `VERSION`'da PATCH numarasını artırın (aynı PR'da olabilir), `main → test` PR'ını açın ve sürüm adayını deneyin.
3. `test → release` PR'ını açın (`Release X.Y.Z`).

`main`'de bekleyen diğer değişiklikler de taşınır. Yayımlanmaya hazır değillerse önce onları geri alın (revert PR).

## Sürümleme

### Kurallar

| Artan | Ne zaman | Örnek |
| --- | --- | --- |
| PATCH | Hata düzeltmesi, metin, küçük stil değişikliği | `0.1.0 → 0.1.1` |
| MINOR | Geriye dönük uyumlu yeni özellik | `0.1.1 → 0.2.0` |
| MAJOR | Kırıcı değişiklik, örneğin eski sürümlerin açamadığı bir kasa formatı | `1.4.2 → 2.0.0` |

`1.0.0`'dan önce SemVer, kırıcı değişikliklerin MINOR artışla gelmesine izin verir. Kasa formatı değişiklikleri yine de sürüm notlarında duyurulur ve taşıma (migration) koduyla karşılanır.

Yalnızca dokümanı ya da CI'ı değiştiren bir değişiklik sürüm artırmaz ve tek başına taşınmaz; bir sonraki sürümle birlikte gider.

### Sürümün kaynağı: `VERSION`

Deponun kökündeki tek satırlık `VERSION` dosyası (`0.1.0`) sürümün tek kaynağıdır.

- `Directory.Build.props` bu dosyayı okur ve her derlemeye (assembly) yazar; kod sürümü `PassmanInfo.Version` ile okur.
- Sürüm `main`'de, bir PR ile artırılır (bir özellik PR'ının içinde ya da ayrı bir `chore: bump version to X.Y.Z` PR'ıyla).
- Sürüm adayındaki hatalar düzeltilirken `VERSION` değişmez; her `main → test` birleştirmesi yalnızca rc numarasını artırır.

### Etiketler ve GitHub Release

`Tag` iş akışı (`.github/workflows/tag.yml`) her birleştirmeden sonra çalışır:

| Olay | Ne yapar |
| --- | --- |
| `test`'e push (birleştirme) | `vX.Y.Z-rc.N` etiketi (N = o sürümün mevcut rc etiketleri + 1) ve GitHub pre-release |
| `release`'e push (birleştirme) | `vX.Y.Z` etiketi ve GitHub Release |

Etiketler elle konmaz. Sürüm notları PR başlıklarından üretilir (`.github/release.yml`). Aktarım PR'larının kendisi `Promotion label` iş akışıyla `promotion` etiketi alır ve notlara girmez.

### Dal kuralı denetimi

`branch-policy` işi (`.github/workflows/branch-policy.yml`), `test` ve `release`'e açılan PR'larda zorunlu kontroldür:

| PR hedefi | Denetim |
| --- | --- |
| `test` | Kaynak dal `main` olmalı. `VERSION` son `vX.Y.Z` etiketinden büyük olmalı (rc etiketleri sayılmaz). |
| `release` | Kaynak dal `test` olmalı. Başlık tam olarak `Release <VERSION>` olmalı. `vX.Y.Z` etiketi daha önce kullanılmamış olmalı. |
| `main` | Ek denetim yok (yalnızca CI). |

GitHub ruleset'leri "bu dal yalnızca şu daldan PR alır" kuralını sunmaz; bunu bu iş uygular. İş, PR başlığı düzenlendiğinde de çalışır; yanlış yazılmış başlık düzeltilince kontrol yeşile döner.

## Pull Request kuralları

- Her değişiklik bir PR ile gelir; `main`, `test` ve `release` dallarına doğrudan push yapılmaz.
- CI (Windows, macOS ve Linux üzerinde derleme ve test) başarılı olmalıdır.
- Her PR açıklamasında adım adım bir "Nasıl test edilir" bölümü bulunur (`.github/pull_request_template.md`).
- `main → test` PR'ı: başlık `Promote to test: X.Y.Z`; açıklamada içerdiği PR'ların listesi ve sürüm adayında denenecekler.
- `test → release` PR'ı: başlık `Release X.Y.Z`; açıklamada sürüm notları taslağı ve sürüm adayında yapılan kontroller.

## GitHub ayarları

Üç dal ruleset'i (**Settings → Rules → Rulesets**):

| Kural | `main` | `test` | `release` |
| --- | --- | --- | --- |
| Silme ve force push yasak | ✓ | ✓ | ✓ |
| PR zorunlu (doğrudan push yok) | ✓ | ✓ | ✓ |
| Gereken onay sayısı | 0 | 0 | 0 |
| Zorunlu kontroller | `CI result` | `CI result`, `branch-policy` | `CI result`, `branch-policy` |
| İzinli birleştirme yöntemi | Squash | Merge commit | Merge commit |
| Bypass listesi | Boş | Boş | Boş |

- Tek geliştirici varken gereken onay sayısı `0` kalır (kendi PR'ınızı onaylayamazsınız). Katkıcılar çoğaldığında `1`'e çıkarılır ve **Require review from Code Owners** açılır.
- Zorunlu bir kontrol, en az bir kez çalıştıktan sonra listede görünür.
- **Settings → General → Pull Requests:** squash ve merge commit açık, rebase kapalı. **Automatically delete head branches** **kapalı** kalır; açık olursa `test → release` birleştirmesi `test` dalını silmeye çalışır.
- **Settings → Advanced Security:** Dependabot alerts, Dependabot security updates, push protection ile secret scanning ve private vulnerability reporting açıktır.

### Açılış notu

Dal açmak bir push olayıdır. Bu yüzden `test` ve `release` `main`'den açılırken `Tag` iş akışı geçici olarak kapatılır (`gh workflow disable Tag`) ve sonra yeniden açılır; aksi hâlde hiç taşınmamış bir sürüm için etiket oluşturur.
