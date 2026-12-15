# Sample vaults

These files are committed on purpose. Every future version of Passman must still open them
(docs/security-design.md, section 12). **Never regenerate or edit them**; add new files instead.

| File | KDF |
|---|---|
| `sample-argon2id.passman` | Argon2id, 64 MiB, 3 iterations, 4 lanes (the default) |
| `sample-pbkdf2.passman` | PBKDF2-HMAC-SHA256, 600,000 iterations |

- Master password (public, test only): `Passman örnek kasa 2026`
- Format version 1, payload schema version 1.
- Created on 2026-12-15 with `VaultHeader.Create`, `VaultPayload.Serialize` and `VaultFile.Write`.
- The expected content is asserted in `Storage/SampleVaultTests.cs`. Every secret in it is fake.

