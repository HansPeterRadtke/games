param(
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [string]$Branch = 'main',
    [string]$UnityVersion = '6000.7.0f1'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path $RepoRoot).Path
Set-Location $root

git fetch origin $Branch
git checkout $Branch
git pull --ff-only origin $Branch

$unity = "C:\Program Files\Unity\Hub\Editor\$UnityVersion\Editor\Unity.exe"
if (-not (Test-Path -LiteralPath $unity)) { throw "Unity editor not found: $unity" }

$project = Join-Path $root 'engine-unity'
$buildDir = Join-Path $project 'Builds\Windows'
New-Item -ItemType Directory -Force $buildDir | Out-Null
$buildLog = Join-Path $buildDir 'unity-build.log'
Remove-Item $buildLog -Force -ErrorAction SilentlyContinue

& (Join-Path $PSScriptRoot 'build_unity_native.ps1') -ProjectRoot $root
if ($LASTEXITCODE -ne 0) { throw "Native GameCore DLL build failed with exit code $LASTEXITCODE" }

& $unity -batchmode -nographics -quit -projectPath $project -executeMethod SharedCoreBuild.BuildWindows -logFile $buildLog
if ($LASTEXITCODE -ne 0) { throw "Unity build failed with exit code $LASTEXITCODE" }

$exe = Join-Path $buildDir 'Workshop.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "Expected player missing: $exe" }

& (Join-Path $PSScriptRoot 'verify_unity_player_windows.ps1') -ProjectRoot $root
if (-not $?) { throw 'Unity world-slice player verification failed' }

$exeHash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
Write-Output "CROSS_PLATFORM_WORLD_SLICE_PASS host=$env:COMPUTERNAME unity=$UnityVersion exe_sha256=$exeHash"
