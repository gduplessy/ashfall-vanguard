# Plan 006: Harden `SaveData.Load()` against corruption and guard `"New Campaign"` reset

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare "Current state" excerpts against
> `unity/Assets/Game/Scripts/Runtime/SaveData.cs`,
> `unity/Assets/Game/Scripts/Sim/ProgressionRules.cs` (from Plan 002), and
> `unity/Assets/Game/Scripts/Runtime/Screens.cs`.

## Status

- **Priority**: P1
- **Effort**: S
- **Risk**: LOW
- **Depends on**: `plans/002-fast-tests-and-savedata-coverage.md`
- **Category**: bug
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

`SaveData.Load()` calls `JsonUtility.FromJson<SaveData>(json)` with no `try/catch` and no null check on `Current` or `Current.heroes`. Any truncated write or schema corruption crashes `GameBoot.Awake()` on startup, permanently bricking the app until the player clears Android app storage. Additionally, slot validation accepts enemy/boss unit IDs (`Db.Units` instead of `Db.PlayerUnits`), unknown hero IDs crash `FormationScreen` (`Db.Heroes[sl.heroId]`), an empty `heroes` list crashes `heroes.Max(...)`, and `"New Campaign"` calls `PlayerPrefs.DeleteAll()` on a single accidental tap with no confirmation.

## Current state

- `unity/Assets/Game/Scripts/Runtime/SaveData.cs:30-43,118`:
  ```csharp
  public static void Load()
  {
      var json = PlayerPrefs.GetString(Key, "");
      Current = string.IsNullOrEmpty(json) ? NewGame() : JsonUtility.FromJson<SaveData>(json);
      if (Current.slots == null || Current.slots.Length != 3 || Current.slots.Any(s => s == null)) Current.ResetSlots();
      // JsonUtility writes null strings as "": normalize back, and drop heroes the save doesn't own.
      foreach (var s in Current.slots)
      {
          if (string.IsNullOrEmpty(s.heroId) || !Current.Has(s.heroId)) s.heroId = null;
          if (!Db.Units.ContainsKey(s.unitId ?? "")) s.unitId = "brawler";
      }
  }
  ...
  heroes.Add(new HeroSave { id = unlock, xp = heroes.Max(h => h.xp) });
  ```
- `unity/Assets/Game/Scripts/Runtime/Screens.cs:35-39,371`:
  ```csharp
  var reset = UI.Btn(root, "New Campaign", () =>
  {
      PlayerPrefs.DeleteAll(); SaveData.Load(); Sfx.I.Play("ui"); GameBoot.I.ShowMenu();
  }, UI.Style.Ghost, 30);
  ...
  heroName.text = hasHero ? Db.Heroes[sl.heroId].Name : "No hero";
  ```

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Fast CLI tests | `dotnet test tools/sim-tests/sim-tests.csproj` | Exit 0, all new sanitization tests pass |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Sim/ProgressionRules.cs` (add pure `Sanitize(...)` validation helper)
- `unity/Assets/Game/Scripts/Runtime/SaveData.cs` (wrap `FromJson` in `try/catch`, call `Sanitize`, add `SaveData.Reset()` using `PlayerPrefs.DeleteKey(Key)`)
- `unity/Assets/Game/Scripts/Runtime/Screens.cs` (add two-step or modal confirmation on `"New Campaign"` calling `SaveData.Reset()`)
- `unity/Assets/Game/Tests/Editor/ProgressionTests.cs` (add unit tests for sanitization and empty-heroes/bad-IDs edge cases)

**Out of scope**:
- Do NOT change the `PlayerPrefs` key `"ashfall.save.v1"` or JSON field names.

## Git workflow

- Branch: `advisor/006-harden-savedata-and-reset-confirm`
- Commit: `fix(save): harden SaveData loading and confirm New Campaign reset`

## Steps

### Step 1: Add pure `Sanitize` validation in `ProgressionRules.cs` and wire it into `SaveData.Load()`

1. In `unity/Assets/Game/Scripts/Sim/ProgressionRules.cs`, add a pure sanitization method that:
   - Clamps `cleared` to `[0, Campaign.LevelCount]`, `tier` to `[1, Db.MaxTier]`, and `brawler`/`marksman`/`rig` to `>= 0`.
   - Initializes `heroes` if null; removes null entries, duplicate IDs, or IDs not in `Db.PlayableHeroes`; clamps each `xp >= 0`. If `heroes.Count == 0`, restores starter heroes (`"vex"`, `"juno"`, `"brick"`).
   - Validates `slots`: if null, length != 3, or any entry null → resets slots; for each slot: clears `heroId` if null/empty/unowned/duplicate across slots; replaces `unitId` with `"brawler"` if not in `Db.PlayerUnits` (NOT `Db.Units`!); clamps `count` to `[0, min(Capacity, Available)]`.
   - Replaces `heroes.Max(h => h.xp)` in `ApplyBattleResult` with `heroes.Count > 0 ? heroes.Max(h => h.xp) : 0`.
2. In `SaveData.cs`:
   - Wrap `JsonUtility.FromJson<SaveData>(json)` in `try { Current = JsonUtility.FromJson<SaveData>(json) ?? NewGame(); } catch (Exception e) { Debug.LogWarning($"[SaveData] Corrupt save, resetting: {e.Message}"); Current = NewGame(); }`.
   - Call the sanitizer on `Current` right after deserialization.
   - Add `public static void Reset() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); Load(); }`.

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` → compiles cleanly.

