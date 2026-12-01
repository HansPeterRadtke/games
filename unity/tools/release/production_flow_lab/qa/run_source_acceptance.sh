#!/usr/bin/env bash
set -euo pipefail
# MCP_PROJECT:owner-20261101-unity3d-newchat
# Launch only under an independently granted managed-job booking.
root="$(cd "$(dirname "$0")" && pwd)"
scratch="$(mktemp -d /data/tmp/hpr-production-flow-source.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_HOME="$scratch"
dotnet build "$root/ContractTests.csproj" -p:BaseIntermediateOutputPath="$scratch/core-obj/" -p:OutputPath="$scratch/core-bin/" --verbosity quiet
dotnet "$scratch/core-bin/ContractTests.dll"
for version in 2022.3.22f1 6000.6.8f1;do
 modules="/data/apps/Unity/Hub/Editor/$version/Editor/Data/Managed/UnityEngine"
 for api in UnityEditor.CoreModule UnityEngine.CoreModule UnityEngine.IMGUIModule UnityEngine.JSONSerializeModule;do
  test -s "$modules/$api.dll"
 done
 dotnet build "$root/CompileAgainstInstalledEditor.csproj" -p:UnityModules="$modules" -p:BaseIntermediateOutputPath="$scratch/obj-$version/" -p:OutputPath="$scratch/bin-$version/" --verbosity quiet
 test -s "$scratch/bin-$version/CompileAgainstInstalledEditor.dll"
 echo "HPR_PRODUCTION_FLOW_ACTUAL_INSTALLED_API_COMPILE_PASS $version"
done
