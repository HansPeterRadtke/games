#!/usr/bin/env bash
set -euo pipefail
root="$(cd "$(dirname "$0")" && pwd)"
scratch="$(mktemp -d /data/tmp/hpr-input-contract-workflow.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_HOME="$scratch"
dotnet build "$root/BuyerWorkflowContractTests.csproj" -p:BaseIntermediateOutputPath="$scratch/obj/" -p:OutputPath="$scratch/bin/" --verbosity quiet
dotnet "$scratch/bin/BuyerWorkflowContractTests.dll"
