# Passman

**English** | [Türkçe](docs/tr/README.md)

An open-source, fully offline and educational password manager.
Written in C# on .NET; runs on Windows, macOS and Linux.

> **Status:** Early version (0.1). The security design is documented and tested, but Passman has not had an independent security review yet. Keep a backup of your vault file and, for now, keep your most important passwords somewhere else too.

## Principles

- **Offline by design:** Passman never connects to the internet. Your data stays only on the computer it is installed on, in a single encrypted vault file.
- **Organized by project:** The passwords, API keys and notes of each software project are kept in their own section.
- **Educational:** Every security decision is explained under `docs/`. The app also teaches its users about password security.
- **Pluggable cryptography:** Key derivation and encryption algorithms are pluggable; new ones can be added.
- **All .NET:** The core, the user interface (Avalonia) and the tests are written in C#.
- **Multilingual:** The app's primary language is English; Turkish can be selected in Settings. More languages can be added.

## Building

Requirement: [.NET 10 SDK](https://dotnet.microsoft.com/download)

```bash
dotnet build
dotnet test
```

### Release packages

This creates a folder under `artifacts/` with everything the app needs; .NET does not have to be installed where it runs:

```bash
dotnet publish src/Passman.Desktop -r win-x64
```

| Platform | `-r` | Start |
|---|---|---|
| Windows 10/11, x64 | `win-x64` | `Passman.exe` |
| Linux, x64 | `linux-x64` | `./Passman` |
| macOS 15 or later, Apple silicon | `osx-arm64` | `Passman.app` (build it on macOS or Linux: Windows does not keep the permission to run) |

Packages are not signed with a paid certificate, so the operating system may warn you when you start one that you downloaded. Only continue if it comes from this repository's GitHub Releases page:

- **Check the file first:** its SHA-256 checksum must be the one in `SHA256SUMS.txt` on the same release page. Use `Get-FileHash <file>` in Windows PowerShell, `sha256sum <file>` on Linux and `shasum -a 256 <file>` on macOS. This finds damaged downloads; it does not prove who made the file.
- **Windows** ("Windows protected your PC"): choose **More info**, then **Run anyway**.
- **macOS:** try to open the app once, then choose **Open Anyway** under **System Settings → Privacy & Security**.

## Contributing

Bug reports, suggestions, documentation and code contributions are all welcome.
Please read [CONTRIBUTING.md](CONTRIBUTING.md) before you start.
Report security vulnerabilities privately, as described in [SECURITY.md](SECURITY.md).


## Documentation

- [Development process and branch protection](docs/development-process.md)
- [Security design](docs/security-design.md): threat model, key derivation (Argon2id, PBKDF2), AES-256-GCM, the vault file format, and why there is no network access

Translations live under `docs/<language-code>/`, for example [docs/tr/](docs/tr/README.md).

## License

[MIT](LICENSE). Third-party material included in Passman keeps its own license: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
