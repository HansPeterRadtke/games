param(
    [string]$ProjectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
    [string]$UnityVersion = '6000.7.0f1'
)
$ErrorActionPreference = 'Stop'
$unity = "C:\Program Files\Unity\Hub\Editor\$UnityVersion\Editor\Unity.exe"
if (-not (Test-Path -LiteralPath $unity)) { throw "Unity editor not found: $unity" }
$project = (Resolve-Path (Join-Path $ProjectRoot 'engine-unity')).Path
$logDir = Join-Path $project 'Temp'
New-Item -ItemType Directory -Force $logDir | Out-Null
$log = Join-Path $logDir 'unity_contract.log'
Remove-Item $log -Force -ErrorAction SilentlyContinue
& $unity -batchmode -nographics -quit -projectPath $project -executeMethod SharedCoreUnityContractRunner.Run -logFile $log
$exitCode = $LASTEXITCODE
$pass = Test-Path $log -and (Select-String -Path $log -Pattern 'PASS Unity shared-core native adapter contract' -Quiet)
if ($exitCode -ne 0 -or -not $pass) {
    if (Test-Path $log) { Get-Content $log -Tail 100 }
    exit 1
}
Remove-Item $log -Force -ErrorAction SilentlyContinue
Remove-Item $logDir -Recurse -Force -ErrorAction SilentlyContinue
Write-Host 'Unity shared-core contract PASS'
