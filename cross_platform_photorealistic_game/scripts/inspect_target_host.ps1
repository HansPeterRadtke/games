param([string]$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path $RepoRoot).Path
Set-Location $root

$unityEditors = @()
foreach ($base in @('C:\Program Files\Unity\Hub\Editor','C:\Program Files\Unity\Editor')) {
    if (Test-Path $base) {
        Get-ChildItem -LiteralPath $base -Directory -ErrorAction SilentlyContinue | ForEach-Object {
            $exe = Join-Path $_.FullName 'Editor\Unity.exe'
            if (-not (Test-Path $exe)) { $exe = Join-Path $_.FullName 'Unity.exe' }
            if (Test-Path $exe) { $unityEditors += [pscustomobject]@{Version=$_.Name;Path=$exe} }
        }
    }
}

$ue = @()
foreach ($base in @('C:\Games','D:\Games','C:\Program Files\Epic Games')) {
    if (Test-Path $base) {
        Get-ChildItem -LiteralPath $base -Directory -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -match '^UE_' -or $_.Name -match '^Unreal' } |
            ForEach-Object { $ue += $_.FullName }
    }
}

$gpu = @(Get-CimInstance Win32_VideoController | Select-Object Name,DriverVersion,AdapterRAM)
$ramGB = [math]::Round((Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory / 1GB,2)
$drive = Get-Volume -DriveLetter C | Select-Object DriveLetter,@{n='FreeGB';e={[math]::Round($_.SizeRemaining/1GB,2)}},@{n='SizeGB';e={[math]::Round($_.Size/1GB,2)}}
$gitHead = git rev-parse HEAD 2>$null
$gitBranch = git branch --show-current 2>$null
$gitDirty = -not [string]::IsNullOrWhiteSpace((git status --porcelain 2>$null))
$projectVersion = Join-Path $root 'engine-unity\ProjectSettings\ProjectVersion.txt'

$versionText = if (Test-Path $projectVersion) { Get-Content $projectVersion -Raw } else { $null }
$result = [ordered]@{
  timestamp_utc = (Get-Date).ToUniversalTime().ToString('o')
  computer = $env:COMPUTERNAME
  os = (Get-CimInstance Win32_OperatingSystem | Select-Object -ExpandProperty Caption)
  gpu = $gpu
  ram_gb = $ramGB
  system_drive = $drive
  unity_editors = $unityEditors
  unreal_engine_roots = $ue
  visual_studio_installer = (Test-Path 'C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe')
  blender = (Get-Command blender.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source)
  git_head = $gitHead
  git_branch = $gitBranch
  git_dirty = $gitDirty
  project_unity_version = $versionText
}

$out = Join-Path $root 'artifacts\target-host-inspection.json'
New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
$result | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $out -Encoding UTF8
Write-Output "TARGET_HOST_INSPECTION $out"
