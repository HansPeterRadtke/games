#!/usr/bin/env bash
set -euo pipefail
# MCP_PROJECT:owner-20261101-unity3d-newchat
root="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
source="$root/../Assets/HPRPlayableBindingAudit/Editor/HprPlayableBindingAudit.cs"
scratch="$(mktemp -d /data/tmp/unity-playable-api-compile.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
for v in 2022.3.22f1 6000.6.8f1; do
  modules="${UNITY_INSTALL_ROOT:-/data/apps/Unity/Hub/Editor}/$v/Editor/Data/Managed/UnityEngine"
  for lib in UnityEditor.CoreModule UnityEngine.CoreModule UnityEngine.DirectorModule UnityEngine.IMGUIModule UnityEngine.JSONSerializeModule; do
    test -s "$modules/$lib.dll" || { echo "MISSING $v $lib" >&2; exit 4; }
  done
  echo "REAL_INSTALLED_API_COMPILATION=$v"
  DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
    DOTNET_CLI_HOME="$scratch" dotnet build "$root/CompileAgainstInstalledEditor.csproj" \
    -p:CandidateSource="$source" \
    -p:CandidateNativeQA="$root/HprPlayableBindingNativeQa.cs" \
    -p:CandidateNativeAsset="$root/HprBindingQaAsset.cs" -p:UnityModules="$modules" \
    -p:BaseIntermediateOutputPath="$scratch/obj-$v/" -p:OutputPath="$scratch/bin-$v/" --verbosity quiet
  test -s "$scratch/bin-$v/CompileAgainstInstalledEditor.dll"
done
echo 'REAL_SOURCE_CSHARP_BOTH_UNITY_API_ASSEMBLIES_COMPILE_PASS_NOT_EDITOR_INSTALL'
