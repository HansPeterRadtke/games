#!/usr/bin/env bash
set -euo pipefail
# MCP_PROJECT:owner-20261101-unity3d-newchat
here="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d /data/tmp/hpr-cue-clock-inspector-private.XXXXXXXX)"
trap 'rm -rf -- "$work"' EXIT
DOTNET_CLI_HOME="$work" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 \
 dotnet build "$here/InspectorContractTests.csproj" \
 -p:BaseIntermediateOutputPath="$work/obj/" -p:OutputPath="$work/bin/" --verbosity quiet
test -s "$work/bin/InspectorContractTests.dll"
dotnet "$work/bin/InspectorContractTests.dll"
