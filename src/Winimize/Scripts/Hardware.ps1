$ErrorActionPreference='SilentlyContinue'
$cpu=@(Get-CimInstance Win32_Processor)
$ram=@(Get-CimInstance Win32_PhysicalMemory)
$gpu=@(Get-CimInstance Win32_VideoController)
$disk=Get-Partition -DriveLetter $env:SystemDrive.Substring(0,1) | Get-Disk
$volume=Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='$env:SystemDrive'"
$os=Get-CimInstance Win32_OperatingSystem
$computer=Get-CimInstance Win32_ComputerSystem
$apps=Get-StartApps -ErrorAction SilentlyContinue
$services=Get-Service -ErrorAction SilentlyContinue | Where-Object Status -eq Running
$details=@($os.Caption+' · '+$os.OSArchitecture+' · build '+$os.BuildNumber)
foreach($c in $cpu){$details+=@($c.Name+" · "+$c.NumberOfCores+" núcleos / "+$c.NumberOfLogicalProcessors+" lógicos")}
$types=@{24='DDR3';26='DDR4';34='DDR5';30='LPDDR4';35='LPDDR5'}
foreach($r in $ram){$details+=("$($r.DeviceLocator) · $([math]::Round($r.Capacity/1GB)) GB $($types[[int]$r.SMBIOSMemoryType]) · $($r.ConfiguredClockSpeed) MT/s")}
foreach($g in $gpu){$details+=("$($g.Name) · driver $($g.DriverVersion)")}
foreach($d in Get-PhysicalDisk){$details+=("$($d.FriendlyName) · $($d.MediaType) $($d.BusType) · $([math]::Round($d.Size/1GB)) GB")}
foreach($d in Get-CimInstance Win32_LogicalDisk -Filter 'DriveType=3'){$details+=("$($d.DeviceID)  $([math]::Round($d.FreeSpace/1GB)) GB livres de $([math]::Round($d.Size/1GB)) GB")}
[pscustomobject]@{
Model=[string]$computer.Model
Windows=[string]$os.Caption
Apps=if($apps){@($apps.AppID | Sort-Object -Unique).Count}else{$null}
Services=if($services){@($services).Count}else{$null}
Cpu=[string]$cpu[0].Name
Ram=if($ram.Count){"$([math]::Round(($ram | Measure-Object Capacity -Sum).Sum/1GB)) GB instalados"}else{'Indisponível'}
Gpu=[string]($gpu.Name -join ' + ')
Disk=if($volume.Size){"$env:SystemDrive $($disk.BusType) · $([math]::Round($volume.FreeSpace/1GB)) GB livres de $([math]::Round($volume.Size/1GB)) GB"}else{'Indisponível'}
Details=($details -join [Environment]::NewLine)
} | ConvertTo-Json -Compress
