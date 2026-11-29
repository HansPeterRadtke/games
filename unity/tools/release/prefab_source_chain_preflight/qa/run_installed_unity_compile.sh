#!/usr/bin/env bash
set -euo pipefail
# MCP_PROJECT:owner-20261101-unity3d-newchat
root="$(cd "$(dirname "$0")" && pwd)"
scratch="$(mktemp -d /data/tmp/hpr-prefab-source-realapi.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
install_root="/data/apps/Unity/Hub/Editor"
if test -n "$(printenv UNITY_INSTALL_ROOT || true)";then install_root="$(printenv UNITY_INSTALL_ROOT)";fi
for version in 2022.3.22f1 6000.6.8f1;do
 modules="$install_root/$version/Editor/Data/Managed/UnityEngine"
 for lib in UnityEditor.CoreModule UnityEngine.CoreModule UnityEngine.IMGUIModule UnityEngine.JSONSerializeModule;do
  test -s "$modules/$lib.dll" || { echo "MISSING_UNITY_API $version $lib" >&2;exit 4; }
 done
 echo "INSTALLED_UNITY_API_COMPILE=$version"
 DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_HOME="$scratch" dotnet build "$root/CompileAgainstInstalledEditor.csproj" -p:UnityModules="$modules" -p:BaseIntermediateOutputPath="$scratch/obj-$version/" -p:OutputPath="$scratch/bin-$version/" --verbosity quiet
 test -s "$scratch/bin-$version/CompileAgainstInstalledEditor.dll"
done
echo 'SOURCE_COMPILED_AGAINST_INSTALLED_UNITY_2022_AND_6_DLLS_NOT_NATIVE_ACCEPTANCE'
