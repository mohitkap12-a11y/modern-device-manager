param($Exe, $Out)
New-Item -ItemType Directory -Force $Out | Out-Null
. "$PSScriptRoot/lib.ps1"
$t = Get-Date; $script:P = Start-Process $Exe -PassThru
$tree = Id 'DeviceTree' 60; Check 'window opens and shows the tree' ($null -ne $tree); Write-Host "opened after $([int]((Get-Date)-$t).TotalSeconds) s"
Start-Sleep 4; if ($P.HasExited) { Write-Host "exited with $($P.ExitCode)" }
Shot 'Start'
if ($P.HasExited -or -not $tree) { Get-WinEvent -FilterHashtable @{LogName='Application'; StartTime=$t} -ErrorAction SilentlyContinue | Where-Object { $_.LevelDisplayName -eq 'Error' } | Select-Object -First 5 | ForEach-Object { $_.Message }; Get-Content "$env:TEMP\ModernDeviceManager.log" -ErrorAction SilentlyContinue | Select-Object -First 40; exit 1 }
Open (Row 'Network adapters'); Open (Row 'Disk drives'); Shot 'Device tree'
$nic = Row 'Microsoft Hyper-V Network Adapter' 2; if (-not $nic) { $nic = $tree.FindAll($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, ([System.Windows.Automation.ControlType]::TreeItem))) | Where-Object { $_.Current.Name -like '*Network Adapter*' } | Select-Object -First 1 }
Pick $nic; Shot 'Device general'; ShotWindow 'App window'
Write-Host "FAILS $Fails"; Get-Content "$env:TEMP\ModernDeviceManager.log" -ErrorAction SilentlyContinue | Select-Object -First 40
$P | Stop-Process; exit $Fails
