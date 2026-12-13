<!--
Target branch (docs/development-process.md):
- main: from short-lived branches (feature/*, fix/*, docs/*, chore/*), squash merge.
  Title in Conventional Commits form, e.g. "feat(core): add password generator".
- test: only from main, title "Promote to test: X.Y.Z"; VERSION must be greater than the latest release. Merge commit.
- release: only from test, title "Release X.Y.Z". Merge commit.
You may write in English or Turkish.
-->

## Özet / Summary

<!-- What changed, and why? Related issue: Closes #... -->

## Nasıl test edilir / How to test

**Gerekenler / Requirements:** <!-- e.g. .NET 10 SDK (10.0.100+), VS Code + C# Dev Kit -->

1. Dalı alın / Check out the branch (VS Code terminal, Windows PowerShell, `D:\source\drokian\passman`):

    ```powershell
    git fetch origin
    git checkout <branch-name>
    ```

2. Derleme ve testler / Build and tests (repository root):

    ```powershell
    dotnet build
    dotnet test
    ```

    Beklenen / Expected: `Build succeeded. 0 Warning(s) 0 Error(s)` and `Passed! - Failed: 0, Passed: <N>`

3. Elle denenecekler / Manual checks:

    | Adım / Step | Beklenen / Expected |
    | --- | --- |
    | <!-- --> | <!-- --> |

**Sık sorunlar / Common problems:**

| Belirti / Symptom | Çözüm / Fix |
| --- | --- |
| <!-- --> | <!-- --> |

## Checklist

- [ ] `dotnet build` and `dotnet test` pass locally
- [ ] Tests added for new behavior
- [ ] `docs/` updated if this touches cryptography or the vault format
- [ ] Turkish translation under `docs/tr/` updated (or noted above)
- [ ] No code or dependency that adds network access
- [ ] No development plans or roadmap details in the code, docs or this description
