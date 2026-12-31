param(
  [string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path,
  [string]$HostRole = 'target-host'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path $RepoRoot).Path
$evidence = Join-Path $root 'artifacts\world-slice'
New-Item -ItemType Directory -Force $evidence | Out-Null
$timestamp = (Get-Date).ToUniversalTime().ToString('yyyyMMddTHHmmssZ')
$gitSha = (git -C $root rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Cannot determine local Git revision' }
$gitRemote = (git -C $root ls-remote origin refs/heads/main | ForEach-Object { ($_ -split '\s+')[0] }).Trim()
if ($LASTEXITCODE -ne 0 -or [string]::IsNullOrWhiteSpace($gitRemote)) { throw 'Cannot verify remote main revision' }
if ($gitSha -ne $gitRemote) { throw "Evidence source mismatch: local=$gitSha remote=$gitRemote" }
$exe = Join-Path $root 'engine-unity\Builds\Windows\Workshop.exe'
$log = Join-Path $root 'engine-unity\Builds\Windows\world-slice-smoke.log'
$inspection = Join-Path $root 'artifacts\target-host-inspection.json'
$fingerprint = Join-Path $root 'engine-unity\Builds\Windows\build-input-fingerprint.json'
$runtimeReceipt = Join-Path $root 'engine-unity\Builds\Windows\world-slice-runtime-receipt.json'
if (-not (Test-Path $exe)) { throw "Missing Unity executable: $exe" }
if (-not (Test-Path $log)) { throw "Missing Unity smoke log: $log" }
if (-not (Test-Path $inspection)) { throw "Missing host inspection: $inspection" }
if (-not (Test-Path $fingerprint)) { throw "Missing build-input fingerprint: $fingerprint" }
if (-not (Test-Path $runtimeReceipt)) { throw 'Missing real player runtime receipt' }
$runtime = Get-Content -LiteralPath $runtimeReceipt -Raw | ConvertFrom-Json
if ($runtime.schema -ne 'unity-world-slice-runtime-v1' -or $runtime.exit_code -ne 0 -or
    $runtime.pid -le 0 -or $runtime.screenshot_width -lt 320 -or
    $runtime.screenshot_height -lt 240 -or $runtime.sampled_colors -lt 5) {
  throw 'Player runtime receipt lacks verified process exit or graphical frame'
}
$fingerprintData = Get-Content -LiteralPath $fingerprint -Raw | ConvertFrom-Json
if ($fingerprintData.schema -ne "cross-platform-build-input-fingerprint-v1" -or $fingerprintData.canonical_input_hash -notmatch "^[0-9a-f]{64}$") { throw "Invalid build-input fingerprint" }
$pass = Select-String -Path $log -Pattern 'WORLD_SLICE_PLAYER_PASS visuals=1 camera=1 traversed=1 interacted=1 saved=1 loaded=1 screenshot=' -SimpleMatch | Select-Object -Last 1
if (-not $pass) { throw 'Required world-slice PASS marker missing from smoke log' }
if (Select-String -Path $log -Pattern 'WORLD_SLICE_PLAYER_FAIL' -SimpleMatch -Quiet) {
  throw 'World-slice smoke log contains failure marker despite PASS marker'
}
$screenshot = ($pass.Line -split ' screenshot=',2)[1].Trim()
if (-not (Test-Path $screenshot)) { throw "Missing screenshot: $screenshot" }
if ($runtime.pass_marker -ne $pass.Line -or
    $runtime.screenshot_sha256 -ne (Get-FileHash $screenshot -Algorithm SHA256).Hash -or
    $runtime.executable_sha256 -ne (Get-FileHash $exe -Algorithm SHA256).Hash -or
    $runtime.log_sha256 -ne (Get-FileHash $log -Algorithm SHA256).Hash) {
  throw 'Player runtime receipt hashes or PASS marker do not match current evidence'
}
$manifestPath = Join-Path $evidence ("$HostRole-$timestamp.json")
$manifest = [ordered]@{
  schema='world-slice-proof-v1'
  timestamp_utc=(Get-Date).ToUniversalTime().ToString('o')
  host_role=$HostRole
  computer=$env:COMPUTERNAME
  git_head=$gitSha
  git_origin_main=$gitRemote
  executable=[ordered]@{path=$exe;sha256=(Get-FileHash $exe -Algorithm SHA256).Hash}
  smoke_log=[ordered]@{path=$log;sha256=(Get-FileHash $log -Algorithm SHA256).Hash}
  screenshot=[ordered]@{path=$screenshot;sha256=(Get-FileHash $screenshot -Algorithm SHA256).Hash}
  host_inspection=[ordered]@{path=$inspection;sha256=(Get-FileHash $inspection -Algorithm SHA256).Hash}
  build_input_fingerprint=[ordered]@{path=$fingerprint;sha256=(Get-FileHash $fingerprint -Algorithm SHA256).Hash;canonical_input_hash=$fingerprintData.canonical_input_hash}
  runtime_receipt=[ordered]@{path=$runtimeReceipt;sha256=(Get-FileHash $runtimeReceipt -Algorithm SHA256).Hash;pid=$runtime.pid;exit_code=$runtime.exit_code;screenshot_width=$runtime.screenshot_width;screenshot_height=$runtime.screenshot_height;sampled_colors=$runtime.sampled_colors}
  pass_marker=$pass.Line
}
$manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
Write-Output "WORLD_SLICE_EVIDENCE_READY $manifestPath"
