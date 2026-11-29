#!/usr/bin/env bash
set -euo pipefail
# MCP_PROJECT:owner-20261101-unity3d-newchat
# Test compile against actual installed API assemblies without starting Unity.
# An assembly compilation is NOT a native Editor, import, or buyer workflow test.
root="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
source="$root/../Assets/HPRPrefabOverrideRisk/Editor/HprPrefabOverrideRiskGate.cs"
scratch="$(mktemp -d /data/tmp/unity-prefab-real-assembly.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
versions=(2022.3.22f1 6000.6.8f1)
for version in "${versions[@]}"; do
    modules="${UNITY_INSTALL_ROOT:-/data/apps/Unity/Hub/Editor}/$version/Editor/Data/Managed/UnityEngine"
    test -s "$modules/UnityEditor.CoreModule.dll" || { echo "UNAVAILABLE_EDITOR_ASSEMBLIES $version" >&2;exit 4; }
    for m in UnityEngine.CoreModule UnityEngine.IMGUIModule UnityEngine.JSONSerializeModule UnityEngine.PhysicsModule; do
        test -s "$modules/$m.dll" || { echo "UNAVAILABLE_MODULE $m $version" >&2;exit 4; }
    done
    echo "INSTALLED_EDITOR_API_COMPILE_VERSION=$version"
    DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
    DOTNET_CLI_HOME="$scratch" dotnet build "$root/CompileAgainstInstalledEditor.csproj" \
      -p:CandidateSource="$source" -p:CandidateNativeQA="$root/HprPrefabOverrideRiskNativeQa.cs"       -p:CandidateSample="$root/HprOverrideQaBehaviour.cs" -p:UnityModules="$modules" \
      -p:BaseIntermediateOutputPath="$scratch/obj-$version/" \
      -p:OutputPath="$scratch/bin-$version/" --verbosity quiet
    test -s "$scratch/bin-$version/CompileAgainstInstalledEditor.dll"
done
printf '%s\n' 'REAL_INSTALLED_ASSEMBLIES_SOURCE_COMPILE_PASS_BOTH_VERSIONS' 'NOT_A_NATIVE_UNITY_EDITOR_RUN_OR_BUYER_ACCEPTANCE'
