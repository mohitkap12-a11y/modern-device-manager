# Switches Windows between light and dark while the app and its other windows are open. Changes that setting, nothing else.
param($Exe, $Out)
New-Item -ItemType Directory -Force $Out | Out-Null
. "$PSScriptRoot/lib.ps1"
$CT = [System.Windows.Automation.ControlType]
function Top($name) { Wins | Where-Object { $_.Current.Name -like $name } | Select-Object -First 1 }
function Look($what, $w, $light) { if (-not $w) { Check "$what is open" $false; return }; $b = Bright $w; Write-Host "  $what body $($b.Body) bar $($b.Bar)"; $ok = if ($light) { $b.Body -gt 200 -and $b.Bar -gt 200 } else { $b.Body -lt 90 -and $b.Bar -lt 90 }; Check "$what is $(if ($light) { 'light' } else { 'dark' })" $ok }

Theme $true; $script:P = Start-Process $Exe -PassThru; $null = Row 'Network adapters' 60; Start-Sleep 2; $main = Top 'Modern Device Manager'
Open (Row 'Network adapters'); Pick (Row 'Unknown device' 3); Look 'main window' $main $true; Shot 'Light main window'
Theme $false; Look 'main window after the switch' $main $false; Shot 'Dark, switched while open, with a warning'
$nic = (Id 'DeviceTree').FindAll($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::TreeItem)) | Where-Object { $_.Current.Name -like '*Hyper-V Network Adapter*' } | Select-Object -First 1; Pick $nic; Shot 'Dark main window'
Pick (Named 'Driver' $CT::ListItem 4); Start-Sleep 3; Shot 'Dark driver tab'; Press (Id 'ViewButton'); Shot 'Dark view menu'; Keys '{ESC}'
Press (Id 'ToggleButton'); Start-Sleep 1; Shot 'Dark question'; Press (Id 'CloseButton' 4); Start-Sleep 1
Press (Id 'MoreButton'); Press (Id 'PropertiesButton'); Start-Sleep 3; $prop = Top '*properties'; Look 'properties window' $prop $false; Shot 'Dark properties window'
Theme $true; Look 'properties window after the switch' $prop $true; Shot 'Light again, properties window'; CloseWin $prop
Press (Id 'UpdateButton'); Start-Sleep 2; Press (Id 'UpdateBrowse'); Press (Id 'UpdatePick'); Start-Sleep 5; $up = Top 'Update driver*'; Look 'driver window' $up $true
Theme $false; Look 'driver window after the switch' $up $false; Shot 'Dark driver window'; CloseWin $up; Look 'main window' $main $false
Theme $true; Look 'main window back again' $main $true; Shot 'Light again'
Theme $false; $P | Stop-Process; Start-Sleep 1; $script:P = Start-Process $Exe -PassThru; $null = Row 'Network adapters' 60; Start-Sleep 2; Look 'main window started in dark' (Top 'Modern Device Manager') $false
$w = Top 'Modern Device Manager'; $t = Pattern $w ([System.Windows.Automation.TransformPattern]::Pattern); if ($t) { $t.Resize(620, 800); Start-Sleep 1; Shot 'Narrow window' }
Theme $true; Check 'app is still running' (-not $P.HasExited)
Write-Host "FAILS $Fails"; Get-Content "$env:TEMP\ModernDeviceManager.log" -ErrorAction SilentlyContinue | Select-Object -First 40
if (-not $P.HasExited) { $P | Stop-Process }; exit $Fails
