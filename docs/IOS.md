# Ashfall Vanguard on iPhone

For an automated handoff, give the Mac agent the [iPhone build runbook](../ios-build.md).

The first milestone is a signed build running on a physical iPhone. The export uses the same Main scene, C# simulation, touch controls, portrait UI and URP assets as Android. It targets iPhone only, iOS 16 or later, Metal and IL2CPP. The iOS deployment target is separate from the SDK version used to compile the app.

## First build on your Mac

1. Install Unity **6000.7.0f1** with **iOS Build Support** in Unity Hub and activate the editor. The version comes from `unity/ProjectSettings/ProjectVersion.txt`. No Android or Windows build module is needed.
2. Install full Xcode with iOS support, open it once to finish installing components, and select it under **Settings → Locations → Command Line Tools**. For App Store Connect, use [Apple’s current SDK requirements](https://developer.apple.com/support/upcoming-requirements/). Xcode 26 and the iOS 26 SDK or newer are required as of April 2026.
3. From the repository or extracted archive root, close any editor instance using this project and run the commands below. The first import can take several minutes.

```bash
bash tools/build-ios.sh
open Builds/iOS/Unity-iPhone.xcodeproj
```

4. In Xcode, sign in under **Settings → Accounts**. In the **Unity-iPhone** app target, open **Signing & Capabilities**, enable automatic signing and select your team. Connect and trust the iPhone, enable Developer Mode if prompted, choose it as the run destination, then press **Run**.

[A free Personal Team](https://developer.apple.com/help/account/basics/about-your-developer-account) works for testing on your device with periodic reprovisioning. Use Apple Developer Program membership for TestFlight or App Store distribution.

## Repeat builds

- Unity regenerates `Builds/iOS`. Keep permanent changes in the Unity project or a post-build step. See [Unity’s Xcode export process](https://docs.unity3d.com/6000.0/Documentation/Manual/iphone-BuildProcess.html).
- The bundle ID defaults to `com.punchdev.vanguard`. If your Apple team cannot register it, export with a unique ID you control. Keep it stable for subsequent installs. The version comes from `VERSION`. Increment the build number for each upload.
- For a nonstandard Hub path, set `UNITY_EXE` to the Unity binary inside `Unity.app/Contents/MacOS`. Inspect `logs/build-ios.log` if export fails.

```bash
IOS_BUNDLE_ID=com.example.ashfalltest IOS_BUILD_NUMBER=2 bash tools/build-ios.sh
```

## Device acceptance checklist

- Verify the Home Screen icon, portrait launch, menu, map and formation screens on a compact iPhone and a Dynamic Island model. Check top controls and the bottom gesture area.
- Play through a lane, boss and report. Check steering, simultaneous skill taps, pause and resume during hit-stop, backgrounding and audio recovery.
- Relaunch after a win and confirm local progress persists. The game uses PlayerPrefs and does not transfer Android saves.
- Inspect Metal rendering of sprites, glow, bloom and color grading. Check frame time, memory and thermals in a dense fight before promising 120 Hz. The game requests 120 fps, and the project currently leaves Apple's ProMotion option off.
- Before TestFlight, archive with the intended team and bundle ID. Validate icons, signing, privacy manifests and App Store Connect disclosures against the actual archive.
