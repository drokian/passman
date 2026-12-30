# Security design

**English** | [Türkçe](tr/security-design.md)

> **Status:** Draft for review (format version 1). The cryptography (sections 3 to 5), the vault file format (section 6), opening and saving (section 7) and the password generator and strength meter (section 11) are implemented in `Passman.Core`; the clipboard, screen and session protections (section 9) are implemented in the desktop app. Not implemented yet: stronger key derivation settings and the "measure" button (section 3), the offer to upgrade a vault's settings and the Lab (section 8), and the encrypted export file (section 10). Changes to this document are made through pull requests, like code.

This document explains how Passman protects your secrets and *why* each decision was made. It is written as a lesson: you should be able to read it without prior cryptography knowledge and come away understanding how a password manager works.

## Contents

1. [The big picture](#1-the-big-picture)
2. [Threat model](#2-threat-model)
3. [From master password to key](#3-from-master-password-to-key)
4. [Two keys instead of one](#4-two-keys-instead-of-one)
5. [Encryption: AES-256-GCM](#5-encryption-aes-256-gcm)
6. [The vault file format](#6-the-vault-file-format)
7. [Opening and saving a vault](#7-opening-and-saving-a-vault)
8. [Pluggable algorithms and the Lab](#8-pluggable-algorithms-and-the-lab)
9. [Secrets in memory, on the clipboard and on screen](#9-secrets-in-memory-on-the-clipboard-and-on-screen)
10. [Why there is no network access](#10-why-there-is-no-network-access)
11. [Generating and judging passwords](#11-generating-and-judging-passwords)
12. [Testing the cryptography](#12-testing-the-cryptography)
13. [Glossary](#13-glossary)
14. [References](#14-references)

---

## 1. The big picture

Passman keeps all of your secrets in **one file on your computer**, called the *vault*. The vault is encrypted. To read it you need your **master password**, which Passman never stores anywhere.

```
master password ──KDF──▶ key-encryption key (KEK)
                                │ unwraps
                                ▼
                          vault key (random)
                                │ decrypts
                                ▼
              your projects, passwords, API keys and notes
```

Everything in this document is a detail of this picture.

## 2. Threat model

A *threat model* answers two questions honestly: who are we defending against, and what can they do? A security tool that does not say what it **cannot** do gives a false sense of safety.

### What Passman protects against

| Threat | How |
|---|---|
| Someone copies your vault file (stolen laptop, lost backup drive, cloud folder leak) | The file is encrypted with AES-256-GCM. Without the master password it is random-looking bytes. |
| Someone tries to guess your master password offline, using the stolen file | Each guess must run a deliberately slow, memory-hungry function (Argon2id). This makes guessing billions of passwords impractical, **if the master password is strong**. |
| Someone modifies the file (to corrupt it, or to plant data) | AES-GCM detects any change to any byte, including the unencrypted header. A modified file refuses to open. |
| Another user account on the same computer reads the file | The vault file is created with owner-only permissions (`0600` on Linux and macOS, the user's profile folder on Windows). |
| A secret leaks through the network | Passman has no network code at all (see [section 10](#10-why-there-is-no-network-access)). |
| Someone sits down at your unlocked computer later | Passman locks itself after a period of inactivity (on Windows also when the computer locks or sleeps) and clears the clipboard after copying. |

### What Passman cannot protect against

| Threat | Why not |
|---|---|
| Malware running as your user while the vault is unlocked (keyloggers, screen capture, memory readers) | Software cannot defend against an attacker who already controls the same account. Keep your system updated and do not run untrusted programs. |
| A weak master password | No algorithm can save `123456`. Slow key derivation buys time; it cannot turn a guessable password into a safe one. |
| A forgotten master password | **There is no recovery.** No back door exists, by design: a back door for you is a back door for an attacker. |
| Someone forcing you to unlock the vault | Out of scope for software. |
| Clipboard history and clipboard sync tools in the operating system | Passman clears its own copy and marks it so that clipboard history (Win+V on Windows) and clipboard managers skip it, but a tool that ignores the marker may keep its own copy. See [section 9](#9-secrets-in-memory-on-the-clipboard-and-on-screen). |
| Secrets you paste elsewhere | Once a password is in another program, that program is responsible for it. |

## 3. From master password to key

AES needs a key of exactly 256 random-looking bits. Your master password is neither random nor 256 bits. A **key derivation function** (KDF) turns one into the other.

A good password KDF is **deliberately expensive**. Your computer runs it once when you unlock (about half a second). An attacker must run it once *for every guess*. Multiply half a second by billions of guesses and the attack becomes impractical.

### The salt

Before deriving the key, Passman generates 16 random bytes called a **salt** and stores them, unencrypted, in the vault header. The salt is not a secret. Its job is to make every vault unique: an attacker cannot precompute a table of "password → key" once and reuse it against everyone, because every salt needs its own table.

### From password text to bytes

A KDF works on bytes, not on text. The same password can be stored as different byte sequences: `ü` can be one code point (U+00FC) or `u` followed by a combining diaeresis (U+0075 U+0308), and some systems, notably macOS, produce the second form. If Passman hashed the bytes as typed, a vault created on Windows might refuse the correct password on macOS.

So before deriving, Passman always converts the master password to **Unicode Normalization Form C (NFC)** and then encodes it as **UTF-8**. This rule is part of vault format version 1 and never changes for it. A password that is not valid Unicode (for example a lone surrogate) is rejected instead of being silently altered.

### Argon2id (default)

Argon2 won the Password Hashing Competition in 2015 and is standardized in RFC 9106. Its key property is that it is **memory-hard**: each guess needs a large block of memory (we use 64 MiB). Attackers love GPUs and custom chips because they can run thousands of cheap guesses in parallel, but they cannot cheaply give each of those thousands of guesses 64 MiB of fast memory. Argon2**id** is the variant that resists both GPU attacks and side-channel attacks.

Default parameters (the second recommended option of RFC 9106):

| Parameter | Value | Meaning |
|---|---|---|
| Memory | 64 MiB (65,536 KiB) | Memory used per derivation |
| Iterations | 3 | Passes over that memory |
| Parallelism | 4 | Lanes computed in parallel |
| Salt | 16 random bytes | New for every vault and every master password change |
| Output | 32 bytes | The key-encryption key (KEK) |

New vaults always use these defaults; the app has no setting to change them yet. Stronger options in Settings, and a "measure" button that shows how long unlocking takes on your machine, are planned. Passman refuses to create a vault with parameters below the OWASP minimum (19 MiB, 2 iterations, parallelism 1).

**.NET note:** .NET has no built-in Argon2. Passman uses the `Konscious.Security.Cryptography.Argon2` NuGet package, which is written in pure C# (no native code). Before it is accepted, the implementation must reproduce the official RFC 9106 test vector exactly (see [section 12](#12-testing-the-cryptography)). Version 1.3.1 was checked against the RFC 9106 Argon2id vector on 2026-12-13 and matched; a known-answer test in the test suite keeps it that way.

### PBKDF2-HMAC-SHA256 (built-in alternative)

PBKDF2 is older (RFC 8018) and **not** memory-hard: it simply repeats HMAC-SHA256 many times. GPUs run it efficiently, so it needs a very high iteration count to stay useful. Passman supports it because it is built into .NET (`Rfc2898DeriveBytes.Pbkdf2`), needs no dependency and is a good teaching contrast with Argon2id.

| Parameter | Value |
|---|---|
| Iterations | 600,000 (the OWASP recommendation for PBKDF2-HMAC-SHA256) |
| Salt | 16 random bytes |
| Output | 32 bytes |

Passman refuses to create a vault with fewer than 600,000 PBKDF2 iterations.

### Protecting against hostile files

Someone could send you a crafted vault file with absurd parameters (for example 1 TiB of memory) to freeze your computer. Before deriving anything, Passman checks the parameters against upper limits (Argon2id: at most 1 GiB of memory, 10 iterations, parallelism 16; PBKDF2: at most 10,000,000 iterations) and refuses files outside them. The limits are deliberately tight: the parameters are read before the password can be checked, so whatever they allow, a crafted file can force. At these limits the worst case (1 GiB, 10 iterations, a single lane) takes about 10 seconds on a modern desktop and under a minute on a slow laptop, and the memory fits in an ordinary computer, while still leaving room for settings about 16 times stronger than the defaults. It also refuses values that make no sense (zero iterations or lanes, or less Argon2id memory than 8 KiB per lane, which RFC 9106 requires).

The minimums above apply only when a vault is **created** or its master password changes. An existing vault below them still opens, as long as it is within the limits in this section: if a later version raises the minimums, older vaults must keep opening so they can be upgraded.

## 4. Two keys instead of one

Passman does not encrypt your data directly with the key derived from your password. Instead:

1. When a vault is created, Passman generates a random 256-bit **vault key** with `RandomNumberGenerator`.
2. Your data is encrypted with the **vault key**.
3. The vault key itself is encrypted ("wrapped") with the **key-encryption key** (KEK) derived from your master password, and stored in the file.

Why the extra step?

- **Changing the master password is cheap and safe.** Only the 32-byte vault key is re-wrapped with the new KEK.
- **The vault key is truly random.** It does not inherit any weakness of a human-chosen password.
- **It prepares for the future**, for example a second way to unlock (such as a hardware key) that wraps the same vault key.

When you change the master password, Passman also generates a **new vault key** and re-encrypts the data. The vault is small, so this costs almost nothing, and an old copy of the file plus the old password can then never decrypt anything written later.

Changing the master password asks for the **current** password again, even though the vault is already unlocked, so someone at an unlocked computer cannot lock you out. After the change, Passman deletes the backup `vault.passman.bak` ([section 7](#7-opening-and-saving-a-vault)), because the old password still opens it: if the password was changed because it leaked, that backup would expose everything. Deleting a file does not wipe its bytes from the disk, and copies you made earlier are not affected.

## 5. Encryption: AES-256-GCM

AES is the world's most widely used and studied block cipher. **GCM** (Galois/Counter Mode) turns it into *authenticated encryption*: it produces

- the **ciphertext** (your data, unreadable), and
- a 16-byte **tag**, a cryptographic checksum over the ciphertext *and* any extra data we choose to protect (called **associated data**, AAD).

On decryption, the tag is checked first. If a single bit of the ciphertext or the associated data changed, or the key is wrong, decryption fails and **no plaintext is returned**. This is why Passman uses the whole unencrypted header as associated data: nobody can silently weaken your KDF parameters or swap the salt.

.NET provides this as `System.Security.Cryptography.AesGcm`, backed by the operating system's audited cryptography library.

### The nonce rule

Every AES-GCM encryption needs a 12-byte **nonce** ("number used once"). The one rule that must never be broken: **never use the same nonce twice with the same key.** Doing so can reveal the XOR of two plaintexts and lets an attacker forge tags.

Passman's approach:

- A **fresh random 12-byte nonce** from `RandomNumberGenerator` for every encryption: each key wrap and each save.
- A vault key is used for far fewer encryptions than the safe limit for random nonces (NIST SP 800-38D allows 2³² per key; a vault saved 100 times a day would need over 100,000 years to approach it).
- The vault key is replaced whenever the master password changes, which resets the count.

## 6. The vault file format

Files usually have the extension `.passman`. All integers are **little-endian**. Format version 1:

| Offset | Size (bytes) | Field | Notes |
|---|---|---|---|
| 0 | 4 | Magic | ASCII `PSMV`; identifies a Passman vault |
| 4 | 2 | Format version | `1` |
| 6 | 2 | Flags | `0`; reserved for future use |
| 8 | 1 | Cipher id | `1` = AES-256-GCM |
| 9 | 1 | KDF id | `1` = Argon2id, `2` = PBKDF2-HMAC-SHA256 |
| 10 | 2 | KDF parameter length *P* | Length of the next field |
| 12 | *P* | KDF parameters | Argon2id: memory KiB (u32), iterations (u32), parallelism (u32) = 12 bytes. PBKDF2: iterations (u32) = 4 bytes |
| 12+*P* | 1 | Salt length *S* | `16` |
| 13+*P* | *S* | Salt | Random |
| *H* = 13+*P*+*S* | 12 | Key-wrap nonce | Random |
| *H*+12 | 48 | Wrapped vault key | 32 bytes of ciphertext + 16-byte tag |
| *H*+60 | 12 | Payload nonce | Random, new on every save |
| *H*+72 | 4 | Payload length *N* | Length of the encrypted payload, without the tag |
| *H*+76 | *N* | Payload ciphertext | The encrypted vault content |
| *H*+76+*N* | 16 | Payload tag | |

Associated data (what each tag also protects):

- **Key wrap:** all bytes from offset 0 up to the end of the salt (offsets 0 to *H*−1).
- **Payload:** all bytes from offset 0 up to the end of the payload length field (offsets 0 to *H*+75).

So every unencrypted byte of the file is protected by at least one tag.

Readers must reject: a file larger than 256 MiB (checked before the file is read into memory; Passman also refuses to write one), an unknown magic, a format version they do not know, non-zero flags, an unknown cipher or KDF id, parameters outside the limits in [section 3](#protecting-against-hostile-files), a salt length other than 16, a payload length *N* that is not a positive multiple of 4 KiB, any length that points past the end of the file, and extra bytes after the payload tag. These checks run before any key is derived, and lengths are compared with the real file size before any memory is allocated for them.

### The payload

Before encryption, the payload is UTF-8 JSON produced by `System.Text.Json` with source generation (no reflection). It has its own `schemaVersion`, so the data model can evolve independently of the binary format:

```json
{
  "schemaVersion": 1,
  "createdUtc": "2026-12-13T16:00:00Z",
  "settings": { "autoLockMinutes": 5, "clipboardClearSeconds": 30 },
  "projects": [
    {
      "id": "0b8e…",
      "name": "my-web-app",
      "description": "Production and staging secrets",
      "entries": [
        {
          "id": "51f2…",
          "kind": "login",
          "title": "Database (production)",
          "username": "app_user",
          "secret": "…",
          "url": "postgres://db.example.internal",
          "notes": "",
          "fields": [ { "name": "Port", "value": "5432", "isSecret": false } ],
          "createdUtc": "…",
          "modifiedUtc": "…"
        }
      ]
    }
  ]
}
```

Entry kinds in schema version 1: `login`, `apiKey`, `note`. Custom fields cover anything else.

Rules for schema version 1:

- Property names are camelCase, ids are GUID strings, dates are ISO 8601 in UTC with a `Z` suffix (`2026-12-13T16:00:00Z`; a date with an offset or without a zone is refused), and entry kinds are written as the names above. A number in place of a kind name is refused, because numbers depend on the order of an enum in the code.
- Every change to the JSON shape increases `schemaVersion`. A reader checks `schemaVersion` first, before anything else in the payload: it refuses a version newer than its own (the app says the vault was made by a newer Passman) and a payload without one.
- A reader refuses **unknown properties**. Otherwise an older Passman would open a vault written by a newer one and silently drop the fields it does not know the next time it saves.
- A reader refuses a property that appears twice in the same object, so there is never a question of which value counts.
- A reader also refuses `null` where a value is required, and missing required values (`createdUtc`; a project's `id` and `name`; an entry's `id`, `kind`, `title`, `createdUtc` and `modifiedUtc`; a field's `name`). Other properties may be left out and get their defaults (empty text, empty lists, the default settings).
- `settings.autoLockMinutes` must be from 1 to 60 and `settings.clipboardClearSeconds` from 5 to 300. A value outside its range is not refused, because one setting must not lock you out of your secrets: the app uses the default (5 minutes, 30 seconds) instead. Settings only writes values inside the ranges.
- The JSON is written into pinned buffers that are zeroed when they are no longer needed ([section 9](#9-secrets-in-memory-on-the-clipboard-and-on-screen)).

Before encryption the JSON is padded with zero bytes up to the next multiple of 4 KiB (at least one block of 4 KiB), so the file size reveals only roughly how much you store. After decryption the padding is removed by dropping the trailing zero bytes; this is unambiguous because JSON text never ends with a zero byte. The payload is not compressed: compressing secrets before encryption can leak information about them.

## 7. Opening and saving a vault

### Opening

1. Refuse a file larger than 256 MiB without reading it. Read and validate the header (magic, version, ids, limits).
2. Derive the KEK from the master password and salt with the stored KDF and parameters.
3. Unwrap the vault key with AES-GCM. **If the tag check fails, the password is wrong or the file was modified.** Passman shows one message for both ("Wrong master password or damaged file"), because it genuinely cannot tell the difference, and zeroes the KEK.
4. Decrypt the payload with the vault key, remove the padding and parse the JSON. If the payload tag check fails, the same message as in step 3 is shown.
5. Zero the KEK. Keep the vault key in memory only while the vault is unlocked.
6. Remember the SHA-256 of the file's bytes, to detect changes by others when saving (below).

### Saving

1. Serialize the JSON, pad it and encrypt it with the vault key and a **new** payload nonce.
2. Write the complete new file to a temporary file **in the same folder** (for example `vault.passman.tmp`). On Linux and macOS it is created with mode `0600` (`FileStreamOptions.UnixCreateMode`), so it is never readable by others, not even for a moment. A `.tmp` left behind by a crash is deleted first.
3. Flush it to disk (`FileStream.Flush(flushToDisk: true)`).
4. Read the vault file again and compare its SHA-256 with the one remembered when it was opened or last saved by this session. If it differs, or the file is gone, **refuse the save** (`VaultChangedOnDiskException`): someone else changed the vault in the meantime (see below).
5. Keep the previous version as `vault.passman.bak`, then move the temporary file over the original in one step (`File.Replace` / `File.Move` with overwrite).
6. On Linux and macOS, flush the **folder** to disk too (`fsync` on the folder). Renaming a file changes the folder, not the file, so without this a power failure right after the save could bring back the old vault: nothing would be corrupted, but the last save would be lost. .NET cannot open a folder for this, so Passman calls the C library's `open`, `fsync` and `close` directly; this is the only native call in Passman. Windows needs no such step (NTFS journals its metadata).
7. On Linux and macOS, set the file mode to `0600` again (`File.SetUnixFileMode`), in case something changed it.
8. Remember the SHA-256 of the bytes just written.

Steps 6 and 7 are best-effort: once the new file is in place the save has succeeded, so a failure there is ignored. Some file systems (for example FAT on a USB stick) have no Unix modes or cannot flush a folder.

Saving does not run the KDF: the header and the wrapped vault key stay the same, only the payload nonce and ciphertext change. If any step fails, the temporary file is removed and the vault on disk is unchanged.

**Why step 4?** If the same vault is open twice (two copies of Passman, or a sync tool such as Dropbox replacing the file), the last save would otherwise win and silently erase the other one's changes. A refused save is visible, a lost change is not. Nothing is merged automatically: the session that was refused keeps its unsaved changes in memory, and the user decides what to do.

- The check compares the file's contents, not its modification time. Timestamps can be coarse (2 seconds on FAT) or copied by sync tools, while every save writes a new random nonce, so two saves never produce the same bytes.
- An honest limit: checking and replacing are two steps, not one. Two saves that happen within the same few milliseconds can still lose one of them. A lock file would close that gap, but a lock left behind by a crash would keep the vault from opening, so Passman does not use one. The previous version is still kept as `.bak`.

### Saving under a new name

After a refused save, the user can keep their changes with **Save as**: the vault is written to a new file, and the version someone else saved stays untouched in the old one. Both are complete vaults; nothing is lost.

1. Refuse a path where a file already exists: Passman never overwrites a file it did not open.
2. Write the new file as for a new vault (steps 1–3 and 6–7 of saving, then a move that fails if the name was taken in the meantime). There is no `.bak`, because the new file has no previous version.
3. Only after the file is written, continue with it: later saves go to the new file and are checked against its SHA-256.

The new file has the same header as the old one, so the same master password opens it. This is the same as copying the vault file: the header is copied, not encrypted again, so no nonce is used twice. The payload is encrypted again with a new random nonce, as on every save. No KDF runs.

**Reload from disk** is the other choice: it throws away the unsaved changes, locks the vault and asks for the master password again. The key in memory is not reused, because the other session may have changed the master password.

### Changing the master password

1. Refuse a new password below the master password minimum ([section 11](#the-master-password-minimum)). This is checked first, before any key is derived.
2. Check the current password by unwrapping the vault key with it, exactly as when opening.
3. Generate a new vault key, salt and nonces, and wrap the new key with the KEK derived from the new password.
4. Save as above, with the new header and key. If the file was changed by someone else, the change is refused (saving, step 4) and nothing else happens.
5. Only after the file is written, switch to the new key in memory and zero the old one. If the save fails, the vault stays on the old password, both on disk and in memory.
6. Delete `vault.passman.bak`, which the old password opens ([section 4](#4-two-keys-instead-of-one)). The next save creates a new backup. If the delete fails, the password change still counts as done.

The new password uses the same KDF and parameters as before. If an old vault is below today's minimum for new vaults ([section 3](#3-from-master-password-to-key)), the app uses the current default instead.

Deriving the keys takes a moment, so the app does it in the background. Until it is done, the vault cannot be locked or the window closed: an automatic lock or a close waits for the result. Locking halfway could leave a new key in the memory of a vault that looks locked.

Why so careful? If the power fails halfway through writing, you must be left with either the old vault or the new one, **never a half-written file**. A corrupted vault with no backup means losing every password in it.

## 8. Pluggable algorithms and the Lab

Cryptography ages. An algorithm that is fine today may need replacing in ten years. Passman is designed so that new algorithms can be added without breaking old vaults:

- Key derivation sits behind an interface (`IKeyDerivationFunction`). Each implementation has a numeric id, reads and writes its own parameter block and validates its own limits.
- Ciphers have ids too, so a future cipher can be added the same way.
- The header records which algorithms a vault uses. Old vaults keep opening. An "upgrade to the current recommended settings" option in Settings, which re-encrypts the vault, is planned.

### The Lab

Studying and designing algorithms is part of this project's educational goal. Experimental algorithms live in a separate assembly (`Passman.Lab`) with its own tests and benchmarks, where they can be compared with Argon2id and PBKDF2.

**Rule:** Lab algorithms use ids in the reserved range `128`–`255`. `Passman.Core` keeps a compiled allow-list of production algorithm ids and **refuses to create or open a real vault with any other id**. The desktop app does not reference `Passman.Lab` at all.

Why so strict? In cryptography, the designer of an algorithm is the worst-placed person to judge it. Anyone can design a cipher they cannot break themselves. An algorithm earns trust only after years of public attacks by other experts fail. AES, SHA-2 and Argon2 all went through open international competitions or years of analysis. A Lab algorithm can move to production only after independent public cryptanalysis, and that decision would be made in a public issue.

## 9. Secrets in memory, on the clipboard and on screen

### Memory

While the vault is unlocked, your secrets are in memory; that is unavoidable. Passman reduces how long and where they stay:

- Keys (KEK, vault key) live in `byte[]` buffers allocated pinned (`GC.AllocateArray<byte>(32, pinned: true)`), so the garbage collector cannot leave copies behind when it moves objects, and they are erased with `CryptographicOperations.ZeroMemory` as soon as they are no longer needed.
- On lock, the vault key is zeroed and the decrypted data is released.
- Comparisons of secret values use `CryptographicOperations.FixedTimeEquals`, so timing does not reveal how many bytes matched.

An honest limitation: .NET `string` objects cannot be erased, and UI text boxes work with strings. The master password and displayed secrets will therefore exist as strings for some time until the garbage collector reclaims that memory. `SecureString` is not used because Microsoft no longer recommends it: on non-Windows systems it is not encrypted, and the value must become a normal string to be used anyway. Protecting a running process from a memory-reading attacker is outside the threat model ([section 2](#2-threat-model)).

### Clipboard

- Every value copied from the vault (user name, secret, URL, custom fields) is treated the same way. Even a user name helps an attacker, and one rule for everything is easier to understand.
- A copied value is cleared from the clipboard after 30 seconds (configurable), **only if the clipboard still holds Passman's copy**, so it never deletes something else you copied. "Passman's copy" means the exact clipboard item Passman put there, or the same text. The second test covers platforms that cannot tell who owns the clipboard; clearing an equal value copied elsewhere does no harm. To compare text, Passman keeps a SHA-256 hash of the copied value rather than a second copy of it.
- The clipboard is also cleared when the vault locks or the app exits. When you close the window, it waits until the clipboard has been checked; if the operating system ends the app (for example on sign-out), the clear is only started.
- Copied values carry markers that ask clipboard history and clipboard managers to skip them:
  - Windows: `ExcludeClipboardContentFromMonitorProcessing`, plus `CanIncludeInClipboardHistory` and `CanUploadToCloudClipboard` set to 0, which keep the value out of clipboard history (Win+V) and the cloud clipboard.
  - macOS: `org.nspasteboard.ConcealedType` ([nspasteboard.org](http://nspasteboard.org/)), honoured by many clipboard managers.
  - Linux: `x-kde-passwordManagerHint` with the value `secret`, which keeps it out of KDE's clipboard history.
- These markers are requests, not guarantees: a tool that ignores them can still keep a copy. The app says so next to every copy.
- Passman never "flushes" a copy to the clipboard, so it is not kept on purpose after the app exits.

### Screen and session

- Secrets are masked by default; revealing one is a deliberate action. The mask has a fixed length, so it does not show how long a secret is.
- A new custom field starts as secret. Forgetting to show a port number is harmless; forgetting to hide a token would leave it readable on the screen and searchable.
- Search never looks inside secrets (passwords, API keys, the text of Note entries, secret custom fields). Otherwise anyone at an unlocked screen could find out what a hidden password contains by typing guesses into the search box and watching which entries match.
- The vault auto-locks after 5 minutes of inactivity (configurable).
  - Keyboard and mouse input in the Passman window counts as activity. Locking also clears a copied value from the clipboard and drops an open form, as the Lock button does.
  - Idle time is measured with two clocks, and the vault locks as soon as either says the time is up: a monotonic clock, so setting the computer's clock back does not keep the vault open, and the wall clock, which keeps running while the computer sleeps, so a vault left open before sleeping locks soon after waking up. Input that arrives after the time has run out locks the vault instead of counting as activity, and is ignored.
  - On Windows the vault also locks at once when the session locks (`Win+L` or the lock screen), when you switch to another user or close a remote desktop session, and when the computer goes to sleep or hibernates. Locking before sleep matters because hibernation writes the memory to the disk. Passman asks Windows to send these events to its window; if Windows refuses, the idle time still applies.
  - On Linux and macOS only the idle time applies. Linux needs an extra connection to the system's message bus to learn about sleep in time, and macOS has no documented way to learn that the screen was locked. Lock the vault yourself, or choose a short idle time, before you leave such a computer.
  - If changes could not be saved, the vault does not lock itself: nobody is there to agree to losing them. The page says why it stayed open.
- Passman never writes secrets to logs, crash reports or temporary files, and keeps no "recently viewed" history.

### What is stored outside the vault

The lock and clipboard times are stored inside the encrypted vault, so nobody can weaken them by editing a plain file. The user interface language has to be known before a vault is unlocked, so it is the only setting kept outside: in a small JSON file in the operating system's folder for application settings (`%APPDATA%\Passman\preferences.json` on Windows). The file holds only the language: no secret, and not even the path of a vault, so it does not tell anyone where your vault is. If the file is missing or damaged, Passman starts in English.

## 10. Why there is no network access

Passman makes **no network connections**: no sync, no update checks, no telemetry, no crash reporting, no website icons.

- **Smaller attack surface.** Code that never talks to the network cannot be attacked over the network.
- **No server to breach.** There is no Passman server holding millions of vaults, so there is nothing to steal in bulk.
- **Easy to verify.** "No network" is a simple, checkable promise. Tests verify that Passman assemblies do not reference networking libraries, and anyone can confirm it with a firewall.

You will still find files such as `System.Net.Http.dll` in a release package. They belong to the .NET runtime, which is included whole so that you do not have to install it; being there does not mean being used. What the tests check is every other .NET library in the app: none may reference the networking libraries, except for a few reviewed parts of Avalonia that only talk to your own computer (the design preview for developers and, on Linux, the desktop's message bus).

The trade-offs, accepted on purpose:

- **Backups are your job.** Copy your `.passman` file to a USB drive or another disk regularly. It is encrypted, so the copy is as safe as the original.
- **Updates are manual.** New versions are announced on the GitHub Releases page.
- **Moving between devices is manual**, through an encrypted export file (planned).

## 11. Generating and judging passwords

### The generator

- Uses only `RandomNumberGenerator` (cryptographically secure), never `System.Random`, which is predictable. The analyzer rule CA5394 is an error in Passman's code, so `System.Random` does not compile there.
- Picks characters with `RandomNumberGenerator.GetInt32(n)`, which avoids *modulo bias* (some characters coming up more often than others).
- Options: length (4 to 256, default 16), character sets, excluding look-alike characters (`l`, `1`, `I`, `O`, `0`), and passphrases built from a word list.
- Character sets: lowercase (26), uppercase (26), digits (10) and the 32 ASCII punctuation characters, 94 in total.
- "At least one character from every selected set" is on by default, because many websites require it. A password that misses a set is thrown away and drawn again, so every allowed password stays equally likely. (Placing one character of each set first and shuffling would not be uniform.) Its entropy is counted exactly with the inclusion–exclusion principle: for 16 characters it is 104.6 bits instead of 104.9.
- Passphrases: 3 to 20 words (default 6) from the **EFF large word list** (7,776 words, CC BY, see `THIRD-PARTY-NOTICES.md`; embedded unchanged and checked by its SHA-256), separated by a space or any other text without letters, optionally capitalized. Capitalizing all words adds no entropy, so the reported number stays honest.
- Shows the entropy of the result in bits, with an explanation. The core returns numbers (alphabet or list size, length, bits); the app turns them into sentences in the user's language.
- In the app, the generator opens inside the entry form. It shows the value in plain text, because opening it is a deliberate action and you need to see what you choose. The value cannot be selected there: copying it that way would bypass the automatic clearing of the clipboard ([section 9](#9-secrets-in-memory-on-the-clipboard-and-on-screen)). The entry's field changes only when you choose **Use**, and the vault only when you save the form. The rating shown next to the value uses the exact entropy with the thresholds of the strength meter below. The chosen options are not remembered.

### Entropy in one paragraph

If a password is chosen uniformly at random from *N* possibilities, it has log₂(*N*) bits of entropy, and an attacker needs on average *N*/2 guesses. A 16-character password from 94 printable characters has 16 × log₂(94) ≈ 105 bits. A 6-word passphrase from a 7,776-word list has 6 × log₂(7776) ≈ 77.5 bits. Each extra bit doubles the attacker's work.

### The strength meter

Entropy formulas only apply to *randomly generated* passwords. Human-chosen passwords are far weaker than their length suggests (`P@ssw0rd2026!` is 13 characters but appears in every attacker's dictionary). The strength meter therefore also looks for common passwords, dictionary words, keyboard patterns (`qwerty`), repeated and sequential characters, years and dates, and common substitutions (`@` for `a`). It explains *why* a password is weak, not only *that* it is.

How it estimates (`PasswordStrengthEstimator`, following the idea of zxcvbn in a smaller form):

1. Find every part of the password an attacker would guess as a unit and give it a cost, log₂ of the guesses needed: a common password costs log₂ of its rank in a list of the 10,000 most common passwords (from zxcvbn, see `THIRD-PARTY-NOTICES.md`); a word from the EFF list costs log₂ 7,776 ≈ 12.9 bits; a year (1900–2099) log₂ 200 ≈ 7.6 bits; a date about 16 bits; sequences, repetitions and keyboard rows a few bits. Capital letters in a word add one bit for the usual patterns (first letter, last letter, all capitals), and each look-alike symbol (`@` for `a`, `0` for `o`, `1` for `i` or `l`) adds one bit.
2. A separator between words costs little: one bit for a space, log₂ 5 for `-`, `_`, `.` or `,`. Typing `correct horse battery staple` instead of `correcthorsebatterystaple` changes almost nothing for an attacker, so it must not raise the score. Any other character costs log₂ of the alphabet the password uses (for example 62 for letters and digits).
3. The cheapest way to cover the whole password is the estimate, because an attacker takes the easiest path. This also means that a random password that happens to contain `abc` loses only the few bits the accident saves.

The result is reported as log₂ of the estimated guesses, not as entropy, and rated in five steps. The thresholds assume an offline attack on a file protected by a fast hash, the worst case for passwords stored outside Passman:

| Score | Estimated guesses |
|---|---|
| Very weak | fewer than 2²⁰ (about a million) |
| Weak | fewer than 2⁴⁰ (about a trillion) |
| Fair | fewer than 2⁶⁰ |
| Strong | fewer than 2⁸⁰ |
| Very strong | 2⁸⁰ or more |

Reasons are returned as codes with positions (never the matched text) and only when the score is below "strong", so a strong generated password is not shown warnings about harmless details. Only the first 100 characters are searched for patterns, so the meter can run on every keystroke.

The meter's number for a generated passphrase differs from the generator's exact entropy (section 11, "The generator"): the meter does not know the phrase was generated, so it prices each word by the cheapest list it appears in, and some EFF words are also common passwords.

Limits, stated honestly: one English word list (no names, no Turkish words), US keyboard rows only, and no extra cost for combining many patterns. A password built from a word that is not in either list, such as `Tr0ub4dour&3`, is therefore rated higher than a real attacker's dictionary would rate it.

### The master password minimum

Passman refuses to create a vault, or to change its master password, when the meter rates the new password below **fair**, that is, at fewer than an estimated 2⁴⁰ guesses. `MasterPasswordPolicy` holds the rule, and `Passman.Core` checks it itself, so no user interface or other caller can skip it.

Why a hard rule instead of a warning? The master password is the one secret that protects everything else. Anyone who gets a copy of the vault file (a stolen laptop, a backup, a synced folder) can try passwords offline, as fast as their hardware allows, and Passman never finds out. The slow KDF makes each guess expensive, but it cannot save a password that is among the first guesses: `P@ssw0rd2026!` is rated very weak and falls in seconds whatever the KDF. Four random words from the EFF list (`correct horse battery staple`) pass; three do not.

Like the KDF minimums ([section 3](#protecting-against-hostile-files)), the rule applies only when a password is **chosen**. An existing vault with a weaker password still opens, so a vault made by an older version, or with a password the meter later rates lower, is never locked out; changing its password is then the way to fix it.

## 12. Testing the cryptography

Cryptographic code fails silently: wrong output still looks random. So every primitive is tested against published **known-answer test vectors** before it is trusted:

| Component | Test vectors |
|---|---|
| Argon2id | RFC 9106, section 5.3 |
| PBKDF2-HMAC-SHA256 | RFC 7914, section 11 |
| AES-256-GCM | NIST CAVP GCM test vectors, and test cases 13–16 of the GCM specification (McGrew & Viega) |
| Vault format | A committed sample vault with a published test password, which every future version must still open |

Additional required tests:

- A wrong password fails without returning any data.
- Changing **any single byte** of a vault file (header, wrapped key, payload or tag) makes opening fail.
- Truncated files, oversized lengths and out-of-limit KDF parameters are rejected without excessive memory use.
- Two saves of the same data produce different nonces and different ciphertexts.
- A Lab algorithm id is refused by `Passman.Core`.
- An interrupted save leaves the previous vault intact.
- A master password rated below fair is refused on create and on change, before any key is derived.
- A save is refused if another session changed or removed the file since it was opened, and it changes nothing on disk or in memory.
- Save as never overwrites an existing file, leaves the old file unchanged, and the result opens with the same password.

## 13. Glossary

| Term | Meaning |
|---|---|
| AAD (associated data) | Data that is not encrypted but is protected against modification by the authentication tag |
| Authenticated encryption | Encryption that also detects tampering (AES-GCM is one) |
| Entropy | A measure of unpredictability, in bits |
| KDF | Key derivation function: turns a password into a key |
| KEK | Key-encryption key: the key derived from the master password, used only to wrap the vault key |
| Memory-hard | Needs a lot of memory per computation, which makes parallel hardware attacks expensive |
| Nonce | A value that must be used only once with a given key |
| Salt | Random, non-secret value that makes each derivation unique |
| Tag | A short cryptographic checksum produced by authenticated encryption |
| Vault key | The random key that encrypts your data |

## 14. References

- RFC 9106: Argon2 Memory-Hard Function for Password Hashing — <https://www.rfc-editor.org/rfc/rfc9106>
- RFC 8018: PKCS #5 v2.1 (PBKDF2) — <https://www.rfc-editor.org/rfc/rfc8018>
- RFC 7914, section 11: PBKDF2-HMAC-SHA256 test vectors — <https://www.rfc-editor.org/rfc/rfc7914#section-11>
- NIST SP 800-38D: Galois/Counter Mode — <https://csrc.nist.gov/pubs/sp/800/38/d/final>
- OWASP Password Storage Cheat Sheet — <https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html>
- .NET cryptography model — <https://learn.microsoft.com/dotnet/standard/security/cryptography-model>
- Why `SecureString` should not be used — <https://github.com/dotnet/platform-compat/blob/master/docs/DE0001.md>
- EFF dice-generated passphrases and word lists — <https://www.eff.org/dice>
- Wheeler, *zxcvbn: Low-Budget Password Strength Estimation*, USENIX Security 2016 — <https://www.usenix.org/conference/usenixsecurity16/technical-sessions/presentation/wheeler>
