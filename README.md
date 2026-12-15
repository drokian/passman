# Passman

**English** | [Türkçe](docs/tr/README.md)

An open-source, fully offline and educational password manager.
Written in C# on .NET; runs on Windows, macOS and Linux.

> **Status:** The project has just started. There is no release ready for use yet. Do not store your real passwords here for now.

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
