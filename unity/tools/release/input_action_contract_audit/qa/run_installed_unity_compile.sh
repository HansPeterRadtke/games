#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "$0")" && pwd)"
scratch="$(mktemp -d /data/tmp/hpr-input-contract-api.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
for ver in 2022.3.22f1 6000.6.8f1;do
 modules="/data/apps/Unity/Hub/Editor/$ver/Editor/Data/Managed/UnityEngine"
 DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_HOME="$scratch" dotnet build "$root/CompileAgainstInstalledEditor.csproj" -p:UnityModules="$modules" -p:BaseIntermediateOutputPath="$scratch/obj-$ver/" -p:OutputPath="$scratch/bin-$ver/" --verbosity quiet
 test -s "$scratch/bin-$ver/CompileAgainstInstalledEditor.dll"
 echo "ACTUAL_INSTALLED_UNITY_API_COMPILE_PASS $ver"
done
