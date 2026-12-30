param(
    [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [string]$Branch = 'main',
    [string]$UnityVersion = '6000.7.0f1'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path $RepoRoot).Path
Set-Location $root
$dirty = git status --porcelain
if ($LASTEXITCODE -ne 0) { throw 'Cannot inspect local Git status' }
if (-not [string]::IsNullOrWhiteSpace(($dirty | Out-String))) {
    throw 'Refusing to overwrite an existing dirty target-host checkout'
}
git fetch origin $Branch
if ($LASTEXITCODE -ne 0) { throw 'Git fetch failed' }
git checkout $Branch
if ($LASTEXITCODE -ne 0) { throw 'Git checkout failed' }
git pull --ff-only origin $Branch
if ($LASTEXITCODE -ne 0) { throw 'Git fast-forward pull failed' }
$localSha = (git rev-parse HEAD).Trim()
$remoteSha = (git rev-parse "origin/$Branch").Trim()
if ($LASTEXITCODE -ne 0 -or $localSha -ne $remoteSha) { throw "Checkout is not at origin/$Branch after synchronization: local=$localSha remote=$remoteSha" }

# Validate the fetched canonical revision, not the potentially stale checkout.
$preflight = Join-Path $root 'scripts\validate_unity_build_inputs.py'
if (-not (Test-Path -LiteralPath $preflight)) { throw 'Unity build-input preflight missing' }
& python.exe $preflight $root
if ($LASTEXITCODE -ne 0) { throw 'Unity build-input preflight failed' }

$unity = $null
$editorRoots = @('C:\Program Files\Unity\Hub\Editor', 'C:\Program Files (x86)\Unity\Hub\Editor')
foreach ($base in $editorRoots) {
    $candidate = Join-Path $base (Join-Path $UnityVersion 'Editor\Unity.exe')
    if (Test-Path -LiteralPath $candidate) { $unity = $candidate; break }
}
if (-not $unity) { throw "Unity editor $UnityVersion not found in known installation locations" }

$project = Join-Path $root 'engine-unity'
$buildDir = Join-Path $project 'Builds\Windows'
New-Item -ItemType Directory -Force $buildDir | Out-Null
$buildLog = Join-Path $buildDir 'unity-build.log'
Remove-Item $buildLog -Force -ErrorAction SilentlyContinue

& (Join-Path $PSScriptRoot 'build_unity_native.ps1') -ProjectRoot $root
if ($LASTEXITCODE -ne 0) { throw "Native GameCore DLL build failed with exit code $LASTEXITCODE" }
$fingerprint = Join-Path $PSScriptRoot 'write_build_fingerprint.py'
& python.exe $fingerprint $root
if ($LASTEXITCODE -ne 0) { throw 'Build-input fingerprint generation failed' }

& $unity -batchmode -nographics -quit -projectPath $project -executeMethod SharedCoreBuild.BuildWindows -logFile $buildLog
if ($LASTEXITCODE -ne 0) { throw "Unity build failed with exit code $LASTEXITCODE" }

$exe = Join-Path $buildDir 'Workshop.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "Expected player missing: $exe" }

& (Join-Path $PSScriptRoot 'inspect_target_host.ps1') -RepoRoot $root
if (-not $?) { throw 'Target host inspection failed' }
& (Join-Path $PSScriptRoot 'verify_unity_player_windows.ps1') -ProjectRoot $root
if (-not $?) { throw 'Unity world-slice player verification failed' }

& (Join-Path $PSScriptRoot 'collect_unity_world_slice_evidence.ps1') -RepoRoot $root -HostRole $env:COMPUTERNAME
if (-not $?) { throw 'World-slice evidence collection failed' }
$exeHash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
Write-Output "CROSS_PLATFORM_WORLD_SLICE_PASS host=$env:COMPUTERNAME unity=$UnityVersion exe_sha256=$exeHash"
