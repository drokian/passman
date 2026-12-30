# Geliştirme süreci

[English](../development-process.md) | **Türkçe**

Bu belge, kodun çalışma dalından sürüme nasıl gittiğini, sürümlerin nasıl numaralandığını ve dalların nasıl korunduğunu anlatır.

## Özet

- Üç uzun ömürlü dal: `main` → `test` → `release`.
- Kod **yalnızca tek yönde** akar. Acil düzeltmeler dahil her değişiklik önce `main`'e girer, sonra `test`'e, oradan `release`'e taşınır.
- `test`'e her birleştirme `vX.Y.Z-rc.N` etiketi alır ve GitHub'da **pre-release** (sürümden önce denenecek sürüm adayı) olarak yayımlanır. `release`'e her birleştirme `vX.Y.Z` etiketi alır ve GitHub Release olarak yayımlanır.
- CI her PR'da çalışır ve geçmesi zorunludur.
- Sürümler [Anlamsal Sürümleme](https://semver.org/lang/tr/) (`MAJOR.MINOR.PATCH`) kurallarına uyar. İlk sürüm `1.0.0` olacak; o zamana kadar Passman `0.x` sürümleriyle test aşamasındadır ([ayrıntılar](#kurallar)).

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

**Test aşaması ve ilk sürüm.** İlk sürüm `1.0.0` olacak. O zamana kadar bütün sürümler `0.x` numarası alır ve yalnızca `test`'ten ön sürüm (pre-release) olarak yayımlanır; `release`'e hiçbir şey taşınmaz. Yukarıdaki tabloya göre her özellik bir MINOR adımı sayılır: `main`'e birleştirilen ilk 23 özellik (`feat` PR'ı) `0.23.0` eder. `v0.1.0-rc.1` ön sürümü bu karardan önce yayımlandı.

`1.0.0`'dan önce SemVer, kırıcı değişikliklerin MINOR artışla gelmesine izin verir. Kasa formatı değişiklikleri yine de sürüm notlarında duyurulur ve taşıma (migration) koduyla karşılanır.

Yalnızca dokümanı ya da CI'ı değiştiren bir değişiklik sürüm artırmaz ve tek başına taşınmaz; bir sonraki sürümle birlikte gider.

### Sürümün kaynağı: `VERSION`

Deponun kökündeki tek satırlık `VERSION` dosyası (örneğin `0.23.0`) sürümün tek kaynağıdır.

- `Directory.Build.props` bu dosyayı okur ve her derlemeye (assembly) yazar; kod sürümü `PassmanInfo.Version` ile okur.
- Sürüm `main`'de, bir PR ile artırılır (bir özellik PR'ının içinde ya da ayrı bir `chore: bump version to X.Y.Z` PR'ıyla).
- Sürüm adayındaki hatalar düzeltilirken `VERSION` değişmez; her `main → test` birleştirmesi yalnızca rc numarasını artırır.

### Etiketler ve GitHub Release

`Tag` iş akışı (`.github/workflows/tag.yml`) her birleştirmeden sonra çalışır:

| Olay | Ne yapar |
| --- | --- |
| `test`'e push (birleştirme) | `vX.Y.Z-rc.N` etiketi (N = o sürümün mevcut rc etiketleri + 1) ve GitHub pre-release |
| `release`'e push (birleştirme) | `vX.Y.Z` etiketi ve GitHub Release |

Ondan önce `Package` iş akışı (`.github/workflows/package.yml`) her platformun paketini o platformda üretir, arşivi açar ve uygulamayı oradan başlatır. Biri başarısız olursa etiket de sürüm de oluşmaz. Sürüme şu dosyalar eklenir:

- `Passman-<sürüm>-win-x64.zip`, `Passman-<sürüm>-linux-x64.tar.gz` ve `Passman-<sürüm>-osx-arm64.tar.gz`
- Bunların SHA-256 özetlerini içeren `SHA256SUMS.txt`

Depoya yalnızca etiketi ve sürümü oluşturan son iş yazabilir; paketleri üreten işler yalnızca okuyabilir. CI aynı `Package` iş akışını her PR'da çalıştırır ve paketleri 7 gün boyunca o çalışmanın artifact'i olarak saklar.

Etiketler elle konmaz. Sürüm notları `release-notes/<X.Y.Z>.md` dosyasından gelir (önce İngilizce, sonra Türkçe). Bu dosya `main → test` PR'ından önce `main`'de güncellenir. Bir sürümün bütün sürüm adayları aynı dosyayı kullanır; içindeki `{VERSION}` yerine sürümün tamamı yazılır, örneğin `0.23.0-rc.2`. İş akışı altına birleştirilen PR'ların listesini ekler (`.github/release.yml`); dosya yoksa sürümde yalnızca bu liste yer alır. Aktarım PR'larının kendisi `Promotion label` iş akışıyla `promotion` etiketi alır ve notlara girmez.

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
- CI (Windows, macOS ve Linux üzerinde derleme, test ve sürüm paketleri) başarılı olmalıdır.
- Her PR açıklamasında adım adım bir "Nasıl test edilir" bölümü bulunur (`.github/pull_request_template.md`).
- `main → test` PR'ı: başlık `Promote to test: X.Y.Z`; açıklamada içerdiği PR'ların listesi ve sürüm adayında denenecekler.
- `test → release` PR'ı: başlık `Release X.Y.Z`; açıklamada sürüm notları taslağı ve sürüm adayında yapılan kontroller.

