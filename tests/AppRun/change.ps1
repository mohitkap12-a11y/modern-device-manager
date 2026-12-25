# Changes real devices and drivers through the app, and checks each change with Windows' own tools. For throwaway machines only.
param($Exe, $Out)
New-Item -ItemType Directory -Force $Out | Out-Null
. "$PSScriptRoot/lib.ps1"
$CT = [System.Windows.Automation.ControlType]; $VP = [System.Windows.Automation.ValuePattern]::Pattern
function Status { TextOf (Id 'DeviceStatus' 4) }
function Heading { $e = Id 'StepHeading' 3; if ($e) { $e.Current.Name } else { '' } }
function Until($secs, $test) { $t = (Get-Date).AddSeconds($secs); do { if (& $test) { return $true }; Start-Sleep 1 } while ((Get-Date) -lt $t); return $false }
function Yes { Press (Id 'PrimaryButton' 6) }
function Write-Box($box, $text) { $x = Pattern $box $VP; if (-not $x) { $x = Pattern ($box.FindFirst($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::Edit))) $VP }; $x.SetValue($text); Start-Sleep 1 }
function Loop { Get-PnpDevice -FriendlyName '*KM-TEST*' -ErrorAction SilentlyContinue | Select-Object -First 1 }
function Classic($name) { # a classic Windows window opened by the app
    $null = Until 12 { $script:w = Wins | Where-Object { $_.Current.ClassName -eq '#32770' } | Select-Object -First 1; $null -ne $script:w }
    Check "$name opens" ($null -ne $script:w); Shot $name; if ($script:w) { Write-Host "  title: $($script:w.Current.Name); $(TextOf $script:w)".Substring(0, [Math]::Min(300, "  title: $($script:w.Current.Name); $(TextOf $script:w)".Length)); CloseWin $script:w }
}

$script:P = Start-Process $Exe -PassThru; $tree = Id 'DeviceTree' 60; Check 'window opens' ($null -ne $tree); if (-not $tree) { exit 1 }
$null = Row 'Network adapters' 30; Start-Sleep 1; Shot 'Overview'
Press (Id 'MoreButton' 4); Shot 'More menu'

# legacy hardware: Microsoft's own test network card
Press (Id 'LegacyButton' 4); Start-Sleep 2; Shot 'Legacy start'; Press (Id 'LegacyList'); Start-Sleep 1
$t = Named 'Network adapters' $CT::ListItem 4; Pick $t; Shot 'Legacy types'; Press (Id 'StepNext'); $null = Until 60 { (Id 'DriverList' 1).FindAll($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::ListItem)).Count -gt 0 }
Write-Box (Named 'Find a driver') 'KM-TEST'; $item = (Id 'DriverList').FindFirst($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::ListItem)); Pick $item; Shot 'Legacy models'
Press (Id 'StepNext'); Start-Sleep 1; Shot 'Legacy question'; Yes; $null = Until 90 { (Heading) -like '*was installed*' }; Write-Host "  heading: $(Heading)"; Shot 'Legacy done'
Check 'legacy hardware is in Windows' ((Loop).Status -eq 'OK'); Press (Named 'Close' $CT::Button); Start-Sleep 2
Open (Row 'Network adapters'); $row = Row 'Microsoft KM-TEST Loopback Adapter' 8; Check 'new device shows in the tree' ($null -ne $row); Pick $row; Start-Sleep 1

# disable, enable, and changes made elsewhere
Press (Id 'ToggleButton'); Start-Sleep 1; Shot 'Disable question'; Yes; $null = Until 30 { (Status) -like '*22*' }; Check 'disable works' ((Loop).Problem -eq 'CM_PROB_DISABLED'); Check 'status says disabled' ((Status) -like '*22*'); Shot 'Disabled'
Press (Id 'ToggleButton'); $null = Until 30 { (Status) -like '*working*' }; Check 'enable works' ((Loop).Status -eq 'OK'); Shot 'Enabled'
Loop | Disable-PnpDevice -Confirm:$false; Check 'app follows a change made elsewhere' (Until 15 { (Status) -like '*22*' }); Loop | Enable-PnpDevice -Confirm:$false; $null = Until 15 { (Status) -like '*working*' }

