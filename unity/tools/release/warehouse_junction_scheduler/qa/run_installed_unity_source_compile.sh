#!/usr/bin/env bash
set -euo pipefail
# MCP_PROJECT:owner-20261101-unity3d-newchat
root="$(cd "$(dirname "$0")" && pwd)"
scratch="$(mktemp -d /data/tmp/hpr-amr-junction-realapi.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
for version in 2022.3.22f1 6000.6.8f1;do
  modules="/data/apps/Unity/Hub/Editor/$version/Editor/Data/Managed/UnityEngine"
  for api in UnityEditor.CoreModule UnityEngine.CoreModule UnityEngine.IMGUIModule UnityEngine.JSONSerializeModule;do
    test -s "$modules/$api.dll" || { echo "Missing installed source API $version $api";exit 6; }
  done
  for flavor in Editor Runtime;do
    proj="$root/CompileAgainstInstalledEditor.csproj"
    if test "$flavor" = Runtime;then proj="$root/CompileAgainstRuntimeSource.csproj";fi
    echo "ORIGINAL_AMR_SOURCE_COMPILING_REAL_INSTALLED_UNITY=$version TARGET=$flavor"
    DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_HOME="$scratch" \
      dotnet build "$proj" \
      -p:UnityModules="$modules" \
      -p:BaseIntermediateOutputPath="$scratch/obj-$version-$flavor/" \
      -p:OutputPath="$scratch/bin-$version-$flavor/" --verbosity quiet
    assembly=CompileAgainstInstalledEditor
    if test "$flavor" = Runtime;then assembly=CompileAgainstRuntimeSource;fi
    test -s "$scratch/bin-$version-$flavor/$assembly.dll"
  done
done
echo 'ORIGINAL_AMR_WAREHOUSE_JUNCTION_TWO_REAL_INSTALLED_UNITY_APIS_SOURCE_COMPILE_PASS_NOT_NATIVE_EDITOR_IMPORT'