## GitHub ayarları

Üç dal ruleset'i (**Settings → Rules → Rulesets**):

| Kural | `main` | `test` | `release` |
| --- | --- | --- | --- |
| Silme ve force push yasak | ✓ | ✓ | ✓ |
| PR zorunlu (doğrudan push yok) | ✓ | ✓ | ✓ |
| Gereken onay sayısı | 1 | 1 | 1 |
| Kod sahibi (Code Owners, `.github/CODEOWNERS`) incelemesi zorunlu | ✓ | ✓ | ✓ |
| Yeni commit gelince eski onaylar düşer | ✓ | ✓ | ✓ |
| PR'daki yorumlar çözülmüş olmalı | ✓ | ✓ | ✓ |
| Zorunlu kontroller | `CI result` | `CI result`, `branch-policy` | `CI result`, `branch-policy` |
| Birleştirmeden önce dal hedefle güncel olmalı | ✓ | – | – |
| İzinli birleştirme yöntemi | Squash | Merge commit | Merge commit |
| Bypass listesi | Depo yöneticisi, **yalnızca PR ile** | aynı | aynı |

- **Birleştirmeden önce güncel (yalnızca `main`):** CI, dalda `main`'e daha önce girmiş her şeyle birlikte çalışmış olmalıdır. Tek başına geçen iki PR birbirini yine de bozabilir; dal gerideyse **Update branch** ile güncellenir ve CI yeniden çalışır. `test` ve `release` bunu istemez: Bu dallar `main`'e hiç geri dönmeyen merge commit'ler alır, yani `main`'den gelen bir aktarım PR'ı onların hep "gerisinde" kalır ve tek yönlü akışı bozmadan güncellenemez.
- **Neden 1 onay ve yönetici bypass'ı?** Katkıcılardan gelen her PR, birleştirilmeden önce proje sahibinin onayını ister. GitHub kendi PR'ınızı onaylamanıza izin vermediği için depo yöneticisi kuralları **yalnızca PR üzerinden** atlayabilir (birleştirme ekranındaki "bypass rules" kutusu). Bu PR'larda da CI ve `branch-policy` çalışır; doğrudan push ve force push herkes için yasaktır. İkinci bir bakımcı geldiğinde bypass kaldırılır ve bakımcılar birbirinin PR'ını inceler.
- **Eski onayların düşmesi:** Onay, incelenen kodu kapsar; sonradan gelen push yeni bir onay ister.
- Zorunlu bir kontrol, en az bir kez çalıştıktan sonra listede görünür.
- **Settings → General → Pull Requests:** squash ve merge commit açık, rebase kapalı. **Automatically delete head branches** **kapalı** kalır; açık olursa `test → release` birleştirmesi `test` dalını silmeye çalışır.
- **Settings → Advanced Security:** Dependabot alerts, Dependabot security updates, push protection ile secret scanning ve private vulnerability reporting açıktır.
- **Settings → Actions → General:**
  - Workflow permissions: **Read repository contents** (varsayılan olarak salt okunur); daha fazlasına ihtiyaç duyan iş akışı bunu kendi `permissions:` bloğunda ister.
  - Fork pull request workflows: **Require approval for all external contributors**. Fork'tan gelen bir PR'da CI, bir bakımcı PR'a baktıktan sonra çalışır; çünkü iş akışı PR'daki kodu çalıştırır.

### GitHub Actions tedarik zinciri

- Action'lar, sürümü yorum olarak yazılmış tam commit SHA'sıyla sabitlenir (`actions/checkout@<sha> # v7.0.1`). `v7` gibi bir etiket başka bir koda taşınabilir; commit SHA'sı taşınamaz.
- Dependabot (`.github/dependabot.yml`) SHA'yı ve yorumu birlikte günceller.
- İş akışları `GITHUB_TOKEN`'ı ihtiyaç duydukları en küçük `permissions:` ile kullanır; uzun ömürlü gizli anahtar saklanmaz.

### Açılış notu

Dal açmak bir push olayıdır. Bu yüzden `test` ve `release` `main`'den açılırken `Tag` iş akışı geçici olarak kapatılır (`gh workflow disable Tag`) ve sonra yeniden açılır; aksi hâlde hiç taşınmamış bir sürüm için etiket oluşturur.
