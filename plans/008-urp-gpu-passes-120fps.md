# Plan 008: Trim non-essential URP GPU passes for 120 fps while preserving art direction

> **Executor instructions**: Follow this plan step by step. Run every
> verification command and confirm the expected result before moving to the
> next step. If anything in the "STOP conditions" section occurs, stop and
> report — do not improvise. When done, update the status row for this plan
> in `plans/README.md`.
>
> **Drift check (run first)**: Compare the "Current state" excerpts below
> against `unity/Assets/Game/Scripts/Runtime/GameBoot.cs`,
> `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`,
> `unity/Assets/Game/Scripts/Editor/BuildTool.cs`,
> `unity/Assets/Settings/Renderer2D.asset`, and
> `unity/Assets/Settings/UniversalRP.asset`.

## Status

- **Priority**: P1
- **Effort**: S
- **Risk**: LOW
- **Depends on**: `plans/001-git-opensource-versioning.md`
- **Category**: perf
- **Planned at**: pre-git working tree (no `.git` yet), 2026-12-11

## Why this matters

Targeting 120 fps at full native Pixel 11 Pro resolution gives an 8.33 ms total frame budget. Currently, `GameBoot.cs` enables 3-pass `SMAA High` on an orthographic 2D sprite game (contradicting `DESIGN.md:48` `"MSAA off (2D)"`), runs bicubic `Bloom.highQualityFiltering = true` plus `ChromaticAberration` and `FilmGrain` (none specified in `DESIGN.md`), spawns a dead `Global Light` (`Light2D`) even though `Art.cs:27-29` forces all sprites to `Unlit` (Tensor G5/PowerVR magenta workaround), forces global anisotropic filtering on flat 2D quads, and disables Vulkan Native RenderPass (`m_UseNativeRenderPass: 0`) while allocating an unused depth-stencil buffer (`m_UseDepthStencilBuffer: 1`). Removing these wasted passes reclaims substantial GPU bandwidth while keeping the signature Bloom + ACES + Color Grading + Vignette look intact.

## Current state

- Design constraint from `docs/DESIGN.md:47-48` (MUST honor):
  > `Post: bloom, color grading (teal shadows / sodium-orange highlights), vignette. ... Target: Pixel 11 Pro at 120 fps, Vulkan, native resolution, MSAA off (2D), max quality tier.`
- Hardware constraint from `unity/Assets/Game/Scripts/Runtime/Art.cs:27-29` (MUST honor):
  > `// Light2D-lit sprites render magenta on some mobile GPUs (seen on Tensor G5 / PowerVR).`
  > `// World sprites are unlit; lighting is faked with additive glow sprites.`
  > `Lit = Unlit;`
- Hardware constraint from `unity/Assets/Game/Scripts/Editor/BuildTool.cs:131` (MUST honor):
  > `urp.colorGradingMode = ColorGradingMode.LowDynamicRange; // HDR grading LUT misrenders on some mobile GPUs`
- `unity/Assets/Game/Scripts/Runtime/GameBoot.cs:50-82`:
  ```csharp
  var data = Cam.GetUniversalAdditionalCameraData();
  data.renderPostProcessing = true;
  data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
  data.antialiasingQuality = AntialiasingQuality.High;
  go.AddComponent<CameraRig>();

  var light = new GameObject("Global Light").AddComponent<Light2D>();
  ...
  bloom.threshold.Override(0.9f); bloom.intensity.Override(1.1f); bloom.scatter.Override(0.72f);
  bloom.tint.Override(new Color(1f, 0.85f, 0.7f)); bloom.highQualityFiltering.Override(true);
  ...
  var chroma = p.Add<ChromaticAberration>(true); chroma.intensity.Override(0.06f);
  var grain = p.Add<FilmGrain>(true); grain.type.Override(FilmGrainLookup.Thin1); grain.intensity.Override(0.12f);
  ```
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs:149-150`:
  ```csharp
  var global = FindAnyObjectByType<Light2D>();
  if (global && global.lightType == Light2D.LightType.Global) { global.intensity = 0.85f; global.color = new Color(0.85f, 0.88f, 1f); }
  ```
- `unity/Assets/Game/Scripts/Editor/BuildTool.cs:79,121`:
  ```csharp
  Mat("Lit", "Universal Render Pipeline/2D/Sprite-Lit-Default");
  ...
  QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
  ```
- `unity/Assets/Settings/Renderer2D.asset:28,46`:
  ```yaml
  m_UseNativeRenderPass: 0
  m_UseDepthStencilBuffer: 1
  ```
- `unity/Assets/Settings/UniversalRP.asset:82`:
  ```yaml
  m_UseFastSRGBLinearConversion: 0
  ```

## Commands you will need

| Purpose | Command | Expected on success |
|---|---|---|
| Unity EditMode tests | `& 'C:\Program Files\Unity\Hub\Editor\6000.6.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults logs/tests.xml` | Exit 0, `result="Passed"` |
| Android APK build | `& .\tools\build-android.ps1 -NoInstall` | Exit 0, APK generated cleanly |

## Scope

**In scope**:
- `unity/Assets/Game/Scripts/Runtime/GameBoot.cs`
- `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs` (only lines 9, 149–150 dead `Light2D` lookup)
- `unity/Assets/Game/Scripts/Editor/BuildTool.cs` (AF + remove unused `Lit.mat` creation)
- `unity/Assets/Game/Resources/Materials/Lit.mat` (delete with `.meta` after confirming zero references)
- `unity/Assets/Settings/Renderer2D.asset`
- `unity/Assets/Settings/UniversalRP.asset`

