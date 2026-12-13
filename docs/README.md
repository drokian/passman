# Passman documentation

**English** | [Türkçe](tr/README.md)

This folder serves two purposes: documenting how the project works, and teaching password security and cryptography.

## Development

- [Development process and branch protection](development-process.md)
- [Instructions for Claude Code](../CLAUDE.md)

## Security and cryptography

- [Security design](security-design.md): threat model, key derivation (Argon2id, PBKDF2), the two-key design, AES-256-GCM and nonces, the vault file format byte by byte, memory and clipboard hygiene, why there is no network access, password generation and strength, and how the cryptography is tested

## Translations

Translations live in folders named with the two-letter ISO 639-1 language code and use the same file names as the English documents:

- [tr/](tr/README.md) — Türkçe
