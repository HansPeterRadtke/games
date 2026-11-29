#!/usr/bin/env bash
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d /data/tmp/hpr-git-identity-api.XXXXXXXX)"
trap 'rm -rf -- "$work"' EXIT
for version in 2022.3.22f1 6000.6.8f1; do
  modules="/data/apps/Unity/Hub/Editor/$version/Editor/Data/Managed/UnityEngine"
  for f in UnityEditor.CoreModule UnityEngine.CoreModule UnityEngine.IMGUIModule UnityEngine.JSONSerializeModule; do test -s "$modules/$f.dll"; done
  echo "ACTUAL_INSTALLED_UNITY_API=$version"
  DOTNET_CLI_HOME="$work" DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet build "$here/CompileAgainstInstalledEditor.csproj" -p:UnityModules="$modules" -p:BaseIntermediateOutputPath="$work/obj-$version/" -p:OutputPath="$work/bin-$version/" --verbosity quiet
  test -s "$work/bin-$version/CompileAgainstInstalledEditor.dll"
done
echo 'REAL_INSTALLED_UNITY_MANAGED_SOURCE_COMPILE_PASS_NOT_NATIVE_IMPORT'
