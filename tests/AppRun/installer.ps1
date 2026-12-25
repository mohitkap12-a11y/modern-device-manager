# Installs the app the way a person would, uses it, and takes it off again. For throwaway machines only.
param($Files, $Arch, $Version, $Out, [switch]$Full)
$bad = 0; $setup = (Resolve-Path "$Files/ModernDeviceManager-$Version-$Arch-setup.exe").Path; $one = (Resolve-Path "$Files/ModernDeviceManager-$Version-$Arch-portable.exe").Path
$dir = "$env:ProgramFiles\Modern Device Manager"; $exe = "$dir\ModernDeviceManager.exe"; $link = "$env:ProgramData\Microsoft\Windows\Start Menu\Programs\Modern Device Manager.lnk"
$key = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{90C5A0F9-09B2-4704-99EA-8C12E825AB0F}_is1'
New-Item -ItemType Directory -Force $Out | Out-Null; $Out = (Resolve-Path $Out).Path
function Say($name, [bool]$ok) { if ($ok) { Write-Host "PASS $name" } else { Write-Host "FAIL $name"; Write-Output "::error::$name" | Out-Host; $script:bad++ } }
function Cpu($path) { $b = [IO.File]::ReadAllBytes($path); switch ([BitConverter]::ToUInt16($b, [BitConverter]::ToInt32($b, 60) + 4)) { 0x8664 { 'x64' } 0xAA64 { 'arm64' } default { "$_" } } }
$os = Get-CimInstance Win32_OperatingSystem; Write-Host "$($os.Caption) $($os.Version) $($os.OSArchitecture)"
if ($Arch -eq 'arm64') { $env:APP_SHOT = 'window' } # Windows' first-run page covers that machine's screen

if ($Arch -eq 'arm64' -and (Test-Path "$Files/ModernDeviceManager-$Version-x64-setup.exe")) { $p = Start-Process "$Files/ModernDeviceManager-$Version-x64-setup.exe" '/VERYSILENT /SUPPRESSMSGBOXES' -PassThru -Wait; Say "the x64 installer refuses Windows on ARM (exit $($p.ExitCode))" ($p.ExitCode -ne 0 -and -not (Test-Path $exe)) }
$t = Get-Date; $p = Start-Process $setup '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /LOG=setup.log' -PassThru -Wait
Say "installs in $([int]((Get-Date) - $t).TotalSeconds) s" ($p.ExitCode -eq 0 -and (Test-Path $exe)); if (-not (Test-Path $exe)) { Get-Content setup.log -Tail 20; exit 1 }
$i = Get-Item $exe; Say "app is version $Version for $Arch (says $($i.VersionInfo.FileVersion), $($i.VersionInfo.ProductVersion), $(Cpu $exe))" ($i.VersionInfo.FileVersion -eq "$Version.0" -and $i.VersionInfo.ProductVersion -eq $Version -and (Cpu $exe) -eq $Arch)
$u = Get-ItemProperty $key -ErrorAction SilentlyContinue; Say "Installed apps lists $($u.DisplayName) $($u.DisplayVersion)" ($u.DisplayVersion -eq $Version); Say 'Start menu has it' (Test-Path $link)

$runs = if ($Full) { 'first', 'all', 'change' } else { , 'first' }
foreach ($r in $runs) { Write-Host "--- $r, installed app"; & "$PSScriptRoot/$r.ps1" -Exe $exe -Out "$Out/$r"; Say "$r passes with the installed app" ($LASTEXITCODE -eq 0) }
Write-Host '--- first, portable app'; & "$PSScriptRoot/first.ps1" -Exe $one -Out "$Out/portable"; Say 'portable app opens under another name' ($LASTEXITCODE -eq 0); Say "portable app is for $Arch" ((Cpu $one) -eq $Arch)

if ($Full) { $p = Start-Process $setup '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru -Wait; Say 'installs again over itself' ($p.ExitCode -eq 0 -and (Test-Path $exe)) }
$p = Start-Process ($u.UninstallString.Trim('"')) '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART' -PassThru -Wait; for ($k = 0; $k -lt 30 -and (Test-Path $dir); $k++) { Start-Sleep 1 }
Say 'uninstalls without leaving anything in Program Files' (-not (Test-Path $dir)); Get-ChildItem $dir -Recurse -ErrorAction SilentlyContinue | Select-Object -First 10 | ForEach-Object { "  left: $($_.FullName)" } | Out-Host; Say 'and is gone from the Start menu and Installed apps' (-not (Test-Path $link) -and -not (Test-Path $key))
if ($Full) { $p = Start-Process $setup -PassThru; Start-Sleep 6; . "$PSScriptRoot/lib.ps1"; $script:P = Get-Process | Where-Object { $_.MainWindowTitle -like 'Setup - Modern*' } | Select-Object -First 1; if ($script:P) { $script:N = 90; ShotWindow 'Installer'; $script:P | Stop-Process -Force } }
Write-Host "INSTALLER FAILS $bad"; exit $bad
