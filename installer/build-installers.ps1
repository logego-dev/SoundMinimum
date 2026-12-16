$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$root = Split-Path -Parent $scriptDir
$issPath = Join-Path $scriptDir "SoundMinimum.iss"

$candidates = @(
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe",
    "$env:LocalAppData\Programs\Inno Setup 6\ISCC.exe"
)
$iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    throw "ISCC.exe (Inno Setup 6) not found."
}

if (-not (Test-Path "$root\publish\portable\SoundMinimum.exe")) {
    dotnet publish "$root\SoundMinimum.csproj" -c Release -r win-x64 --self-contained false -o "$root\publish\portable"
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

if (-not (Test-Path "$root\publish\standalone\SoundMinimum.exe")) {
    dotnet publish "$root\SoundMinimum.csproj" -c Release -r win-x64 --self-contained true -o "$root\publish\standalone"
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

$modes = @("standalone", "standard", "auto")
foreach ($m in $modes) {
    Write-Output "=== Building installer: $m ==="
    & $iscc "/DMode=$m" $issPath
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}

Get-Item "$root\publish\installers\*.exe" | Select-Object Name, @{Name="SizeMB";Expression={[math]::Round($_.Length/1MB,2)}}
