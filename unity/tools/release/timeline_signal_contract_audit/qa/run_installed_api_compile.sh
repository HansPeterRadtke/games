#!/usr/bin/env bash
set -euo pipefail
# MCP_PROJECT:owner-20261101-unity3d-newchat
root="$(cd "$(dirname "$0")" && pwd)"
scratch="$(mktemp -d /data/tmp/hpr-timeline-signal-realapi.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
for version in 2022.3.22f1 6000.6.8f1;do
 modules="/data/apps/Unity/Hub/Editor/$version/Editor/Data/Managed/UnityEngine"
 for name in UnityEditor.CoreModule UnityEngine.CoreModule UnityEngine.DirectorModule UnityEngine.IMGUIModule UnityEngine.JSONSerializeModule;do
  test -s "$modules/$name.dll" || { echo "Missing actual Unity library: $version $name";exit 2; }
 done
 echo "ORIGINAL_TIMELINE_SIGNAL_TOOL_REAL_INSTALLED_UNITY_API_COMPILE=$version"
 DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_HOME="$scratch" \
 dotnet build "$root/CompileAgainstInstalledEditor.csproj" \
 -p:UnityModules="$modules" -p:BaseIntermediateOutputPath="$scratch/obj-$version/" \
 -p:OutputPath="$scratch/bin-$version/" --verbosity quiet
 test -s "$scratch/bin-$version/CompileAgainstInstalledEditor.dll"
done
echo 'PRIVATE_TIMELINE_SIGNAL_EDITOR_CODE_COMPILED_AGAINST_TWO_REAL_UNITY_DLL_SETS_NOT_NATIVE_EDITOR_IMPORT'
