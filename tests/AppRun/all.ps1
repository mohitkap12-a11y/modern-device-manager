param($Exe, $Out)
New-Item -ItemType Directory -Force $Out | Out-Null
. "$PSScriptRoot/lib.ps1"
$CT = [System.Windows.Automation.ControlType]
$script:P = Start-Process $Exe -PassThru; $tree = Id 'DeviceTree' 60; Check 'window opens and shows the tree' ($null -ne $tree); if (-not $tree) { Shot 'no window'; exit 1 }
$null = Row 'Network adapters' 30; Start-Sleep 1; Shot 'Overview'
function Tab($n) { Pick (Named $n $CT::ListItem 4); if (-not (Named $n $CT::ListItem 1)) { Pick (Named $n $CT::TabItem 2) }; Start-Sleep 2 }
function View($n) { Press (Id 'ViewButton'); Press (Id "View$n"); Start-Sleep 5 }
function Status { TextOf (Id 'DeviceStatus' 4) }
Open (Row 'Network adapters'); Open (Row 'Disk drives'); Open (Row 'System devices'); Shot 'Device tree'

# properties
$nic = $tree.FindAll($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::TreeItem)) | Where-Object { $_.Current.Name -like '*Hyper-V Network Adapter*' } | Select-Object -First 1
Pick $nic; Check 'status of a working device' ((Status) -like '*working properly*'); Shot 'General'
foreach ($t in 'Driver', 'Details', 'Events', 'Driver pages') { Tab $t; Shot "Tab $t" }
Tab 'General'
Pick (Row 'Advanced programmable interrupt controller, *' 1); $r = Row 'System CMOS/real time clock' 3; Pick $r; Start-Sleep 1; Tab 'Resources'; Shot 'Tab Resources'

# views
Press (Id 'ViewButton'); Shot 'View menu'; Keys '{ESC}'
foreach ($v in 'DevicesByConnection', 'DevicesByContainer', 'DevicesByDriver', 'DriversByType', 'DriversByDevice', 'ResourcesByType', 'ResourcesByConnection') { View $v; $rowsNow = (Id 'DeviceTree').FindAll($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::TreeItem)).Count; Check "$v has rows ($rowsNow)" ($rowsNow -gt 1); Shot "View $v" }
View 'DevicesByType'

# search
$box = (Id 'SearchBox').FindFirst($S::Subtree, (New-Object System.Windows.Automation.PropertyCondition $A::ControlTypeProperty, $CT::Edit)); $vp = Pattern $box ([System.Windows.Automation.ValuePattern]::Pattern); $vp.SetValue('virtual'); Start-Sleep 2; Shot 'Search'; $vp.SetValue('zzzz'); Start-Sleep 1; Shot 'Search with no match'; $vp.SetValue(''); Start-Sleep 1

# disable and enable a real device
Open (Row 'Ports (COM & LPT)'); $com = $null; foreach ($i in 1..4) { $com = Row "Communications Port (COM$i)" 1; if ($com) { $port = "Communications Port (COM$i)"; break } }
if ($com) {
    Pick $com; Press (Id 'ToggleButton' 3); Start-Sleep 1; Shot 'Disable question'; Press (Named 'Disable' $CT::Button 4); Start-Sleep 5
    Write-Host "  now: $(Status)"; Check 'device is disabled in Windows' ((Get-PnpDevice -FriendlyName $port).Problem -eq 'CM_PROB_DISABLED'); Shot 'Disabled device'
    Press (Id 'ToggleButton' 3); Start-Sleep 5; Check 'device is enabled again' ((Get-PnpDevice -FriendlyName $port).Status -eq 'OK'); Shot 'Enabled device'
}
# wizards
Press (Id 'UpdateButton' 3); Start-Sleep 2; Shot 'Update driver'; Press (Id 'UpdateBrowse'); Start-Sleep 1; Shot 'Update browse'; Press (Id 'UpdatePick'); Start-Sleep 4; Shot 'Update pick'; Press (Named 'Cancel' $CT::Button); Start-Sleep 1
Press (Id 'AddDriversButton'); Start-Sleep 2; Shot 'Add drivers'; Press (Named 'Cancel' $CT::Button); Start-Sleep 1
$root = Row $env:COMPUTERNAME 3; Pick $root
Press (Named 'More app bar' $CT::Button 2); Shot 'More menu'; Press (Named 'Add legacy hardware' $null 4); Start-Sleep 2; Shot 'Legacy start'; Press (Id 'LegacyList'); Start-Sleep 1; Shot 'Legacy types'; Press (Named 'Cancel' $CT::Button); Start-Sleep 1

Check 'app is still running' (-not $P.HasExited)
Write-Host "FAILS $Fails"; Get-Content "$env:TEMP\ModernDeviceManager.log" -ErrorAction SilentlyContinue | Select-Object -First 60
if (-not $P.HasExited) { $P | Stop-Process }; exit $Fails