# windows of their own
Press (Id 'MoreButton'); Press (Id 'PropertiesButton'); Start-Sleep 3; Shot 'Properties window'; $w = Wins | Where-Object { $_.Current.Name -like '*properties' } | Select-Object -First 1; Check 'properties window opens' ($null -ne $w); if ($w) { CloseWin $w }
Pick (Named 'Driver pages' $CT::ListItem 4); Press (Id 'DriverPages'); Classic 'Driver pages window'

# drivers
Press (Id 'UpdateButton'); Start-Sleep 1; Press (Id 'UpdateBrowse'); Press (Id 'UpdatePick'); $null = Until 60 { $e = Id 'StepNext' 1; $e -and $e.Current.IsEnabled }; Shot 'Update pick'; Press (Id 'StepNext'); $null = Until 90 { (Heading) -like '*updated your driver*' }; Write-Host "  heading: $(Heading)"; Check 'driver installs from the list' ((Heading) -like '*updated your driver*'); Shot 'Update done'; Press (Named 'Close' $CT::Button); Start-Sleep 2
Press (Id 'UpdateButton'); Start-Sleep 1; Press (Id 'UpdateAuto'); Start-Sleep 1; Shot 'Searching'; $null = Until 150 { (Heading) -notlike 'How do you want*' }; Write-Host "  heading: $(Heading)"; Check 'automatic search ends with an answer' ((Heading) -like '*already installed*' -or (Heading) -like '*could not find*'); Shot 'Search done'; Press (Named 'Close' $CT::Button 5); Start-Sleep 2
# no earlier driver yet, then a different one, then back
function RollBack { Pick (Named 'Driver' $CT::ListItem 4); Start-Sleep 3; Press (Named 'Roll back driver' $CT::Button 4); Start-Sleep 1; Shot 'Roll back question'; Yes; Start-Sleep 10; Shot 'Roll back result' }
function Inf { (Get-PnpDeviceProperty -InstanceId $id -KeyName DEVPKEY_Device_DriverInfPath).Data }
$id = (Loop).InstanceId; $first = Inf; RollBack; $c = Id 'CloseButton' 3; Check 'rollback says there is nothing to go back to' ($null -ne $c); Press $c
Press (Id 'UpdateButton'); Start-Sleep 1; Press (Id 'UpdateBrowse'); Press (Id 'UpdatePick'); Start-Sleep 4; Press (Id 'CompatibleBox'); $null = Until 60 { (Id 'DriverList' 1).FindAll($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::ListItem)).Count -gt 2 }
foreach ($maker in 'Intel(R)', 'Realtek', 'Broadcom', 'Qualcomm', 'Hyper-V') { Write-Box (Named 'Find a driver') $maker; $item = (Id 'DriverList').FindFirst($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::ListItem)); if ($item) { Write-Host "  picks: $($item.Current.Name)"; Check 'a driver row reads out in plain words' ($item.Current.Name -notmatch '[{=]'); break } }; Pick $item; Press (Id 'StepNext'); Start-Sleep 1; Shot 'Unfit driver question'; Yes; $null = Until 90 { (Heading) -like '*updated your driver*' }; Start-Sleep 1; Shot 'Unfit driver done'
$second = Inf; Write-Host "  $first -> $second"; Check 'a different driver installs' ($second -and $second -ne $first); Press (Named 'Close' $CT::Button); Start-Sleep 3
RollBack; $c = Id 'CloseButton' 2; if ($c) { Press $c }; Write-Host "  after rollback: $(Inf)"; Check 'rollback puts the earlier driver back' ((Inf) -eq $first); Check 'device still works after that' ((Loop).Status -eq 'OK')

