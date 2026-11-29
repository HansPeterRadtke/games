#!/usr/bin/env bash
set -euo pipefail
# MCP_PROJECT:owner-20261101-unity3d-newchat
root="$(cd "$(dirname "$0")" && pwd)"
scratch="$(mktemp -d /data/tmp/hpr-timeline-abi-readonly.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
install="/data/apps/Unity/Hub/Editor/2022.3.22f1/Editor/Data/Resources/PackageManager/ProjectTemplates/libcache/com.unity.template.3d-8.1.3/ScriptAssemblies/Unity.Timeline.dll"
test -s "$install"
DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_HOME="$scratch" \
 dotnet build "$root/InspectInstalledTimelineApi.csproj" \
 -p:BaseIntermediateOutputPath="$scratch/obj/" \
 -p:OutputPath="$scratch/bin/" --verbosity quiet
dll="$(find "$scratch/bin" -type f -name InspectInstalledTimelineApi.dll -print -quit)"
test -s "$dll"
dotnet "$dll" "$install"
api="/data/apps/Unity/Hub/Editor/6000.6.8f1/Editor/Data/Resources/PackageManager/BuiltInPackages/com.unity.timeline/Runtime/Unity.Timeline.api"
test -s "$api"
python3 - "$api" <<'PY'
import pathlib,sys
text=pathlib.Path(sys.argv[1]).read_text()
for name in ("public class SignalReceiver","GetReaction(SignalAsset",
             "public class SignalEmitter","public SignalAsset asset",
             "public class TimelineAsset","markerTrack { get; }",
             "GetRootTracks();","public abstract class TrackAsset",
             "GetMarkers();","GetChildTracks();"):
    assert name in text,name
print("ACTUAL_INSTALLED_UNITY6_TIMELINE66_PUBLIC_API_TEXT_SOURCE_SIGNATURES_PASS")
print("NOT_UNITY_EDITOR_IMPORT_OR_RUNTIME_SIGNAL_ACCEPTANCE")
PY
