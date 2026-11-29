#!/usr/bin/env bash
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
work="$(mktemp -d /data/tmp/hpr-git-identity-dotnet.XXXXXXXX)"
trap 'rm -rf -- "$work"' EXIT
ulimit -c 0
DOTNET_CLI_HOME="$work" DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 dotnet build "$here/ContractTests.csproj" -p:BaseIntermediateOutputPath="$work/obj/" -p:OutputPath="$work/bin/" --verbosity quiet
dotnet "$work/bin/ContractTests.dll"