**Out of scope**:
- Do NOT remove `Bloom`, `Tonemapping` (ACES), `ColorAdjustments`, `ShadowsMidtonesHighlights`, or `Vignette` — those are part of the documented visual look in `DESIGN.md:47`.
- Do NOT disable `urp.supportsHDR` (`AdditiveGlow.shader` relies on HDR values > 1 driving Bloom!).
- Do NOT change `urp.colorGradingMode = ColorGradingMode.LowDynamicRange` (documented mobile GPU workaround).

## Git workflow

- Branch: `advisor/008-urp-gpu-passes-120fps`
- Commit: `perf(render): disable SMAA High, dead Light2D, global AF, and enable URP Native RenderPass`

## Steps

### Step 1: Clean up `GameBoot.cs` camera, dead `Light2D`, and excess post-processing

In `unity/Assets/Game/Scripts/Runtime/GameBoot.cs`:
1. Replace `data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.High;` with `data.antialiasing = AntialiasingMode.None;`.
2. Delete lines 56–59 (`new GameObject("Global Light").AddComponent<Light2D>()...`).
3. In `BuildPost()`:
   - Change `bloom.highQualityFiltering.Override(true);` to `bloom.highQualityFiltering.Override(false);` (bilinear upsampling instead of 9-tap bicubic).
   - Remove the `ChromaticAberration` and `FilmGrain` overrides (lines 79–80).
   - Keep `Bloom`, `Tonemapping`, `ColorAdjustments`, `ShadowsMidtonesHighlights`, and `Vignette` untouched.

In `unity/Assets/Game/Scripts/Runtime/LaneScreen.cs`:
- Remove lines 149–150 (`FindAnyObjectByType<Light2D>()`) and unused `using UnityEngine.Rendering.Universal;` on line 9.

**Verify**: `Select-String -Path unity/Assets/Game/Scripts/Runtime/*.cs -Pattern "Light2D"` → only dead `Fx.cs:20` (removed in Plan 012) and dead `BattleScreen.cs` (removed in Plan 016); zero matches in `GameBoot.cs` and `LaneScreen.cs`.

### Step 2: Update `BuildTool.cs`, delete dead `Lit.mat`, and enable mobile URP flags

1. Verify zero references to `Materials/Lit` in `unity/Assets/Game/Scripts/`:
   `Select-String -Path unity/Assets/Game/Scripts/**/*.cs -Pattern "Materials/Lit"` → should only match `BuildTool.cs:79`.
2. Remove `Mat("Lit", ...)` from `BuildTool.cs:79` and delete `unity/Assets/Game/Resources/Materials/Lit.mat` (and `.meta`).
3. Change `BuildTool.cs:121` from `AnisotropicFiltering.ForceEnable` to `AnisotropicFiltering.Disable` (and add `QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;` in `GameBoot.Awake` so runtime matches).
4. In `unity/Assets/Settings/Renderer2D.asset`:
   - Set `m_UseNativeRenderPass: 1` (line 28).
   - Set `m_UseDepthStencilBuffer: 0` (line 46) — note: test on device that ScreenSpaceOverlay uGUI `RectMask2D` / `Mask` still renders cleanly (overlay Canvas uses its own depth/stencil when needed; if stencil `Mask` on hero cards glitches before Plan 012 replaces it with `RectMask2D`, revert `m_UseDepthStencilBuffer` to `1` until Plan 012 lands).
5. In `unity/Assets/Settings/UniversalRP.asset`:
   - Set `m_UseFastSRGBLinearConversion: 1` (line 82).

**Verify**: Run Unity EditMode tests AND `& .\tools\build-android.ps1 -NoInstall` → both exit 0 with zero shader/asset warnings.

## Test plan

- Unity EditMode test suite + Android APK build succeed.
- On device (Pixel 11 Pro or Android emulator): verify Menu, Map, Formation, Lane, Arena, and Report render with Bloom glow, teal/orange grading, and vignette intact, zero magenta sprites, and smooth 120 fps pacing.

## Done criteria

- [ ] `AntialiasingMode.None`, `bloom.highQualityFiltering.Override(false)`, no `FilmGrain`/`ChromaticAberration`, and no `Global Light` (`Light2D`) in `GameBoot.cs`
- [ ] Dead `FindAnyObjectByType<Light2D>()` removed from `LaneScreen.cs`
- [ ] `AnisotropicFiltering.Disable` configured and unused `Resources/Materials/Lit.mat` removed
- [ ] `m_UseNativeRenderPass: 1` in `Renderer2D.asset` and `m_UseFastSRGBLinearConversion: 1` in `UniversalRP.asset`
- [ ] Unity EditMode tests and Android APK build exit 0
- [ ] `plans/README.md` status row updated to `DONE`

## STOP conditions

Stop and report back if:
- `Select-String` finds any live runtime reference to `Materials/Lit`.
- On-device visual check shows broken `Mask` clipping with `m_UseDepthStencilBuffer: 0` (keep `m_UseDepthStencilBuffer: 1` and note it for Plan 012).

## Maintenance notes

- Do NOT switch `urp.supportsHDR` to `false` without also rewriting `AdditiveGlow.shader` and bloom threshold; HDR is required for additive tracer/explosion bloom.
