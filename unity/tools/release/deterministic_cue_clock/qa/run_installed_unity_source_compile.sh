#!/usr/bin/env bash
set -euo pipefail
# MCP_PROJECT:owner-20261101-unity3d-newchat
here="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d /data/tmp/hpr-cue-clock-real-unity-api.XXXXXXXX)"
trap 'rm -rf -- "$work"' EXIT
for version in 2022.3.22f1 6000.6.8f1;do
 modules="/data/apps/Unity/Hub/Editor/$version/Editor/Data/Managed/UnityEngine"
 for name in UnityEngine.CoreModule UnityEngine.IMGUIModule UnityEditor.CoreModule;do
   test -s "$modules/$name.dll" || {
     echo "Missing actual installed Unity $version managed API $name"
     exit 7
   }
 done
 for target in Runtime Editor;do
   echo "HPR_CUE_CLOCK_REAL_INSTALLED_UNITY_API_COMPILE=$version/$target"
   DOTNET_CLI_HOME="$work" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 \
   dotnet build "$here/CompileAgainstInstalled$target.csproj" \
      -p:UnityModules="$modules" \
      -p:BaseIntermediateOutputPath="$work/obj-$version-$target/" \
      -p:OutputPath="$work/bin-$version-$target/" --verbosity quiet
   test -s "$work/bin-$version-$target/CompileAgainstInstalled$target.dll"
 done
done
echo "ORIGINAL_CUE_CLOCK_BOTH_REAL_UNITY2022_UNITY6_RUNTIME_AND_EDITOR_MANAGED_SOURCE_COMPILATION_PASS_NOT_NATIVE_IMPORT"