# uninstall
Press (Id 'RemoveButton'); Start-Sleep 1; Shot 'Uninstall question'; Yes; $null = Until 40 { -not (Loop) }; Check 'uninstall works' (-not (Loop)); Start-Sleep 2; Shot 'Uninstalled'

# take a driver package out of Windows and put it back
$pkg = Get-WindowsDriver -Online | Where-Object { $i = $_.Driver; -not (Get-CimInstance Win32_PnPSignedDriver | Where-Object InfName -eq $i) } | Select-Object -First 1; Write-Host "  package: $($pkg.Driver) $($pkg.OriginalFileName)"
if ($pkg) {
    $dir = 'C:\drv'; New-Item -ItemType Directory -Force $dir | Out-Null; pnputil /export-driver $pkg.Driver $dir | Select-Object -Last 2; $inf = Split-Path $pkg.OriginalFileName -Leaf
    Press (Id 'ViewButton'); Press (Id 'ViewDevicesByDriver'); Start-Sleep 5; $rows = (Id 'DeviceTree').FindAll($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::TreeItem)); $r = $rows | Where-Object { $_.Current.Name -like "*$($pkg.Driver),*" } | Select-Object -First 1
    if (-not $r) { Press (Id 'MoreButton'); Press (Id 'HiddenButton'); Start-Sleep 5; Keys '{ESC}'; $rows = (Id 'DeviceTree').FindAll($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::TreeItem)); $r = $rows | Where-Object { $_.Current.Name -like "*$($pkg.Driver),*" } | Select-Object -First 1 }
    Pick $r; Shot 'Driver package'; Press (Id 'RemoveButton'); Start-Sleep 1; $box = Id 'FromDevices' 1; if ($box) { Press $box }; Shot 'Remove driver question'; Yes; Start-Sleep 8; $here = { pnputil /enum-drivers | Select-String -SimpleMatch $inf }; Check 'driver package is removed' (-not (& $here)); Shot 'Driver removed'
    Press (Id 'AddDriversButton'); Start-Sleep 1; Write-Box (Id 'FolderPath') $dir; Shot 'Add drivers'; Press (Id 'StepNext'); Start-Sleep 2; Shot 'Add drivers question'; Yes; $null = Until 60 { (Heading) -like '*were added*' -or (Heading) -like '*could not*' }; Write-Host "  heading: $(Heading)"; Shot 'Drivers added'; Check 'driver package is back' ([bool](& $here)); Press (Named 'Close' $CT::Button); Start-Sleep 2
}
# classic resource page, hidden devices and dark theme
Press (Id 'ViewButton'); Press (Id 'ViewDevicesByType'); Start-Sleep 4; Open (Row 'Ports (COM & LPT)'); $com = $null; foreach ($i in 2, 1, 3) { $com = Row "Communications Port (COM$i)" 1; if ($com) { break } }
if ($com) { Pick $com; Start-Sleep 1; Pick (Named 'Resources' $CT::ListItem 4); Start-Sleep 1; Press (Named 'Change settings' $CT::Button 4); Classic 'Resource page window' }
Set-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize AppsUseLightTheme 0; Set-ItemProperty HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize SystemUsesLightTheme 0
$P | Stop-Process; Start-Sleep 1; $script:P = Start-Process $Exe -PassThru; $null = Row 'Network adapters' 40; Open (Row 'Network adapters'); Open (Row 'Processors'); Open (Row 'Disk drives'); $n1 = Row 'Microsoft Virtual Disk' 3; Pick $n1; Start-Sleep 1; Shot 'Dark theme'
$t = Pattern (Wins | Select-Object -Last 1) ([System.Windows.Automation.TransformPattern]::Pattern); if ($t) { $t.Resize(620, 800); Start-Sleep 1; Shot 'Narrow window' }
Check 'app is still running' (-not $P.HasExited)
Write-Host "FAILS $Fails"; Get-Content "$env:TEMP\ModernDeviceManager.log" -ErrorAction SilentlyContinue | Select-Object -First 60
if (-not $P.HasExited) { $P | Stop-Process }; exit $Fails
