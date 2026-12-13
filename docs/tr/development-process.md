# Geliştirme süreci

[English](../development-process.md) | **Türkçe**

## Dallar

- **`main`**: Geliştirmenin birleştiği dal. Her zaman derlenebilir ve testleri geçer durumda olmalıdır.
- **`release`**: Yalnızca yayınlanmış veya yayınlanmaya hazır kod. Her sürüm bu dal üzerinde `vX.Y.Z` etiketiyle işaretlenir.
- **Çalışma dalları**: `feature/*`, `fix/*`, `docs/*`, `chore/*`. Tüm geliştirme burada yapılır.

```
feature/x ──PR──▶ main ──PR──▶ release ──etiket──▶ v0.1.0
                   ▲                │
                   └──── fix/y ◀────┘  (acil düzeltme, sonra main'e de taşınır)
```

## Pull Request kuralları

- Her değişiklik bir PR ile gelir; `main` ve `release` dallarına doğrudan push yapılmaz.
- CI (Windows, macOS, Linux üzerinde derleme ve test) başarılı olmalıdır.
- PR üzerindeki tüm yorumlar çözülmüş olmalıdır.
- Birleştirme yöntemi: **Squash merge** (her PR `main` üzerinde tek, anlamlı bir commit olur).

## Dal korumasını ayarlama (depo sahibi için)

GitHub'da **Settings → Rules → Rulesets → New ruleset → New branch ruleset** yolunu izleyin:

1. **Ruleset name:** `protected-branches`, **Enforcement status:** Active
2. **Target branches → Add target → Include by pattern:** `main` ve `release`
3. Şu kuralları işaretleyin:
   - **Restrict deletions**
   - **Block force pushes**
   - **Require a pull request before merging**
     - Required approvals: tek geliştiriciyken `0` (kendi PR'ınızı onaylayamazsınız), katkıcılar arttığında `1`
     - **Dismiss stale pull request approvals when new commits are pushed**
     - **Require review from Code Owners** (katkıcılar arttığında)
     - **Require conversation resolution before merging**
     - Allowed merge methods: **Squash**
   - **Require status checks to pass** → **Add checks** → `CI result`
     (Bu kontrol, CI ilk kez çalıştıktan sonra listede görünür.)
4. **Bypass list** boş kalsın; böylece kurallar depo sahibi için de geçerli olur.
5. **Create** ile kaydedin.

Ek öneriler (**Settings** altında):

- **General → Pull Requests:** yalnızca "Allow squash merging" açık kalsın, "Automatically delete head branches" açılsın.
- **Advanced Security:** Dependabot alerts, Dependabot security updates, Secret scanning ve Private vulnerability reporting açılsın.
- **General → Features:** Discussions açılsın (soru-cevap ve öğrenme tartışmaları için).

## Sürüm yayınlama

1. `main` → `release` PR'ı açılır ve birleştirilir.
2. `release` üzerinde etiket oluşturulur: `git tag v0.1.0 && git push origin v0.1.0`
3. GitHub Releases üzerinden sürüm notları yazılır.
