# Development process

**English** | [Türkçe](tr/development-process.md)

## Branches

- **`main`**: Where development is integrated. It must always build and pass its tests.
- **`release`**: Only code that is released or ready to be released. Each release is marked on this branch with a `vX.Y.Z` tag.
- **Working branches**: `feature/*`, `fix/*`, `docs/*`, `chore/*`. All development happens here.

```
feature/x ──PR──▶ main ──PR──▶ release ──tag──▶ v0.1.0
                   ▲                │
                   └──── fix/y ◀────┘  (urgent fix, then brought into main too)
```

## Pull request rules

- Every change arrives through a PR; nobody pushes directly to `main` or `release`.
- CI (build and test on Windows, macOS and Linux) must pass.
- All conversations on the PR must be resolved.
- Merge method: **squash merge** (each PR becomes a single, meaningful commit on `main`).

## Setting up branch protection (for the repository owner)

On GitHub, go to **Settings → Rules → Rulesets → New ruleset → New branch ruleset**:

1. **Ruleset name:** `protected-branches`, **Enforcement status:** Active
2. **Target branches → Add target → Include by pattern:** `main` and `release`
3. Enable these rules:
   - **Restrict deletions**
   - **Block force pushes**
   - **Require a pull request before merging**
     - Required approvals: `0` while there is a single developer (you cannot approve your own PR), `1` once there are more contributors
     - **Dismiss stale pull request approvals when new commits are pushed**
     - **Require review from Code Owners** (once there are more contributors)
     - **Require conversation resolution before merging**
     - Allowed merge methods: **Squash**
   - **Require status checks to pass** → **Add checks** → `CI result`
     (This check appears in the list after CI has run at least once.)
4. Leave the **Bypass list** empty so the rules apply to the repository owner too.
5. Save with **Create**.

Further recommendations (under **Settings**):

- **General → Pull Requests:** keep only "Allow squash merging" enabled, and enable "Automatically delete head branches".
- **Advanced Security:** enable Dependabot alerts, Dependabot security updates, Secret scanning and Private vulnerability reporting.
- **General → Features:** enable Discussions (for Q&A and learning discussions).

## Releasing

1. Open and merge a `main` → `release` PR.
2. Create a tag on `release`: `git tag v0.1.0 && git push origin v0.1.0`
3. Write the release notes on GitHub Releases.
