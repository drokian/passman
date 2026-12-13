# Security policy

**English** | [Türkçe](docs/tr/SECURITY.md)

Passman is a password manager; a vulnerability can put all of a user's passwords at risk. That is why you should **not report vulnerabilities as public issues.**

## How to report a vulnerability

1. Open a report on the [private vulnerability reporting](https://github.com/drokian/passman/security/advisories/new) page.
2. Describe the vulnerability, its impact and the steps to reproduce it.
3. Do not share your real passwords or vault file; create a new vault for testing.

We aim to respond to reports as quickly as possible. Once a fix is released, your contribution can be credited in the release notes if you wish.

## Supported versions

The project is pre-1.0. Only the latest released version receives security fixes.

## Scope

We are especially interested in:

- A vault file that can be decrypted or modified without the master password
- Bugs in the key derivation or encryption implementation
- Passwords staying in memory, the clipboard, logs or temporary files longer than necessary
- The app making a network connection in any way
- Known vulnerabilities in dependencies
