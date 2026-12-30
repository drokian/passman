<p align="center">
  <img src="src/Passman.Desktop/Assets/passman.png" alt="Passman icon" width="128" height="128">
</p>

# Passman

**English** | [Türkçe](docs/tr/README.md)

[![CodeQL](https://github.com/drokian/passman/actions/workflows/codeql.yml/badge.svg?branch=main)](https://github.com/drokian/passman/actions/workflows/codeql.yml)
[![Release](https://img.shields.io/github/v/release/drokian/passman?include_prereleases&label=release)](https://github.com/drokian/passman/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](LICENSE)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/download)

An open-source, fully offline and educational password manager.
Written in C# on .NET; runs on Windows, macOS and Linux.

> **Status:** Test phase (0.23); the first release will be 1.0.0. The security design is documented and tested, but Passman has not had an independent security review yet. Keep a backup of your vault file and, for now, keep your most important passwords somewhere else too.

**Contents:** [Why Passman?](#why-passman) · [Features](#features) · [Security in brief](#security-in-brief) · [Download](#download) · [Using Passman](#using-passman) · [For developers](#for-developers) · [Documentation](#documentation) · [Contributing](#contributing) · [License](#license)

## Why Passman?

- **Offline by design:** Passman never connects to the internet: no account, no sync, no telemetry, no update checks. Your data stays in a single encrypted vault file on your computer.
- **Organized by project:** Each software project has its own section for its passwords, API keys and notes.
- **Educational:** Every security decision is explained under [`docs/`](docs/README.md), written for readers without a cryptography background. The app also gives security tips and tells you *why* a password is weak.
- **All .NET:** The core, the user interface ([Avalonia](https://avaloniaui.net/)) and the tests are written in C#.

## Features

**Your secrets**

- Projects with three types of entry: logins, API keys and notes
- Custom fields on every entry; a new field is hidden like a password unless you choose otherwise
- Search across all projects. It never looks inside secrets, so nobody at your screen can guess a hidden password through the search box

**Better passwords**

- Generator for random characters or random words, which shows how strong the result is and why
- Strength meter that recognizes common passwords, dictionary words, keyboard patterns, sequences and dates
- A new master password that is too weak is refused

**Everyday protection**

- Secrets stay masked until you choose **Show**
- Copied values are cleared from the clipboard after 30 seconds (adjustable from 5 to 300)
- The vault locks itself after 5 minutes without activity (adjustable from 1 to 60). On Windows it also locks when the computer locks or goes to sleep
- If another program changed the vault file while it was open, Passman refuses to overwrite it and lets you choose what to do

**Languages**

- English and Turkish. You can switch on the welcome page or in Settings

## Security in brief

```
master password ──Argon2id──▶ key-encryption key ──unwraps──▶ random vault key ──AES-256-GCM──▶ your data
```

| Part | What Passman uses |
|---|---|
| Key derivation | Argon2id with 64 MiB of memory, 3 passes and 4 lanes. The file format also supports PBKDF2-HMAC-SHA256 |
| Encryption | AES-256-GCM, from .NET's own cryptography library. Any change to the file is detected |
| Keys | A random 256-bit vault key encrypts the data; the key made from your master password only protects the vault key. Changing the master password replaces both |
| Algorithm changes | The vault records which algorithms it uses, so new ones can be added while old vaults keep opening |
| Network | None. Tests check that Passman's own code and the libraries it ships do not use .NET's networking libraries, apart from a few [reviewed exceptions](docs/security-design.md#10-why-there-is-no-network-access) that only talk to your own computer |

A security tool should also say what it **cannot** do. Passman cannot protect you against:

- **Malware on your computer** while the vault is open: it can watch your keyboard, screen and memory.
- **A weak master password:** slow key derivation buys time, but it does not make a guessable password safe.
- **A forgotten master password:** there is no recovery and no back door.
- **Clipboard tools that keep their own copies:** Passman asks clipboard history to skip its values, but a tool can ignore that.

The full threat model, the reasons behind each choice and the vault file format byte by byte are in the [security design](docs/security-design.md).

## Download

Get the package for your system from the [Releases page](https://github.com/drokian/passman/releases). Everything Passman needs is included; you do not have to install .NET.

| System | File | Start |
|---|---|---|
| Windows 10/11, x64 | `Passman-<version>-win-x64.zip` | `Passman.exe` |
| Linux, x64 | `Passman-<version>-linux-x64.tar.gz` | `./Passman` |
| macOS 15 or later, Apple silicon | `Passman-<version>-osx-arm64.tar.gz` | `Passman.app` |

1. **Check the file.** Its SHA-256 checksum must be the one in `SHA256SUMS.txt` on the same release page. This finds damaged downloads; it does not prove who made the file.

   | System | Command |
   |---|---|
   | Windows PowerShell | `Get-FileHash <file>` |
   | Linux | `sha256sum <file>` |
   | macOS | `shasum -a 256 <file>` |

2. **Extract the whole archive** into a folder of your choice, and start Passman from there. There is no installer.
3. **If the system warns you:** packages are not signed with a paid certificate, so the operating system may warn you the first time. Only continue if the file comes from this repository's Releases page.
   - **Windows** ("Windows protected your PC"): choose **More info**, then **Run anyway**.
   - **macOS:** try to open the app once, then choose **Open Anyway** under **System Settings → Privacy & Security**.

Passman does not check for updates. New versions appear on the Releases page.

## Using Passman

1. **Create a vault.** Choose **Create a new vault**, then a place for the file and a master password. The password must be rated at least **Fair**; four or more words picked at random work well. Nobody can recover it if you forget it.
2. **Add a project** for each piece of software, then add its entries. In the entry form, **Generate…** makes a password for you.
3. **Copy what you need** with the **Copy** button next to each value.
4. **Lock the vault** with **Lock** when you leave the computer.

There is no separate step for saving the vault: when you save a form or confirm a deletion, the file is written at once.

### Back up your vault

Your vault is one `.passman` file. Copy it to a USB drive or another disk regularly; the copy is encrypted too. The `.bak` file next to the vault holds only the version before the last save and sits on the same disk, so it does not replace a backup.

### Change the master password

Go to **Settings → Change master password…**. Copies of the vault that you made earlier still open with the **old** password. If someone may know that password, make a new copy, delete the old ones and change the passwords stored in the vault too.

## For developers

Requirement: [.NET 10 SDK](https://dotnet.microsoft.com/download)

```bash
git clone https://github.com/drokian/passman.git
cd passman
dotnet build
dotnet test
dotnet run --project src/Passman.Desktop
```

### Release packages

This creates a folder under `artifacts/` with everything the app needs:

```bash
dotnet publish src/Passman.Desktop -r win-x64
```

Use `linux-x64` or `osx-arm64` for the other systems. Build the macOS package on macOS or Linux: Windows does not keep the permission to run.

### Repository layout

| Path | Contents |
|---|---|
| [`src/Passman.Core/`](src/Passman.Core) | The core library, independent of the user interface: cryptography, vault file format, data model, password tools |
| [`src/Passman.Desktop/`](src/Passman.Desktop) | The desktop app (Avalonia, MVVM) and its texts in English and Turkish |
| [`tests/`](tests) | Tests for both, including published test vectors for the cryptography |
| [`docs/`](docs/README.md) | Documentation; Turkish translations are in `docs/tr/` |

## Documentation

- [Security design](docs/security-design.md): threat model, key derivation (Argon2id, PBKDF2), AES-256-GCM, the vault file format, and why there is no network access
- [Development process and branch protection](docs/development-process.md)

Translations live under `docs/<language-code>/`, for example [docs/tr/](docs/tr/README.md).

## Contributing

Bug reports, suggestions, documentation and code contributions are all welcome.
Please read [CONTRIBUTING.md](CONTRIBUTING.md) before you start.
Report security vulnerabilities privately, as described in [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE). Third-party material included in Passman keeps its own license: see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
