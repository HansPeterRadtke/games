param(
    [string]$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [int]$TimeoutSeconds = 120
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path $ProjectRoot).Path
$exe = Join-Path $project 'engine-unity\Builds\Windows\Workshop.exe'
if (-not (Test-Path -LiteralPath $exe)) { throw "Built Unity player missing: $exe" }
$logDir = Join-Path $project 'engine-unity\Builds\Windows'
$log = Join-Path $logDir 'world-slice-smoke.log'
Remove-Item $log -Force -ErrorAction SilentlyContinue
$quote = [char]34
$arguments = "-batchmode -nographics --world-slice-smoke -logFile $quote$log$quote"
$process = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru
try {
    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        throw "Unity player smoke test exceeded $TimeoutSeconds seconds"
    }
    if ($process.ExitCode -ne 0) { throw "Unity player exited with code $($process.ExitCode)" }
    if (-not (Test-Path $log)) { throw 'Unity player produced no smoke-test log' }
    if (-not (Select-String -Path $log -Pattern 'WORLD_SLICE_PLAYER_PASS visuals=1 camera=1 traversed=1 interacted=1 saved=1 loaded=1' -SimpleMatch -Quiet)) {
        throw 'Unity player did not prove the scene and native gameplay contract'
    }
    $hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
    Write-Output "WORLD_SLICE_VERIFIED executable=$exe sha256=$hash log=$log"
} finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
}