### Step 2: Add confirmation dialog on `"New Campaign"` in `MenuScreen`

In `unity/Assets/Game/Scripts/Runtime/Screens.cs:35-39`:
- Replace the immediate `PlayerPrefs.DeleteAll()` handler with a confirmation overlay on `GameBoot.I.UiRoot` (matching the dim-backdrop modal pattern in `MapScreen.ShowSheet` at `Screens.cs:176-201`):
  - Dim full-screen overlay (`new Color(0, 0, 0, 0.72f)`) with a centered panel: title `"RESET CAMPAIGN?"`, body `"All cleared zones, troops, and hero XP will be lost."`, `"Cancel"` (`UI.Style.Secondary`) destroying the modal, and `"Reset"` (`UI.Style.Danger`) calling `SaveData.Reset(); Sfx.I.Play("ui"); GameBoot.I.ShowMenu();`.
- Confirm `PlayerPrefs.DeleteAll()` no longer appears anywhere in `Screens.cs`.

**Verify**: `Select-String -Path unity/Assets/Game/Scripts/Runtime/Screens.cs -Pattern "DeleteAll"` → zero matches.

### Step 3: Add unit tests in `ProgressionTests.cs`

Add tests covering:
- Null/empty `heroes` restores starter heroes (`vex`, `juno`, `brick`).
- Unknown hero ID (`"deleted_hero"`) and enemy unit ID (`"shambler"`, `"boss_matriarch"`) in slots are stripped/replaced with `"brawler"`.
- Duplicate hero assigned to two slots is deduplicated.
- Negative troop counts, out-of-range `cleared` (`-5`, `99`), and out-of-range `tier` (`0`, `99`) are clamped cleanly.
- `ApplyBattleResult` on Level 5 with empty hero list does not throw `InvalidOperationException`.

**Verify**: `dotnet test tools/sim-tests/sim-tests.csproj` AND Unity EditMode tests both exit 0 with all new tests passing.

## Test plan

- Automated unit tests in `ProgressionTests.cs` executed via `dotnet test` and Unity EditMode.
- Manual smoke test in Editor: tap `"New Campaign"`, tap `"Cancel"` (save preserved), tap `"New Campaign"` → `"Reset"` (only `"ashfall.save.v1"` cleared, menu refreshes to `0/20`).

## Done criteria

- [ ] `SaveData.Load()` catches malformed JSON and falls back to `NewGame()`
- [ ] `Sanitize` rejects enemy/boss `unitId`s, unknown/duplicate `heroId`s, null/empty `heroes`, and out-of-range fields
- [ ] `PlayerPrefs.DeleteAll()` is gone; `"New Campaign"` requires confirmation and calls `SaveData.Reset()` (`DeleteKey`)
- [ ] `dotnet test tools/sim-tests/sim-tests.csproj` and Unity EditMode tests both exit 0 with ≥ 5 new sanitization tests passing
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- `ProgressionRules.cs` from Plan 002 does not exist yet (complete Plan 002 first).
- Any existing `SaveData` JSON field name changes.

## Maintenance notes

- Whenever a new persistent field is added to `SaveData` (e.g., per-zone records in Plan 018), add its default/bounds check inside `ProgressionRules.Sanitize` so old saves migrate safely.
