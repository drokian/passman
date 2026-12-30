# CLAUDE.md

Guidance for Claude Code when working in this repository.

## Project in one paragraph

Passman is a free, open-source (MIT), **fully offline**, educational password manager written entirely in C#/.NET.
The owner (GitHub: `drokian`) uses it to store the secrets of each of their software projects separately.
It is also a teaching project: every security decision is explained in `docs/`, and the app teaches users about password security.
Target: a desktop app for Windows, macOS and Linux.

**Talk to the owner in Turkish.** Write code, comments, commit messages and primary docs in English.

## Non-negotiable rules

1. **No network access, ever.** No `System.Net.*`, no HTTP clients, no telemetry, no update checks, no dependency that phones home. `tests/Passman.Core.Tests/PassmanInfoTests.cs` guards this for `Passman.Core`, `tests/Passman.Desktop.Tests/NetworkGuardTests.cs` for the desktop app and everything it ships (a few Avalonia parts are reviewed exceptions: XAML previewer on 127.0.0.1, D-Bus on Linux); extend the guard to every new assembly. Release packages also contain the whole .NET runtime, including its `System.Net.*` files; the guard does not cover those (`docs/security-design.md`, section 10). Avalonia's build-time telemetry (`Avalonia.BuildServices`) is excluded with `ExcludeAssets="all"` in every project that gets Avalonia (`TelemetryGuardTests`).
2. **Never push to `main`, `test` or `release`.** Always work on a branch (`feature/*`, `fix/*`, `docs/*`, `chore/*`) and open a PR against `main` (squash). Code flows one way only: `main` → `test` → `release`, through PRs with merge commits; fixes go into `main` first. Never create tags by hand. Details: `docs/development-process.md`.
3. **Do not roll your own crypto for real vaults.** Use .NET built-ins (`AesGcm`, `Rfc2898DeriveBytes.Pbkdf2`, `RandomNumberGenerator`, `CryptographicOperations.FixedTimeEquals` / `ZeroMemory`) or a vetted Argon2id package. Self-designed algorithms live only in the experimental "Lab" area and can never be selected for a real vault.
4. **New dependencies need justification.** Every package is attack surface. Ask the owner before adding one. Versions go only in `Directory.Packages.props`; commit the updated `packages.lock.json` files.
5. **Warnings are errors.** `dotnet build` must be clean.
6. **Never log, print or persist secrets** (master password, keys, entry values) outside the encrypted vault.

## Commands

Run from the repository root (the folder containing `Passman.slnx`):

```bash
dotnet restore
dotnet build
dotnet test
```

After changing a package version: `dotnet restore --force-evaluate` and commit the lock files (CI restores in locked mode).

Release package for one platform, into `artifacts/`: `dotnet publish src/Passman.Desktop -r win-x64` (or `linux-x64`, `osx-arm64`). It fails when a shipped package has no license text; see `src/Passman.Desktop/Packaging/Packaging.targets` and `licenses/`. When updating Avalonia, MicroCom, Tmds.DBus or Konscious, refresh their texts in `licenses/` and the table in `THIRD-PARTY-NOTICES.md`.

### WSL notes

- Install the SDK on Ubuntu: `sudo apt-get update && sudo apt-get install -y dotnet-sdk-10.0` (`global.json` requires 10.0.100+, `rollForward: latestFeature`).
- Keep the clone inside the Linux filesystem (e.g. `~/src/passman`), not under `/mnt/c`, for speed and correct file permissions.
- Avalonia windows open through WSLg on Windows 11. The owner tests on Windows too; PR "How to test" sections target **Windows PowerShell in VS Code** (`Nasıl test edilir`, in Turkish).

## Repository layout

```
Passman.slnx                 solution (SLNX format)
Directory.Build.props        shared settings: net10.0, nullable, warnings-as-errors, analyzers, lock files
Directory.Packages.props     central package versions
src/Passman.Core/            UI-independent core library (vault, crypto, password tools)
src/Passman.Desktop/         Avalonia desktop app (MVVM with CommunityToolkit.Mvvm, texts in Resources/Strings*.resx)
tests/Passman.Core.Tests/    xUnit tests for the core
tests/Passman.Desktop.Tests/ xUnit tests for the desktop app (view models, localization, network and telemetry guards)
tools/icons/make-icons.cs    draws the app icon into src/Passman.Desktop/Assets (dotnet run tools/icons/make-icons.cs)
licenses/                    license texts of shipped packages that do not contain their own (never edit)
release-notes/               X.Y.Z.md: text of the GitHub Release, English then Turkish; tag.yml adds it ({VERSION} is replaced)
docs/                        English docs; docs/tr/ holds Turkish translations
VERSION                      the version (single source)
.github/                     CI (build+test and release packages on 3 OSes, "CI result" gate), Package (reusable, called by CI and Tag), branch-policy, Tag, CodeQL, Dependabot, templates
```

## Decisions already made

| Topic | Decision |
|---|---|
| Runtime | .NET 10 (LTS), C# latest, only .NET/C# wherever possible |
| UI | Avalonia (Windows, macOS, Linux) |
| Storage | One encrypted vault file on the local machine only; no sync |
| Data model | Project → entries (passwords, API keys, notes per project) |
| Encryption | AES-256-GCM (`System.Security.Cryptography.AesGcm`) |
| Key derivation | Pluggable. Argon2id (default) and PBKDF2-SHA256 (built-in) first; new KDFs must plug in through the same interface |
| Vault header | Stores format version, KDF id + parameters, salt, nonce, so old vaults stay readable and can be migrated |
| License | MIT |
| Languages | App: English default, Turkish selectable in Settings, strings in `.resx`, no hard-coded UI text. Docs: English primary, translations in `docs/<ISO 639-1 code>/` with identical file names |
| Branches | `main` (integration, squash) → `test` (release candidates, `vX.Y.Z-rc.N` pre-releases) → `release` (`vX.Y.Z` releases); all protected by rulesets, PRs only, 1 Code Owner approval (the owner bypasses through PRs only). `branch-policy` enforces the source branch, `VERSION` and the `Release X.Y.Z` title |
| Versioning | `VERSION` in the repo root is the single source; `Directory.Build.props` stamps it into assemblies (`PassmanInfo.Version`). Bump it on `main` before a `main → test` PR. The `Tag` workflow creates tags and GitHub Releases |
| Commits | Conventional Commits (`feat(core): ...`, `fix(ui): ...`, `docs(crypto): ...`), SemVer |
| Tests | xUnit; every crypto/vault change ships with tests (including known-answer test vectors) |

## Working conventions

- **Plans stay local.** Development plans, roadmap and status notes live in `CLAUDE.local.md` and `notes/` (both git-ignored). Never commit them, and do not put plan details in PR descriptions or commit messages; describe only the change itself.
- Small, focused PRs; fill in `.github/pull_request_template.md`. The owner's PRs get a Turkish, step-by-step **Nasıl test edilir** section (Windows PowerShell in VS Code, `D:\source\drokian\passman`, commands and expected output).
- PR titles use Conventional Commits; with squash merges the title becomes the commit message.
- When you change an English doc, update its Turkish translation under `docs/tr/` in the same PR (or say why not in the PR).
- Each document starts with a language switcher line, e.g. `**English** | [Türkçe](docs/tr/README.md)`.
- Prefer clarity over cleverness: this code is read by learners. Explain *why* in XML doc comments on security-relevant code.
