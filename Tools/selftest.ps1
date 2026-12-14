# Runs the in-game self-test: launches RimWorld with -quicktest -bsSelfTest=<mode>,
# waits for "[BSTEST] DONE", then prints the results. Your mod list is backed up and restored.
#
#   powershell -ExecutionPolicy Bypass -File Tools\selftest.ps1 -Mode all [-Dlc] [-OutDir <dir>]
#
# Modes: see SelfTestScripts.For in Source/SelfTest.cs. -Dlc also loads every owned DLC.
param(
    [Parameter(Mandatory = $true)][string]$Mode,
    [switch]$Dlc,
    [switch]$Build,
    [string]$OutDir = "",
    [int]$TimeoutSeconds = 900
)

$ErrorActionPreference = "Stop"
$game = "C:\Program Files (x86)\Steam\steamapps\common\RimWorld"
$data = Join-Path $env:USERPROFILE "AppData\LocalLow\Ludeon Studios\RimWorld by Ludeon Studios"
$modsConfig = Join-Path $data "Config\ModsConfig.xml"
$log = Join-Path $data "Logs\Player.log"

# Only one test run may touch the mod list and the game at a time. The lock file holds that turn;
# the game itself may also be open from another run or by hand, so wait for both (up to 30 minutes).
$lock = "$modsConfig.bstest-lock"
$waitUntil = (Get-Date).AddMinutes(30)
$lockStream = $null
while ($true) {
    if (-not (Get-Process -Name RimWorld -ErrorAction SilentlyContinue)) {
        try { $lockStream = [System.IO.File]::Open($lock, 'CreateNew', 'Write', 'None'); break } catch { }
    }
    if ((Get-Date) -gt $waitUntil) { throw "RimWorld or another self-test is still running; close it first." }
    Start-Sleep -Seconds 5
}
try {
# -Build deploys this checkout right before launching, in case another checkout deployed meanwhile.
if ($Build) {
    dotnet build (Join-Path $PSScriptRoot "..\Source\BloodAndSand.csproj") -c Release -v q | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "build failed" }
}

$backup = "$modsConfig.bstest-backup-$PID"
Copy-Item $modsConfig $backup -Force
try {
    [xml]$cfg = Get-Content $modsConfig -Raw
    $active = $cfg.ModsConfigData.activeMods
    $wanted = @("brrainz.harmony", "ludeon.rimworld")
    if ($Dlc) { $wanted += @("ludeon.rimworld.royalty", "ludeon.rimworld.ideology", "ludeon.rimworld.biotech", "ludeon.rimworld.anomaly", "ludeon.rimworld.odyssey") }
    $wanted += "matt.bloodandsand"
    $active.RemoveAll()
    foreach ($id in $wanted) { $li = $cfg.CreateElement("li"); $li.InnerText = $id; [void]$active.AppendChild($li) }
    $cfg.Save($modsConfig)

    $started = Get-Date
    $p = Start-Process -FilePath (Join-Path $game "RimWorld.exe") -ArgumentList @("-quicktest", "-bsSelfTest=$Mode") -PassThru
    $done = $false
    while (((Get-Date) - $started).TotalSeconds -lt $TimeoutSeconds) {
        Start-Sleep -Seconds 3
        if ((Test-Path $log) -and (Get-Item $log).LastWriteTime -gt $started) {
            if (Select-String -Path $log -Pattern "\[BSTEST\] DONE" -Quiet) { $done = $true; break }
        }
        if ($p.HasExited) { break }
    }
    Start-Sleep -Seconds 5
    if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force }
}
finally {
    Copy-Item $backup $modsConfig -Force
    Remove-Item $backup -Force
}
}
finally {
    $lockStream.Dispose()
    Remove-Item $lock -Force -ErrorAction SilentlyContinue
}

Write-Output "---- result (done=$done) ----"
Select-String -Path $log -Pattern "\[BSTEST\]" | ForEach-Object { $_.Line }
Write-Output "---- errors in log ----"
Select-String -Path $log -Pattern "^(Exception|.*\bERROR\b|.*Error while|.*Could not|.*Config error)" -Context 0, 4 | ForEach-Object { $_.Line; $_.Context.PostContext }

if ($OutDir) {
    New-Item -ItemType Directory -Force $OutDir | Out-Null
    Copy-Item $log (Join-Path $OutDir "Player-$Mode.log") -Force
    Get-ChildItem (Join-Path $data "Screenshots") -Filter "bstest_*.png" -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -gt $started } |
        ForEach-Object { Move-Item $_.FullName (Join-Path $OutDir $_.Name) -Force }
}
