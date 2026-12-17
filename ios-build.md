# Ashfall Vanguard iPhone build for a macOS agent

**Goal** — Build the game from this checkout, sign it for development, install it on the owner's physical iPhone, launch it and verify the menu and gameplay. Carry out each available step, fix build issues at their source and retry. A generated Xcode project alone is an intermediate result.

Use the owner's existing tools, accounts and device. Ask only for actions you cannot perform, such as an Apple sign-in, license acceptance, phone unlock, trust prompt or a choice among multiple teams or phones. Keep credentials in Xcode and Keychain. Preserve existing changes, signing identities and game saves. Do not publish, submit to TestFlight, buy a membership or push changes without a separate request.

## 1. Check the source and Mac

Work at the repository root in one Bash session. Read [AGENTS.md](AGENTS.md). For the initial handoff, use branch `t3/game-icon-ios-planning` from [gduplessy/ashfall-vanguard](https://github.com/gduplessy/ashfall-vanguard). If this file has since reached the requested branch, use that checkout. Avoid switching over local edits. Use a separate clean clone if needed.

```bash
set -o pipefail
root="$(git rev-parse --show-toplevel)"
cd "$root"
git status --short --branch
git rev-parse HEAD
sw_vers
uname -m
df -h .
version="$(awk '/^m_EditorVersion: / {print $2}' unity/ProjectSettings/ProjectVersion.txt)"
export UNITY_EXE="${UNITY_EXE:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
printf 'Unity %s at %s\n' "$version" "$UNITY_EXE"
xcode-select -p
xcodebuild -version
xcrun --sdk iphoneos --show-sdk-version
mkdir -p logs Builds
```

- Install or locate full Xcode with iOS support. Prefer Xcode 26 or newer compatible with the Mac and phone. If Command Line Tools or another Xcode is selected, set `export DEVELOPER_DIR=/Applications/Xcode.app/Contents/Developer` for this session. Complete first launch and recheck the SDK. If Xcode is missing, use Apple's official distribution and the owner's existing account.
- Use the exact editor in `ProjectVersion.txt`, currently **6000.7.0f1**, revision `ea2b73bb28cf`. Install **iOS Build Support**. With the [Unity CLI](https://docs.unity.com/en-us/unity-cli/use-unity-cli), use `unity install "$version" -m ios` for a missing editor or `unity install-modules -e "$version" -m ios` for a missing module. Otherwise use Unity Hub's Installs panel or the [Hub 3 CLI](https://docs.unity.com/en-us/hub/use-hub-cli). Locate any custom install path and correct `UNITY_EXE`. Verify the editor is activated.
- Only one Unity process can use this project. Preserve any open editor work. The scene, materials, packages and icons are checked in. Skip `BuildTool.Setup`, which recreates the scene. No Android SDK or art regeneration is needed.

## 2. Test and export

Use the existing bundle ID and version unless the owner has already specified overrides. The default ID is `com.punchdev.vanguard`, version comes from `VERSION`, and `IOS_BUILD_NUMBER` defaults to 1. The export targets iPhone, iOS 16+, portrait, IL2CPP and Metal. This is a device build.

Run the simulation tests if .NET 10 is available. A missing .NET SDK does not block Unity. Run Unity jobs sequentially. Inspect the XML for actual test counts and failures. Resolve compilation or test errors and rerun affected steps.

```bash
if command -v dotnet >/dev/null && dotnet --list-sdks | grep -q '^10\.'; then
  dotnet test tools/sim-tests/sim-tests.csproj
fi
"$UNITY_EXE" -batchmode -nographics -projectPath "$root/unity" -buildTarget iOS \
  -runTests -testPlatform EditMode -testResults "$root/logs/ios-editmode.xml" \
  -logFile "$root/logs/ios-editmode.log"
head -n 2 logs/ios-editmode.xml
```

Preserve any hand-edited Xcode work before regenerating `Builds/iOS`. Run the [export script](tools/build-ios.sh). Check its exit status, the **current run's** success line and the generated project before proceeding.

```bash
bash tools/build-ios.sh
grep -F '[Ashfall] iOS export Succeeded' logs/build-ios.log
project="$root/Builds/iOS/Unity-iPhone.xcodeproj"
test -s "$project/project.pbxproj"
xcodebuild -list -project "$project"
xcodebuild -project "$project" -scheme Unity-iPhone -showdestinations
```

For failures, inspect the first actionable error in `logs/build-ios.log` and `~/Library/Logs/Unity/Editor.log`. Fix durable project changes in [BuildTool.cs](unity/Assets/Game/Scripts/Editor/BuildTool.cs) or the underlying assets. Regenerate after changes. Keep the Android settings, save fields and URP constraints in AGENTS.md intact.

## 3. Build for the phone

Use [Xcode command-line tools](https://developer.apple.com/documentation/xcode/xcode-command-line-tool-reference) or the host's configured device tools. Inspect the connected devices and available development identities locally.

```bash
xcrun devicectl list devices
security find-identity -v -p codesigning
```

Use the owner's connected, trusted iPhone. Enable Developer Mode if prompted. Use the existing development team from Xcode's Accounts or Signing & Capabilities. A [Personal Team](https://developer.apple.com/help/account/basics/about-your-developer-account) can test on a personal device. Do not guess the team ID from a certificate hash.

Set **IOS_TEAM_ID** to that team's ID, **IOS_UDID** to the physical iPhone ID from Xcode's destinations, and **IOS_DEVICE** to the matching CoreDevice identifier from `devicectl`. The identifiers can differ. These are local shell variables. If signing or the phone is unavailable, run the unsigned fallback below while resolving the blocker.

```bash
derived="$root/Builds/DerivedData-iPhone"
xcodebuild -project "$project" -scheme Unity-iPhone -configuration Debug \
  -destination "platform=iOS,id=${IOS_UDID:?select the iPhone}" \
  -derivedDataPath "$derived" -allowProvisioningUpdates \
  DEVELOPMENT_TEAM="${IOS_TEAM_ID:?select the team}" CODE_SIGN_STYLE=Automatic \
  build 2>&1 | tee "$root/logs/ios-device.log"
```

Require a successful exit and `** BUILD SUCCEEDED **`. If automatic signing needs the intended phone registered, use Xcode's device registration flow with the authorized team. If the bundle ID is unavailable, use a stable owner-approved `IOS_BUNDLE_ID` for local testing, export again and rebuild. Changing the ID creates a separate app and save container. Never uninstall an existing copy to work around signing.

**Unsigned fallback** — Run this only if device signing is blocked. It verifies compilation and linking. It cannot prove installation or launch. Resume the signed build once the blocker clears.

```bash
xcodebuild -project "$project" -scheme Unity-iPhone -configuration Debug \
  -destination 'generic/platform=iOS' -derivedDataPath "$root/Builds/DerivedData-unsigned" \
  CODE_SIGNING_ALLOWED=NO build 2>&1 | tee "$root/logs/ios-unsigned.log"
```

## 4. Verify, install and launch the signed app

Use the signed build only. Match the built app by bundle ID so a renamed product or another app cannot be selected. Use the host's required device tooling where applicable. Otherwise run this Bash function with the phone unlocked.

```bash
install_ashfall() {
  local app id expected="${IOS_BUNDLE_ID:-com.punchdev.vanguard}"
  for app in "${derived:?signed build required}"/Build/Products/Debug-iphoneos/*.app; do
    [[ -f "$app/Info.plist" ]] || continue
    id="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$app/Info.plist")" || return 1
    [[ "$id" == "$expected" ]] || continue
    codesign --verify --deep --strict --verbose=2 "$app" || return 1
    xcrun devicectl device install app --device "${IOS_DEVICE:?select the iPhone}" "$app" || return 1
    xcrun devicectl device process launch --device "$IOS_DEVICE" "$id" || return 1
    printf 'Launched %s from %s\n' "$id" "$app"
    return 0
  done
  echo "No matching signed app found for $expected" >&2
  return 1
}
install_ashfall
```

If the installed Xcode exposes different flags, consult `xcrun devicectl help` or use Xcode's Run action on the same device. Resolve trust, signing or crash errors and retry. Collect the device console or crash report if the app exits.

## 5. Confirm the result

- Verify the Vex Home Screen icon and a responsive portrait menu. Check the safe area, map, formation, touch steering, ability taps and pause/resume. Check for magenta sprites or broken glow on Metal.
- Use a test save or an owner-approved session for progression changes. Check the battle report and persistence after relaunch when possible. See the [device checklist](docs/IOS.md). Mark anything you could not observe as unverified.
- Report the Git SHA, Unity and Xcode versions, iOS SDK, bundle ID, device model and OS, test counts, signed or unsigned build result, app path, install, launch and observed gameplay separately. Include relevant log paths and any source changes. Redact device identifiers and account details.
- If blocked, finish independent checks and state the exact remaining owner action and the command to resume. Keep generated builds and logs local.
