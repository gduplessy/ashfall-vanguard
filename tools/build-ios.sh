#!/bin/bash
# Generate a device Xcode project. Signing stays local to Xcode.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
version="$(awk '/^m_EditorVersion: / { print $2 }' "$root/unity/ProjectSettings/ProjectVersion.txt")"
unity="${UNITY_EXE:-/Applications/Unity/Hub/Editor/$version/Unity.app/Contents/MacOS/Unity}"
project="$root/Builds/iOS/Unity-iPhone.xcodeproj"
log="$root/logs/build-ios.log"

fail() { echo "$*" >&2; exit 1; }
[[ "$(uname -s)" == Darwin ]] || fail "Run this script on macOS."
[[ -x "$unity" ]] || fail "Install Unity $version with iOS Build Support or set UNITY_EXE."
[[ -d "$(dirname "$unity")/../PlaybackEngines/iOSSupport" ]] ||
    fail "Add iOS Build Support to Unity $version in Unity Hub."
xcrun --sdk iphoneos --show-sdk-version || fail "Select a full Xcode installation with iOS support."
[[ ${IOS_BUILD_NUMBER-1} =~ ^[1-9][0-9]*$ ]] || fail "IOS_BUILD_NUMBER must be a positive integer."

mkdir -p "$root/logs" "$root/Builds"
echo "Exporting to $root/Builds/iOS (Unity log at $log)"
"$unity" -batchmode -nographics -quit -projectPath "$root/unity" \
    -buildTarget iOS -executeMethod BuildTool.BuildIOS -logFile "$log" ||
    fail "Unity export failed. See $log"
[[ -s "$project/project.pbxproj" ]] || fail "Missing Xcode project. See $log"
echo "Open $project in Xcode and select your signing team."
