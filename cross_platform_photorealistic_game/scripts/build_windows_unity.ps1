param(
    [string]$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [string]$UnityVersion = '6000.7.0f1'
)
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'build_unity_native.ps1') -ProjectRoot $ProjectRoot
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$unity = "C:\Program Files\Unity\Hub\Editor\$UnityVersion\Editor\Unity.exe"
if (-not (Test-Path $unity)) { throw "Unity editor not found: $unity" }
$project = Join-Path $ProjectRoot 'engine-unity'
$log = Join-Path $env:TEMP 'cross-platform-photoreal-build.log'
Remove-Item $log -Force -ErrorAction SilentlyContinue
& $unity -batchmode -nographics -quit -projectPath $project -executeMethod SharedCoreBuild.BuildWindows -logFile $log
$code = $LASTEXITCODE
if ($code -ne 0) { if (Test-Path $log) { Get-Content $log -Tail 100 }; exit $code }
if (-not (Test-Path (Join-Path $project 'Builds\Windows\Workshop.exe'))) { throw 'Unity reported success but executable is missing.' }
Remove-Item $log -Force -ErrorAction SilentlyContinue
Write-Host 'Windows standalone build PASS'

& (Join-Path $PSScriptRoot 'verify_unity_player_windows.ps1') -ProjectRoot $ProjectRoot
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
