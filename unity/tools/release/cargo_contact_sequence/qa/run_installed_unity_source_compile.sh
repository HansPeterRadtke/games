#!/usr/bin/env bash
set -euo pipefail
# MCP_PROJECT:owner-20261101-unity3d-newchat
root="$(cd "$(dirname "$0")" && pwd)"
scratch="$(mktemp -d /data/tmp/hpr-cargo-real-installed-unity.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
for version in 2022.3.22f1 6000.6.8f1;do
 modules="/data/apps/Unity/Hub/Editor/$version/Editor/Data/Managed/UnityEngine"
 for name in UnityEditor.CoreModule UnityEngine.CoreModule UnityEngine.PhysicsModule UnityEngine.IMGUIModule;do
   test -s "$modules/$name.dll" || { echo "Missing genuine installed $version managed Unity API module $name";exit 6; }
 done
 for flavor in Editor Runtime;do
   proj="$root/CompileAgainstInstalled$flavor.csproj"
   echo "ORIGINAL_CARGO_CONTACT_REAL_INSTALLED_API_COMPILE_VERSION=$version TARGET=$flavor"
   DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_HOME="$scratch" \
    dotnet build "$proj" -p:UnityModules="$modules" \
       -p:BaseIntermediateOutputPath="$scratch/obj-$version-$flavor/" \
       -p:OutputPath="$scratch/bin-$version-$flavor/" --verbosity quiet
   test -s "$scratch/bin-$version-$flavor/CompileAgainstInstalled$flavor.dll"
 done
done
echo 'ORIGINAL_CARGO_CONTACT_BOTH_UNITY2022_UNITY6_REAL_RUNTIME_EDITOR_DLL_SOURCE_COMPILATION_PASS_NOT_NATIVE_UNITY_IMPORT'
