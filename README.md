<div align="center">

# ASHFALL VANGUARD

**Hold the line. Burn the horde.**

A portrait squad-tactics shooter for Android. March three hero-led squads up a burning highway, pick your gates, chain your ultimates, and drop bosses in real-time arena fights.

![Unity 6000.7](https://img.shields.io/badge/Unity-6000.7.0f1-black?logo=unity)
![Android](https://img.shields.io/badge/Android-ARM64%20·%20Vulkan%20·%20120%20Hz-3ddc84?logo=android&logoColor=white)
![.NET 10](https://img.shields.io/badge/.NET-10-512bd4)
![License](https://img.shields.io/badge/code-MIT-orange)

<img src="docs/media/menu.jpg" width="19%" alt="Main menu"> <img src="docs/media/map.jpg" width="19%" alt="Horde map"> <img src="docs/media/formation.jpg" width="19%" alt="Formation"> <img src="docs/media/lane.jpg" width="19%" alt="Lane battle"> <img src="docs/media/arena.jpg" width="19%" alt="Boss arena">

<sub>Menu · Horde map · Prepare march · Lane push · Boss arena</sub>

</div>

---

## The game in 30 seconds

| Step | What you do |
|---|---|
| **Horde map** | Pick the next of 40 zones across 8 sectors. Every 5th zone is a boss. Endless mode unlocks for high-score runs. |
| **Prepare march** | Build 3 squads: assign a hero, a troop type and a squad size against the enemy intel. Counters: **Brawler › Marksman › War Rig › Brawler** (+25% dmg). |
| **Lane push** | Steer the squad up the highway, shoot through `+` `−` `×` `FRENZY` `SHIELD` gates, break weapon crates (12 weapons, 7 tiers), rescue crews, chain barrels and fire hero ults. |
| **Boss arena** | Drag squads out of telegraphed slams, charges and sweeps, drop them on targets to focus fire, and grab supply drops. |
| **Report** | Survivors, wounded, fallen, MVP. Spend Scrap in the Armory; wounded troops heal between battles. |

Full design: [docs/DESIGN.md](docs/DESIGN.md).

## Quick start

For a Mac agent, follow [ios-build.md](ios-build.md) to build, sign, install and verify the game on an iPhone.

**Prerequisites:** Unity **6000.7.0f1** (Android + Windows modules), .NET **10** SDK, Python **3.10+**. Art generation also needs the Codex CLI.

```powershell
dotnet test tools/sim-tests/sim-tests.csproj
```

```powershell
& .\tools\preview.ps1
```

```powershell
& .\tools\build-android.ps1
```

| Command | What it does |
|---|---|
| `dotnet test tools/sim-tests/sim-tests.csproj` | Pure C# sim tests, under 2 s, no Unity needed |
| `.\tools\preview.ps1` | Builds and opens the portrait Windows preview (drag or WASD to steer) |
| `.\tools\build-android.ps1` | Builds the APK and installs it over (wireless) adb. `-NoInstall` to skip, `-Release` for a Play Store AAB |
| `bash tools/build-ios.sh` | Exports an iPhone Xcode project on macOS. See the [iOS setup and test plan](docs/IOS.md). |
| `dotnet run --project tools/balance` | Campaign balance sweep |
| `.\tools\preview.ps1 -SkipBuild -Capture <name>` | Replays fixed input traces and records them with ffmpeg |
| `.\tools\preview.ps1 -SkipBuild -Capture crossing -LaneRoute Mixed -Height 1072` | Records a rescue and a collision in the [18-second lane trace](docs/PLAYTEST.md#roadblock-replays) |

<details>
<summary>Unity batch commands (EditMode tests, first-time setup)</summary>

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe' -batchmode -nographics -projectPath "$PWD\unity" -runTests -testPlatform EditMode -testResults "$PWD\logs\tests.xml" -logFile "$PWD\logs\tests.log"
```

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe' -batchmode -quit -nographics -projectPath "$PWD\unity" -executeMethod BuildTool.Setup
```

</details>

## How it's built

```
unity/Assets/Game/Scripts/
├── Sim/        Pure C# 9 rules: defs, campaign, battle models, progression. No UnityEngine.
├── Runtime/    Code-first uGUI + 2D: GameBoot → Menu / Map / Formation / Lane / Arena / Report
└── Editor/     BuildTool (scenes, materials, APK/AAB, iOS export, shots player), ArtPostprocessor
tools/          sim-tests · balance · build-android · build-ios · preview · blind-pair · gauntlet
art/            Codex art manifest + processing (trim, key, resize into Resources/Art)
```

- **Sim-first.** Everything that can be decided without a frame lives in `Ashfall.Sim`, so most logic is tested in about a second.
- **Code-first UI.** No prefabs to merge; screens are built in C# from `UIKit` helpers.
- **Phone-first.** Portrait 1280×2856, 48 dp touch targets, thumb-zone actions, pooled spawns, no per-frame allocations.

### Rules that keep it shipping

| Rule | Why |
|---|---|
| `Art.Lit` stays aliased to `Art.Unlit`; no `Light2D` | Lit sprites render magenta on some mobile GPUs; glow is faked with additive sprites |
| URP color grading stays **LDR**, HDR stays on | The HDR grading LUT breaks on mobile; HDR still drives bloom |
| Never rename `SaveData` / `ProgressionState` fields | Player saves are plain JSON; new fields go through `Sanitize()` |
| Restore `Time.timeScale = 1` on screen clear | Hit-stop must never unpause a paused game |
| Deploy with the SDK `adb.exe`, `force-stop` before relaunch | Avoids dropped wireless devices and Unity init-once crashes |

Details for contributors and agents: [AGENTS.md](AGENTS.md).

## Gauntlet loops

The game is improved in rounds. A builder changes one area, then a separate reviewer with no shared context compares the result **blind** against real shipped games and must pick one. A change that loses to its own previous version is reverted. Loop until we win. The method follows the [Claude of Duty](https://github.com/mshumer/Claude-of-Duty) and [Gauntlet Loop](https://somethingbig.ai/gauntlet-loop) approaches.

| Loop | Judges | Tooling |
|---|---|---|
| **Gameplay** | 8-second video windows: steering, gates, squad growth, boss warnings | `tools/preview.ps1`, `tools/blind-pair.ps1`, [docs/PLAYTEST.md](docs/PLAYTEST.md) |
| **Visual** | Phone-scale stills per lane: front-end, lane battle, boss arena, HUD + VFX | `tools/gauntlet/gauntlet.py` (shots player, blind A/B, auto-revert, progress page) |

```powershell
python tools/gauntlet/gauntlet.py capture --tag r000
```

```powershell
python tools/gauntlet/gauntlet.py prep --inplace
```

```powershell
python tools/gauntlet/gauntlet.py round --inplace
```

Reference footage and run artifacts stay local (`refs/`, `gauntlet-runs/` are git-ignored) and never ship in the game.

## License

Code: [MIT](LICENSE). Art: see [LICENSE-ART.md](LICENSE-ART.md). Original game: no names, characters or art from any existing title.

<div align="center"><sub>from <b>punchDev Studios</b></sub></div>
