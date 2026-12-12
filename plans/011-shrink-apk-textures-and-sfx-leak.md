# Plan 011: Shrink 119.7 MB APK & VRAM footprint (prune dead `bg_*`, optimize ASTC, unload stage maps, fix `Sfx.MakeLoop` leak)

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare the "Current state" excerpts below
> against `ArtPostprocessor.cs`, `Art.cs`, `GameBoot.cs`, `Sfx.cs`,
> `BuildTool.cs`, and `art/process.py`.

## Status

- **Priority**: P2
- **Effort**: M
- **Risk**: LOW
- **Depends on**: `plans/001-git-opensource-versioning.md`
- **Category**: perf
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

`Builds/AshfallVanguard.apk` is currently 119.7 MB — largely driven by `Resources/Art/`:
- 60 opaque stage backgrounds (`48 × lane_*` + `12 × arena_*`) import with `alphaIsTransparency = true`, `ASTC_5x5`, and `FilterMode.Trilinear` (despite having `mipmapEnabled = false`). Switching opaque backgrounds to `TextureImporterAlphaSource.None`, `ASTC_6x6` (or `8x8`), and `FilterMode.Bilinear` cuts stage texture size by ~30–60% with negligible visual loss on scrolling roads.
- 3 completely unreferenced `bg_highway.png`, `bg_plant.png`, `bg_street.png` (~9 MB raw / ~4.5 MB ASTC_4x4) and `app_icon.png` sit inside `Resources/Art/`, forcing Unity to pack them into the runtime Resources bundle.
- `Art._cache` retains every loaded stage `Sprite` forever without unloading prior stage textures when leaving a level, growing VRAM unboundedly over a session.
- `Art.RoundedRect` calls `t.Apply()` without `makeNoLongerReadable: true`, keeping duplicate CPU copies, and `Sfx.MakeLoop` allocates a temporary 6 s (~1.06 MB) `AudioClip` and never calls `Destroy(c)`.

## Current state

- `unity/Assets/Game/Scripts/Editor/ArtPostprocessor.cs:13-38`:
  ```csharp
  bool unit = name.StartsWith("troop_") || name.StartsWith("zombie_") || name.StartsWith("boss_") || name.StartsWith("crate_");
  bool big = name.StartsWith("bg_") || name == "keyart" || name == "map_bg";
  ...
  ti.alphaIsTransparency = true;
  ti.mipmapEnabled = unit || name.StartsWith("icon_");
  ti.filterMode = FilterMode.Trilinear;
  ...
  android.format = big ? TextureImporterFormat.ASTC_4x4 : TextureImporterFormat.ASTC_5x5;
  ```
- `unity/Assets/Game/Scripts/Runtime/Art.cs:9,101,107-129`:
  - `RoundedRect` line 101 calls `t.Apply();` instead of `t.Apply(false, true);`.
  - `StageMap` (`113, 116`) synchronously calls `Resources.Load<Sprite>("Art/" + pick)` and then `Get(_mapRoll.Value)` (which calls `Resources.Load` a second time and caches it permanently in `_cache`).
- `unity/Assets/Game/Scripts/Runtime/GameBoot.cs:104-110`: `Clear()` never releases previous stage background sprites.
- `unity/Assets/Game/Scripts/Runtime/Sfx.cs:71-80`:
  ```csharp
  static AudioClip MakeLoop(float len, Gen g)
  {
      var c = Make(len, g);
      var d = new float[c.samples]; c.GetData(d, 0);
      int fade = Rate / 2;
      for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[i] = d[i] * k + d[d.Length - fade + i] * (1 - k); }
      System.Array.Resize(ref d, d.Length - fade);
      var o = AudioClip.Create("loop", d.Length, 1, Rate, false); o.SetData(d, 0);
      return o;
  }
  ```
- `unity/Assets/Game/Scripts/Editor/BuildTool.cs:113`: loads `Assets/Game/Resources/Art/app_icon.png` by asset path (never loaded via `Resources.Load` at runtime).
- `unity/Assets/Game/Resources/Art/bg_highway.png`, `bg_plant.png`, `bg_street.png`: zero references in `Scripts/`.

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Verify dead `bg_*` refs | `Select-String -Path unity/Assets/Game/Scripts/**/*.cs -Pattern "bg_highway|bg_plant|bg_street"` | Zero matches |
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0 |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0, APK shrinks by ~20–35 MB |

## Scope

