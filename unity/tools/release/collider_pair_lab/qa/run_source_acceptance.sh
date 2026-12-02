#!/usr/bin/env bash
# Requires separately admitted managed job.
set -euo pipefail
q="$(cd "$(dirname "$0")" && pwd)"
scratch="$(mktemp -d /data/tmp/hpr-collider-pair-source.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_HOME="$scratch"
dotnet build "$q/CoreTests.csproj" -p:BaseIntermediateOutputPath="$scratch/core-obj/" -p:OutputPath="$scratch/core-bin/" --verbosity quiet
dotnet "$scratch/core-bin/CoreTests.dll"
for ver in 2022.3.22f1 6000.6.8f1;do
 modules="/data/apps/Unity/Hub/Editor/$ver/Editor/Data/Managed/UnityEngine"
 dotnet build "$q/CompileAgainstInstalledEditor.csproj" -p:UnityModules="$modules" -p:BaseIntermediateOutputPath="$scratch/obj-$ver/" -p:OutputPath="$scratch/bin-$ver/" --verbosity quiet
 test -s "$scratch/bin-$ver/CompileAgainstInstalledEditor.dll"
 echo "COLLIDER_PAIR_INSTALLED_API_PASS $ver"
done
