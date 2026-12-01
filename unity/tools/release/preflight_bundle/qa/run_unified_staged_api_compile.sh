#!/usr/bin/env bash
set -euo pipefail
# MCP_PROJECT:owner-20261101-unity3d-newchat
root="$(cd "$(dirname "$0")" && pwd)"
stage="$1"
if [[ -z "$stage" ]];then echo 'Source stage directory required' >&2;exit 2;fi
case "$stage" in
  /data/var/marketplace-account-setup/unity-producer-current/*) ;;
  *) echo 'Refusing unapproved or relative source stage directory' >&2;exit 2;;
esac
test -d "$stage/Assets/HPRProjectPreflightSuite" || { echo 'Missing one-root private source staging' >&2;exit 3; }
scratch="$(mktemp -d /data/tmp/hpr-unified-source-real-api.XXXXXXXX)"
trap 'rm -rf -- "$scratch"' EXIT
for version in 2022.3.22f1 6000.6.8f1; do
  modules="/data/apps/Unity/Hub/Editor/$version/Editor/Data/Managed/UnityEngine"
  test -d "$modules" || { echo 'Missing real installed Unity managed source module directory' >&2;exit 4; }
  defs=""
  if [[ "$version" == 6000.6.8f1 ]];then defs=UNITY_6000_0_OR_NEWER;fi
  if [[ -d "$stage/Assets/HPRProjectPreflightSuite/HPRInputActionContracts" ]]; then
    echo "ALL_FIVE_EDITOR_SCRIPTS_ONE_ROOT_ACTUAL_UNITY_DLL_COMPILE=$version"
  else
    echo "ALL_FOUR_ORIGINAL_EDITOR_SCRIPTS_ONE_ROOT_ACTUAL_UNITY_DLL_COMPILE=$version"
  fi
  DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
    DOTNET_CLI_HOME="$scratch" dotnet build "$root/CompileUnifiedStagedSource.csproj" \
    -p:UnityModules="$modules" -p:UnityVersion="$version" \
    -p:AdditionalUnityDefines="$defs" -p:StageDirectory="$stage" \
    -p:BaseIntermediateOutputPath="$scratch/obj-$version/" \
    -p:OutputPath="$scratch/bin-$version/" --verbosity quiet
  test -s "$scratch/bin-$version/CompileUnifiedStagedSource.dll"
done
echo 'PRIVATE_ONE_ROOT_ACTUAL_UNITY2022_UNITY6_CSHARP_API_SOURCE_COMPILE_PASS_NOT_NATIVE_EDITOR_IMPORT'
