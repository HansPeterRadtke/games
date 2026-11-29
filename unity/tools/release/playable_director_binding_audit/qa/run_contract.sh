#!/usr/bin/env bash
set -euo pipefail
# MCP_PROJECT:owner-20261101-unity3d-newchat
root="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
scratch="$(mktemp -d /data/tmp/unity-playable-binding-contract.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
  DOTNET_CLI_HOME="$scratch" dotnet build "$root/ContractTests.csproj" \
  -p:BaseIntermediateOutputPath="$scratch/obj/" -p:OutputPath="$scratch/bin/" --verbosity quiet
dll="$(find "$scratch/bin" -name ContractTests.dll -type f -print -quit)"
test -s "$dll"
DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet "$dll"