**In scope**:
- `unity/Assets/Game/Resources/Art/bg_highway.png`, `bg_plant.png`, `bg_street.png` (delete + `.meta`)
- `unity/Assets/Game/Resources/Art/app_icon.png` (move to `unity/Assets/Game/Icons/app_icon.png` + update `BuildTool.cs:113` and `art/process.py:95`)
- `unity/Assets/Game/Scripts/Editor/ArtPostprocessor.cs`
- `unity/Assets/Game/Scripts/Editor/BuildTool.cs` (update `app_icon.png` path + add menu/batch helper to reimport `Resources/Art` if needed)
- `unity/Assets/Game/Scripts/Runtime/Art.cs`
- `unity/Assets/Game/Scripts/Runtime/GameBoot.cs` (unload stage map on `Clear()`)
- `unity/Assets/Game/Scripts/Runtime/Sfx.cs`
- `art/process.py` (drop `bg_` rule + write `app_icon.png` to `unity/Assets/Game/Icons/app_icon.png`)

**Out of scope**:
- Do NOT regenerate art with Codex here (handled in `plans/019-codex-graphics-refresh.md`).
- Do NOT switch `SpriteMeshType.FullRect` to `Tight` here (handled in `plans/012-hud-subcanvases-pooling-and-batching.md`).

## Git workflow

- Branch: `advisor/011-shrink-apk-textures-and-sfx-leak`
- Commits: one for asset cleanup & `ArtPostprocessor`, one for `Art.cs`/`GameBoot.cs` stage unloading & `Sfx.MakeLoop` leak fix.

## Steps

### Step 1: Delete dead `bg_*` textures and move `app_icon.png` out of `Resources/`

1. Confirm zero C# references to `bg_highway`, `bg_plant`, `bg_street`.
2. Delete `bg_highway.png`, `bg_plant.png`, `bg_street.png` (and their `.meta` files) from `unity/Assets/Game/Resources/Art/`.
3. Move `unity/Assets/Game/Resources/Art/app_icon.png` (+ `.meta`) to `unity/Assets/Game/Icons/app_icon.png`.
4. Update `unity/Assets/Game/Scripts/Editor/BuildTool.cs:113` to load `"Assets/Game/Icons/app_icon.png"`.
5. Update `art/process.py:21,95`: remove `"bg_"` from `RULES` (and skip `bg_*` raw files if present), and output `app_icon.png` to `ROOT / "unity" / "Assets" / "Game" / "Icons" / "app_icon.png"` (creating parent dir).

**Verify**: `Test-Path unity/Assets/Game/Icons/app_icon.png` → `True`; `Test-Path unity/Assets/Game/Resources/Art/bg_street.png` → `False`.

### Step 2: Optimize `ArtPostprocessor.cs` for opaque stage maps and proper filtering

In `unity/Assets/Game/Scripts/Editor/ArtPostprocessor.cs`:
1. Classify textures cleanly:
   ```csharp
   bool unit = name.StartsWith("troop_") || name.StartsWith("zombie_") || name.StartsWith("boss_") || name.StartsWith("crate_");
   bool stage = name.StartsWith("lane_") || name.StartsWith("arena_");
   bool opaque = stage || name.StartsWith("hero_") || name == "keyart" || name == "map_bg";
   bool big = name == "keyart" || name == "map_bg";
   ```
2. Set:
   - `ti.alphaSource = opaque ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;`
   - `ti.alphaIsTransparency = !opaque;`
   - `ti.mipmapEnabled = unit || name.StartsWith("icon_");`
   - `ti.filterMode = ti.mipmapEnabled ? FilterMode.Trilinear : FilterMode.Bilinear;`
   - `ti.anisoLevel = 1;` (no anisotropic overhead on orthographic 2D)
   - Android format: `big ? TextureImporterFormat.ASTC_4x4 : stage ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_5x5;`
   - Max size: `big ? 2048 : stage ? 1536 : 1024;` (or `2048` for `boss_*` — `boss_*` max is 1309px so `2048` for `boss_`/`big`/`stage`, `1024` for `troop_`/`zombie_`/`hero_`/`crate_`/`icon_`).
3. Trigger a reimport of `Assets/Game/Resources/Art` via Unity batchmode (e.g., a temporary or reusable `[MenuItem("Ashfall/Reimport Art")]` method calling `AssetDatabase.ImportAsset("Assets/Game/Resources/Art", ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);`) so all `.meta` files update cleanly.

