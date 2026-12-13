# Contributing guide

**English** | [Türkçe](docs/tr/CONTRIBUTING.md)

Thank you for wanting to contribute to Passman! This project is both a tool and a place to learn; you are welcome even if this is your very first contribution.

## How can I contribute?

- **Report a bug:** Open an issue with the "Bug report" template.
- **Suggest a feature:** Use the "Feature request" template.
- **Educational content:** Fix an unclear explanation or suggest a new topic.
- **Write code:** Issues labelled `good first issue` are a good place to start.

**Never** report security vulnerabilities as public issues; see [SECURITY.md](SECURITY.md).

## Branches

| Branch | Purpose | Direct push |
|---|---|---|
| `main` | Where development is integrated | Not allowed, PRs only |
| `test` | Release candidates (`vX.Y.Z-rc.N`), PRs only from `main` | Not allowed, PRs only |
| `release` | Released versions (`vX.Y.Z`), PRs only from `test` | Not allowed, PRs only |
| `feature/<short-name>` | New feature | Allowed |
| `fix/<short-name>` | Bug fix | Allowed |
| `docs/<short-name>` | Documentation | Allowed |
| `chore/<short-name>` | Infrastructure, dependencies, CI | Allowed |

Workflow:

1. Create a branch from `main`: `git switch -c feature/password-generator main`
2. Make your changes in small, meaningful commits.
3. Open a pull request against `main`. CI (Windows, macOS, Linux) must pass, all conversations must be resolved, and a maintainer must approve it. For PRs from forks, a maintainer approves the CI run first.
4. Releases are promoted `main` → `test` → `release` by the maintainer; tags and GitHub Releases are created automatically.
5. Urgent fixes also branch from `main` as `fix/...`; code only flows in one direction.

Details: [docs/development-process.md](docs/development-process.md)

## Commit messages

We use [Conventional Commits](https://www.conventionalcommits.org/):

```
feat(core): add password generator
fix(ui): correct auto-lock timeout
docs(crypto): explain Argon2id parameters
```

Version numbers follow [Semantic Versioning](https://semver.org/).

## Code guidelines

- Target: .NET 10 and the latest C# version. Shared settings live in `Directory.Build.props`.
- Warnings are errors; `dotnet build` must pass without warnings.
- Package versions are defined only in `Directory.Packages.props`.
- **Network access is forbidden.** No `System.Net.*` usage and no dependency that connects to the internet.
- If you want to add a dependency, open an issue first and discuss why. Every dependency is attack surface.
- Every change related to cryptography comes with tests and an explanation under `docs/`.
- Experimental algorithms we design ourselves **cannot be used** for real vaults (see [Security design § 8](docs/security-design.md#8-pluggable-algorithms-and-the-lab)).

## Language and translations

- Code, code comments, commit messages, issue/PR titles and the primary documentation are written in **English**. Issue and PR descriptions may also be written in Turkish.
- Translations of documents live under `docs/<language-code>/`, using **the same file name** as the English document. The language code is the two-letter ISO 639-1 code (e.g. `docs/tr/`, `docs/de/`).
- When you change an English document, please update its Turkish translation too; if you cannot, say so in the PR description.
- App strings live in `.resx` resource files; no text is hard-coded in the UI.

## Running locally

```bash
dotnet restore
dotnet build
dotnet test
```

## Code of conduct

Everyone in this project is expected to be respectful: [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md)
