# Plan 001: Initialize Git, open-source license, SemVer versioning, and GitHub repo

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md` — unless a reviewer dispatched you and told you they
> maintain the index.
>
> **Drift check (run first)**: This workspace had no `.git` directory when
> planned. Verify `Test-Path .git` is `False` before running `git init`. If a
> `.git` directory already exists, STOP and confirm with the operator before
> rewriting remotes or history.

## Status

- **Priority**: P1
- **Effort**: S
- **Risk**: LOW
- **Depends on**: none
- **Category**: dx
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

The project currently has no Git repository, no `.gitignore`, no open-source license, and no versioning policy beyond hardcoded `"0.1.0"` / `1` in `BuildTool.cs`. Without version control, none of the remaining refactor/bugfix plans can use safe branches, drift checks, or rollbacks, and initializing Git without a Unity-specific `.gitignore` risks committing gigabytes of `unity/Library/`, APKs, and local workstation Codex logs (`art/logs/*.log`, ~2.1 MB). Establishing the repository, license, versioning doc, and public GitHub remote first gives every subsequent plan a clean baseline commit.

## Current state

- Workspace root: `c:\Users\gduplessy\code\last shelter upgrade`
  - No `.git/`, `.gitignore`, `.gitattributes`, or `LICENSE` file exists.
  - Untracked generated/heavy directories that MUST be ignored:
    - `unity/Library/`, `unity/Temp/`, `unity/Obj/`, `unity/Build/`, `unity/Builds/`, `unity/Logs/`, `unity/UserSettings/`, `unity/.utmp/`, `unity/*.csproj`, `unity/*.sln`
    - `Builds/` (`AshfallVanguard.apk`, ~119.7 MB)
    - `logs/` (`build.log`, `setup.log`, `tests.log`, `tests.xml`)
    - `art/logs/` (94 Codex logs totaling ~2.1 MB containing local workstation paths)
    - `art/raw/` (raw unresized Codex PNGs)
    - `tools/**/bin/`, `tools/**/obj/`
- Current version strings in `unity/Assets/Game/Scripts/Editor/BuildTool.cs:98-99`:
  ```csharp
  PlayerSettings.bundleVersion = "0.1.0";
  PlayerSettings.Android.bundleVersionCode = 1;
  ```
- Mixed line endings currently exist (`GameBoot.cs` is LF; `SaveData.cs` and `BuildTool.cs` are CRLF).

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Check git absence | `Test-Path .git` | `False` |
| Check GitHub auth | `gh auth status` | Logged-in account printed, exit 0 |
| Check staged file list | `git status --short` | Only intended source/config/asset files staged (zero `Library/`, `Builds/`, `logs/`, `art/logs/`, `art/raw/`) |
| Check repo size | `git count-objects -vH` | Reasonable size (no APK/Library bloat) |

## Scope

**In scope**:
- `.gitignore` (create)
- `.gitattributes` (create)
- `LICENSE` (create — code license chosen by operator; default MIT if confirmed)
- `LICENSE-ART.md` (create — optional art license if operator chooses split MIT + CC BY 4.0)
- `VERSION` (create — single source of truth for SemVer, initialized to `0.1.0`)
- `CHANGELOG.md` (create — Keep a Changelog skeleton for `0.1.0`)
- Local Git repo initialization + initial commit + `v0.1.0` annotated tag + public GitHub push via `gh`

**Out of scope**:
- Do NOT edit any C# source files under `unity/Assets/Game/Scripts/` (version reading in `BuildTool.cs` is handled in `plans/015-android-release-signing-and-scripts.md`).
- Do NOT delete local files in `Builds/`, `logs/`, `art/logs/`, or `art/raw/` — simply ignore them via `.gitignore`.
- Do NOT commit any `.env`, `.keystore`, `.jks`, or credential files.

## Git workflow

- Default branch: `main`
- Commit convention to adopt across all future plans: Conventional Commits (`feat:`, `fix:`, `perf:`, `refactor:`, `test:`, `docs:`, `chore:`).
- This plan explicitly includes creating and pushing the public GitHub repository because the operator requested it.

## Steps

### Step 1: Confirmed operator decisions

Confirmed by operator:
1. Code license: **MIT** (`LICENSE`, Copyright 2026 `punchDev Studios`).
2. Art assets license: **CC BY 4.0** (`LICENSE-ART.md` covering `unity/Assets/Game/Resources/Art/` and `art/source_user/`).
3. GitHub repository name: **`ashfall-vanguard`** (public).

**Verify**: Proceed directly to Step 2 with these confirmed values.

### Step 2: Create `.gitignore` and `.gitattributes`

Create `.gitignore` at the repo root covering Unity, .NET, Python, Android builds, and local art logs:

```gitignore
# Unity generated folders
unity/[Ll]ibrary/
unity/[Tt]emp/
unity/[Oo]bj/
unity/[Bb]uild/
unity/[Bb]uilds/
unity/[Ll]ogs/
unity/[Uu]ser[Ss]ettings/
unity/.utmp/
unity/.vs/
unity/.idea/
unity/*.csproj
unity/*.sln
unity/*.userprefs
unity/*.pidb
unity/*.booproj
unity/*.svd
unity/*.pdb
unity/*.mdb
unity/*.opendb
unity/*.VC.db
unity/MemoryCaptures/
unity/Recordings/

# Builds, logs, and raw/generated local art scratch
Builds/
logs/
art/logs/
art/raw/

# .NET tools
tools/**/bin/
tools/**/obj/