**Verify**: Check `unity/Assets/Game/Resources/Art/lane_01.png.meta` contains `alphaSource: 0` (`None`), `filterMode: 1` (`Bilinear`), and Android `textureFormat: 50` (`ASTC_6x6`).

### Step 3: Separate stage-map caching in `Art.cs`, fix `RoundedRect`, and unload on `GameBoot.Clear()`

In `unity/Assets/Game/Scripts/Runtime/Art.cs`:
1. Line 101 (`RoundedRect`): change `t.Apply();` to `t.Apply(false, true);` (frees CPU pixel copy after GPU upload).
2. Keep stage sprites (`lane_*`, `arena_*`) in a dedicated `static string _loadedStageName; static Sprite _loadedStageSprite;` instead of `_cache`:
   - In `StageMap(string baseName)`: if `_mapRoll.Key != baseName`, pick variant, load once (`Resources.Load<Sprite>("Art/" + pick) ?? Resources.Load<Sprite>("Art/" + baseName)`), unload previous `_loadedStageSprite` if different (`UnloadStageMap()`), store in `_loadedStageSprite`, and return it without double-loading.
   - Expose `public static void UnloadStageMap()` that calls `if (_loadedStageSprite != null) { var tex = _loadedStageSprite.texture; Resources.UnloadAsset(_loadedStageSprite); if (tex) Resources.UnloadAsset(tex); _loadedStageSprite = null; _loadedStageName = null; }`.
3. In `GameBoot.cs`: inside `ShowMenu()` and `ShowMap()` (after `Clear()` destroys the old screen referencing the stage sprite), call `Art.UnloadStageMap();` (keep the stage map alive during Formation → Battle → Report so there's zero reload stall within a single run!).

**Verify**: Inspect `Art.cs` and `GameBoot.cs` to confirm `StageMap` never puts stage plates into `_cache` and never calls `Resources.Load` twice for the same variant.

### Step 4: Fix native 1.06 MB `AudioClip` leak in `Sfx.MakeLoop`

In `unity/Assets/Game/Scripts/Runtime/Sfx.cs`:
- Extract `static float[] MakeSamples(float len, Gen g)` from `Make(float len, Gen g)`.
- Have `Make` wrap `MakeSamples` in `AudioClip.Create`.
- Rewrite `MakeLoop` to crossfade the `float[]` directly and call `AudioClip.Create("loop", ...)` ONCE — zero temporary `AudioClip` allocated or leaked!

**Verify**: Run Unity EditMode tests AND `& .\tools\build-android.ps1 -NoInstall` → exits 0; confirm APK size dropped significantly from the ~119.7 MB baseline.

## Test plan

- Unity EditMode test suite passes.
- Full Android APK build (`tools/build-android.ps1 -NoInstall`) passes and logs reduced APK MB size.
- Manual check on device/Editor: play Zone 1 → Return to Map → Zone 5 → Return to Map → verify stage backgrounds load cleanly, ambience loops seamlessly without click/leak, and `RoundedRect` UI panels render identically.

## Done criteria

- [ ] `bg_highway.png`, `bg_plant.png`, `bg_street.png` deleted; `app_icon.png` moved out of `Resources/`
- [ ] `ArtPostprocessor.cs` sets `AlphaSource.None`, `Bilinear` (when no mips), and `ASTC_6x6` on `lane_*`/`arena_*`, and all `.meta` files are reimported
- [ ] `Art.RoundedRect` calls `t.Apply(false, true)`; `Art.StageMap` avoids double-load and unloads previous stage textures on returning to Menu/Map
- [ ] `Sfx.MakeLoop` synthesizes directly into `float[]` without allocating/leaking a temporary `AudioClip`
- [ ] Unity EditMode tests and Android APK build exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- Reimporting `Resources/Art` fails or produces visual corruption on `lane_*` / `arena_*` textures.
- `Resources.UnloadAsset` produces a missing-sprite flicker because a screen still holds a reference to `_loadedStageSprite` (ensure `UnloadStageMap` runs AFTER `Clear()` destroys the screen, and only on `ShowMenu`/`ShowMap` transitions).

## Maintenance notes

- When `plans/019-codex-graphics-refresh.md` regenerates art and runs `python art/process.py`, the new `ArtPostprocessor.cs` rules will automatically apply `AlphaSource.None` + `ASTC_6x6` to all refreshed stage maps.
