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
# A previous successful receipt must never be accepted for a fresh failed run.
$receiptPath = Join-Path $logDir 'world-slice-runtime-receipt.json'
Remove-Item $receiptPath -Force -ErrorAction SilentlyContinue
Remove-Item $log -Force -ErrorAction SilentlyContinue
$quote = [char]34
$arguments = "--world-slice-smoke -logFile $quote$log$quote"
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
    if (Select-String -Path $log -Pattern 'WORLD_SLICE_PLAYER_FAIL' -SimpleMatch -Quiet) {
        throw 'Unity player logged a failure marker despite PASS marker'
    }
    $passLine = Select-String -Path $log -Pattern 'WORLD_SLICE_PLAYER_PASS visuals=1 camera=1 traversed=1 interacted=1 saved=1 loaded=1 screenshot=' -SimpleMatch | Select-Object -Last 1
    if ($null -eq $passLine) { throw 'Unity player did not emit a screenshot-bearing PASS marker' }
    $screenshot = ($passLine.Line -split ' screenshot=', 2)[1].Trim()
    if ([string]::IsNullOrWhiteSpace($screenshot)) { throw 'Unity player PASS marker has no screenshot path' }
    if (-not (Test-Path -LiteralPath $screenshot) -or (Get-Item -LiteralPath $screenshot).Length -lt 1024) {
        throw "Unity player screenshot missing or too small: $screenshot"
    }
    $bytes = [System.IO.File]::ReadAllBytes($screenshot)
    if ($bytes.Length -lt 1024 -or $bytes[0] -ne 137 -or $bytes[1] -ne 80 -or
        $bytes[2] -ne 78 -or $bytes[3] -ne 71 -or $bytes[4] -ne 13 -or
        $bytes[5] -ne 10 -or $bytes[6] -ne 26 -or $bytes[7] -ne 10) {
        throw 'Screenshot is not a valid PNG signature'
    }
    # A PNG header alone does not establish a rendered game frame. Decode it
    # and sample the image for real scene variation, rejecting blank captures.
    Add-Type -AssemblyName System.Drawing
    $bitmap = [System.Drawing.Bitmap]::new($screenshot)
    try {
        if ($bitmap.Width -lt 320 -or $bitmap.Height -lt 240) {
            throw "Screenshot dimensions too small: $($bitmap.Width)x$($bitmap.Height)"
        }
        $colors = [System.Collections.Generic.HashSet[int]]::new()
        for ($row = 1; $row -le 8; $row++) {
            for ($col = 1; $col -le 12; $col++) {
                $x = [int](($bitmap.Width - 1) * $col / 13)
                $y = [int](($bitmap.Height - 1) * $row / 9)
                [void]$colors.Add($bitmap.GetPixel($x, $y).ToArgb())
            }
        }
        if ($colors.Count -lt 5) {
            throw "Screenshot has insufficient scene variation: $($colors.Count) sampled colors"
        }
        $bitmapWidth = $bitmap.Width
        $bitmapHeight = $bitmap.Height
        $sampledColors = $colors.Count
        Write-Output "WORLD_SLICE_FRAME_CHECK width=$bitmapWidth height=$bitmapHeight sampled_colors=$sampledColors"
    } finally { $bitmap.Dispose() }
    $imageHash = (Get-FileHash -LiteralPath $screenshot -Algorithm SHA256).Hash
    $hash = (Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
    # Record the observed process identity and exit result, not just a log
    # marker. This file is runtime evidence, NOT a resource booking permit.
    $receipt = [ordered]@{
        schema = 'unity-world-slice-runtime-v1'
        pid = $process.Id
        exit_code = $process.ExitCode
        executable_sha256 = $hash
        screenshot_sha256 = $imageHash
        screenshot_width = $bitmapWidth
        screenshot_height = $bitmapHeight
        sampled_colors = $sampledColors
        log_sha256 = (Get-FileHash -LiteralPath $log -Algorithm SHA256).Hash
        pass_marker = $passLine.Line
    }
    $receiptPath = Join-Path $logDir 'world-slice-runtime-receipt.json'
    $receipt | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $receiptPath -Encoding UTF8
    Write-Output "WORLD_SLICE_VERIFIED executable=$exe sha256=$hash screenshot=$screenshot screenshot_sha256=$imageHash log=$log receipt=$receiptPath"
} finally {
    if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
}
