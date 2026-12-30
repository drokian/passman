# Development process

**English** | [Türkçe](tr/development-process.md)

This document describes how code moves from a working branch to a release, how versions are numbered, and how the branches are protected.

## Summary

- Three long-lived branches: `main` → `test` → `release`.
- Code flows **in one direction only**. Every change, including urgent fixes, goes into `main` first and is then promoted to `test` and from there to `release`.
- Every merge into `test` is tagged `vX.Y.Z-rc.N` and published as a GitHub **pre-release** (a release candidate to try before the release). Every merge into `release` is tagged `vX.Y.Z` and published as a GitHub Release.
- CI runs on every PR and must pass.
- Versions follow [Semantic Versioning](https://semver.org/) (`MAJOR.MINOR.PATCH`). The first release will be `1.0.0`; until then Passman is in its test phase with `0.x` versions ([details](#rules)).

## Flow

```mermaid
flowchart LR
    F["feature/*, fix/*, docs/*, chore/*"] -- "PR (squash)" --> M[main]
    M -- "PR 'Promote to test: X.Y.Z' (merge commit)" --> T[test]
    T -- "PR 'Release X.Y.Z' (merge commit)" --> R[release]
    T -. "tag vX.Y.Z-rc.N + pre-release" .-> TP["release candidate"]
    R -. "tag vX.Y.Z + GitHub Release" .-> RP["release"]
```

| Branch | Accepts PRs from | Merge method | Tag | GitHub Release |
| --- | --- | --- | --- | --- |
| `main` | Short-lived branches (`feature/*`, `fix/*`, `docs/*`, `chore/*`) | Squash | None | None |
| `test` | Only `main` | Merge commit | `vX.Y.Z-rc.N` | Pre-release |
| `release` | Only `test` | Merge commit | `vX.Y.Z` | Release |

### Why this way

- **Why do fixes go through `main`?** A fix that is opened from `release` and merged only there is missing from `main`. The next promotion either conflicts or silently undoes the fix. A back-merge (`release → main`) is eventually forgotten and the branches drift apart. With a one-way flow this cannot happen ("upstream first").
- **Why merge commits between long-lived branches?** Squashing creates a commit on `test` that does not exist on `main`. The histories diverge, and every later promotion conflicts on the same changes again. With merge commits, `test` is always "an earlier state of `main` plus merge commits".
- **Why a `test` branch for a desktop app?** Passman has no server to deploy to. Its "test environment" is the release candidate itself: what is tried before a release is the pre-release build.
- **Why squash into `main`?** Each PR becomes one meaningful commit, and its title (in [Conventional Commits](https://www.conventionalcommits.org/) form) becomes the commit message.

### Urgent fix

There is no separate path; the same path is walked quickly:

1. Branch `fix/<topic>` from `main` → PR → `main` (CI green, squash).
2. Bump the PATCH number in `VERSION` (can be in the same PR), open the `main → test` PR and try the release candidate.
3. Open the `test → release` PR (`Release X.Y.Z`).

Other changes waiting on `main` are promoted too. If they are not ready to be released, revert them first (revert PR).

## Versioning

### Rules

| Bump | When | Example |
| --- | --- | --- |
| PATCH | Bug fix, text, small style change | `0.1.0 → 0.1.1` |
| MINOR | Backward-compatible new feature | `0.1.1 → 0.2.0` |
| MAJOR | Breaking change, for example a vault format that older versions cannot open | `1.4.2 → 2.0.0` |

**Test phase and first release.** The first release will be `1.0.0`. Until then every version is `0.x` and is published only as a pre-release from `test`; nothing is promoted to `release`. Each feature counts as one MINOR step, as the table above says: the first 23 features (`feat` PRs) merged into `main` give `0.23.0`. The pre-release `v0.1.0-rc.1` was published before this was decided.

Before `1.0.0`, SemVer allows breaking changes in a MINOR bump. Vault format changes are still announced in the release notes and covered by migration code.

A change that only touches documentation or CI does not bump the version and is not promoted on its own; it goes along with the next version.

### The source of the version: `VERSION`

The one-line `VERSION` file in the repository root (for example `0.23.0`) is the single source of the version.

- `Directory.Build.props` reads it and stamps it into every assembly; code reads it through `PassmanInfo.Version`.
- The version is bumped on `main` through a PR (inside a feature PR or as a separate `chore: bump version to X.Y.Z` PR).
- While a release candidate is being fixed, `VERSION` does not change; each `main → test` merge only increases the rc number.

### Tags and GitHub Releases

The `Tag` workflow (`.github/workflows/tag.yml`) runs after every merge:

| Event | What it does |
| --- | --- |
| Push (merge) into `test` | Tag `vX.Y.Z-rc.N` (N = existing rc tags of that version + 1) and a GitHub pre-release |
| Push (merge) into `release` | Tag `vX.Y.Z` and a GitHub Release |

Before that, the `Package` workflow (`.github/workflows/package.yml`) builds the package of each platform on that platform, unpacks it and starts the app from it. If one of them fails, nothing is tagged or published. The release gets these files:

- `Passman-<version>-win-x64.zip`, `Passman-<version>-linux-x64.tar.gz` and `Passman-<version>-osx-arm64.tar.gz`
- `SHA256SUMS.txt` with their SHA-256 checksums

Only the last job, which tags and publishes, may write to the repository; the jobs that build the packages can only read it. CI runs the same `Package` workflow on every PR and keeps the packages for 7 days as artifacts of the run.

Tags are never created by hand. Release notes come from `release-notes/<X.Y.Z>.md` (English first, then Turkish), which is updated on `main` before the `main → test` PR. All release candidates of a version share that file, and `{VERSION}` in it becomes the full version, for example `0.23.0-rc.2`. The workflow adds the list of merged PRs below it (`.github/release.yml`); without the file, the release gets only that list. The promotion PRs themselves get the `promotion` label from the `Promotion label` workflow and are left out of the notes.

### Branch policy check

The `branch-policy` job (`.github/workflows/branch-policy.yml`) is a required check on PRs into `test` and `release`:

| PR into | Check |
| --- | --- |
| `test` | Source branch must be `main`. `VERSION` must be greater than the latest `vX.Y.Z` tag (rc tags are ignored). |
| `release` | Source branch must be `test`. Title must be exactly `Release <VERSION>`. Tag `vX.Y.Z` must not exist yet. |
| `main` | No extra check (CI only). |

GitHub rulesets cannot say "this branch accepts PRs only from that branch", so this job enforces it. The job also runs when the PR title is edited, so fixing a wrong title turns it green.

## Pull request rules

- Every change arrives through a PR; nobody pushes directly to `main`, `test` or `release`.
- CI (build, test and release packages on Windows, macOS and Linux) must pass.
- Every PR description has a step-by-step "How to test" section (`.github/pull_request_template.md`).
- `main → test` PR: title `Promote to test: X.Y.Z`; the description lists the included PRs and what to try in the release candidate.
- `test → release` PR: title `Release X.Y.Z`; the description has draft release notes and what was checked in the release candidate.

## GitHub settings

Three branch rulesets (**Settings → Rules → Rulesets**):

| Rule | `main` | `test` | `release` |
| --- | --- | --- | --- |
| Restrict deletions, block force pushes | ✓ | ✓ | ✓ |
| Require a pull request (no direct push) | ✓ | ✓ | ✓ |
| Required approvals | 1 | 1 | 1 |
| Require review from Code Owners (`.github/CODEOWNERS`) | ✓ | ✓ | ✓ |
| Dismiss stale approvals when new commits are pushed | ✓ | ✓ | ✓ |
| Require conversation resolution | ✓ | ✓ | ✓ |
| Required status checks | `CI result` | `CI result`, `branch-policy` | `CI result`, `branch-policy` |
| Branch must be up to date with the target before merging | ✓ | – | – |
| Allowed merge methods | Squash | Merge commit | Merge commit |
| Bypass list | Repository admin, **pull requests only** | same | same |

- **Why one approval with an admin bypass?** Every PR from a contributor needs the maintainer's approval before it can be merged. GitHub does not let you approve your own PR, so the repository admin may bypass the rules **only through a pull request** (the "bypass rules" box on the merge screen). CI and `branch-policy` still run on those PRs; direct pushes and force pushes stay forbidden for everyone. When a second maintainer joins, the bypass is removed and maintainers review each other's PRs.
- **Up to date before merging (`main` only):** CI must have run on the branch together with everything already in `main`. Two PRs that pass on their own can still break each other; when the branch is behind, use **Update branch** and CI runs again. `test` and `release` do not require it: they get merge commits that never go back to `main`, so a promotion PR from `main` is always "behind" them and could never be updated without breaking the one-way flow.
- **Dismiss stale approvals:** an approval covers the code that was reviewed; a later push needs a new approval.
- A required check appears in the list only after it has run at least once.
- **Settings → General → Pull Requests:** allow squash merging and merge commits, disable rebase merging. Keep **Automatically delete head branches** **off**: otherwise merging `test → release` would try to delete `test`.
- **Settings → Advanced Security:** Dependabot alerts, Dependabot security updates, secret scanning with push protection, and private vulnerability reporting are enabled.
- **Settings → Actions → General:**
  - Workflow permissions: **Read repository contents** (read-only by default); a workflow that needs more asks for it in its own `permissions:` block.
  - Fork pull request workflows: **Require approval for all external contributors**. A PR from a fork runs CI only after a maintainer has looked at it, because a workflow run executes the PR's code.

### GitHub Actions supply chain

- Actions are pinned to a full commit SHA with the version as a comment (`actions/checkout@<sha> # v7.0.1`). A tag such as `v7` can be moved to other code; a commit SHA cannot.
- Dependabot (`.github/dependabot.yml`) updates the SHA and the comment together.
- Workflows use `GITHUB_TOKEN` with the smallest `permissions:` they need; no long-lived secrets are stored.

### Bootstrap note

Creating a branch is a push event. The `Tag` workflow is therefore disabled (`gh workflow disable Tag`) while `test` and `release` are created from `main`, and enabled again afterwards; otherwise it would create a tag for a version that was never promoted.
