param(
    [string]$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
)
$ErrorActionPreference = 'Stop'
$vswhere = 'C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe'
if (Test-Path $vswhere) {
    $vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
} else {
    $vs = 'C:\Program Files\Microsoft Visual Studio\2022\Community'
}
$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvars64.bat'
if (-not (Test-Path $vcvars)) { throw 'Visual Studio x64 C++ toolchain not found.' }
$project = (Resolve-Path $ProjectRoot).Path
$out = Join-Path $project 'engine-unity\Assets\Plugins\x86_64\GameCore.dll'
New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
$cmd = 'call "{0}" && cd /d "{1}" && cl /nologo /std:c++14 /EHsc /O2 /LD /I "{1}\core" "{1}\core\game_core.cpp" "{1}\adapters\unity\native\game_core_c.cpp" /Fe:"{2}"' -f $vcvars, $project, $out
cmd.exe /c $cmd
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
Write-Host "Built $out"