# Python
__pycache__/
*.pyc
.venv/

# Keystores & secrets (never commit)
*.keystore
*.jks
*.p12
.env
.env.*

# OS
.DS_Store
Thumbs.db
```

Create `.gitattributes` enforcing consistent LF line endings for text/code/Unity YAML and binary handling for PNGs/fonts:

```gitattributes
* text=auto eol=lf
*.cs text eol=lf
*.shader text eol=lf
*.json text eol=lf
*.asmdef text eol=lf
*.csproj text eol=lf
*.py text eol=lf
*.sh text eol=lf
*.ps1 text eol=crlf
*.md text eol=lf
*.unity text eol=lf
*.asset text eol=lf
*.mat text eol=lf
*.meta text eol=lf
*.png binary
*.jpg binary
*.ttf binary
```

**Verify**: `Test-Path .gitignore; Test-Path .gitattributes` → both print `True`.

### Step 3: Create `LICENSE`, `VERSION`, and `CHANGELOG.md`

1. Write `LICENSE` with the confirmed license text and copyright year (`2026`) + holder name. If split art licensing was chosen, write `LICENSE-ART.md` (CC BY 4.0 summary/link covering `unity/Assets/Game/Resources/Art/` and `art/source_user/`).
2. Create `VERSION` containing exactly `0.1.0` (single line, LF).
3. Create `CHANGELOG.md` following Keep a Changelog with an `[Unreleased]` section and `[0.1.0] - 2026-12-11` baseline entry noting initial open-source release (Unity 6000.6.0f1 Android portrait Lane Push + Boss Arena prototype).

**Verify**: `Get-Content VERSION` → prints `0.1.0`; `Test-Path LICENSE` → `True`.

### Step 4: Initialize Git and verify staged files contain zero secrets or build artifacts

Run:
```powershell
git init -b main
git add .
git status --short
```

Inspect `git status --short` carefully and verify:
- ZERO files under `unity/Library/`, `unity/Temp/`, `unity/Logs/`, `unity/.utmp/`, `Builds/`, `logs/`, `art/logs/`, `art/raw/`, or `tools/**/bin/` are staged.
- ZERO `.keystore`, `.jks`, or `.env` files are staged.

**Verify**: `(git diff --cached --name-only | Select-String -Pattern '^(unity/(Library|Temp|Logs|\.utmp)|Builds/|logs/|art/(logs|raw)/)|\.apk$|\.keystore$').Count` → `0`.

### Step 5: Create initial commit, tag `v0.1.0`, and publish to GitHub via `gh`

Run:
```powershell
git commit -m "chore: initial open-source release (v0.1.0)"
git tag -a v0.1.0 -m "Ashfall Vanguard v0.1.0"
gh repo create ashfall-vanguard --public --source=. --remote=origin --push --description "Original post-apocalyptic mobile shooter & boss arena built in Unity 6 (URP 2D)"
git push origin v0.1.0
```

**Verify**: `gh repo view --json url,visibility` → prints public repo URL; `git log --oneline -1` → shows initial commit; `git tag -l` → includes `v0.1.0`.

## Test plan

- Verify no ignored/sensitive files leaked into commit history:
  `git ls-tree -r --name-only HEAD | Select-String -Pattern '(Library|Builds|art/logs|art/raw|\.apk|\.keystore)'` → empty output.
- Verify `gh repo view --json visibility` reports `PUBLIC`.

## Done criteria

- [ ] `.git` initialized on `main` with initial commit and `v0.1.0` annotated tag
- [ ] `.gitignore`, `.gitattributes`, `LICENSE`, `VERSION`, and `CHANGELOG.md` committed
- [ ] Zero files from `unity/Library/`, `Builds/`, `logs/`, `art/logs/`, `art/raw/`, or keystores in `git ls-tree -r --name-only HEAD`
- [ ] Public GitHub repo created and pushed (`main` + `v0.1.0`)
- [ ] `plans/README.md` status row updated to `DONE` (and baseline SHA noted)

## STOP conditions

Stop and report back if:
- `.git` already exists in the workspace or a parent directory.
- `gh auth status` fails or is not logged into the expected GitHub account.
- Any file over 50 MB appears in `git diff --cached --name-only` (GitHub warns at 50 MB and rejects at 100 MB; check PNG sizes before committing).
- The operator has not yet confirmed the license choice or repository name.

## Maintenance notes

- After this plan lands, all subsequent plans (`002`–`019`) can use feature branches (`advisor/NNN-<slug>`) and run `git diff --stat <baseline-sha>..HEAD` for drift checks.
- Note that `unity/Assets/Game/Resources/Art/` currently holds ~189 MB of PNGs (individual PNGs are 0.06–3.7 MB, well under GitHub's 100 MB per-file limit, though repo clone size will shrink significantly after `plans/011-shrink-apk-textures-and-sfx-leak.md` deletes dead `bg_*` textures). Consider Git LFS if future art packs grow much larger.
