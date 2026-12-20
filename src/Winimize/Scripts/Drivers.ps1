$pc=Get-CimInstance Win32_ComputerSystem
$board=Get-CimInstance Win32_BaseBoard -ErrorAction SilentlyContinue | Select-Object -First 1
$drivers=@{}
foreach($d in Get-CimInstance Win32_PnPSignedDriver){if($d.DeviceID){$drivers[$d.DeviceID]=$d}}
$rows=foreach($p in Get-CimInstance Win32_PnPEntity){
    if(!$p.Present -or !$p.DeviceID){continue}
    $d=$drivers[$p.DeviceID]
    $code=[int]$p.ConfigManagerErrorCode
    if(!$code -and (!$d -or ($d.DriverProviderName -in 'Microsoft','Microsoft Corporation' -and $p.Manufacturer -in 'Microsoft','Microsoft Corporation','(Standard system devices)'))){continue}
    [pscustomobject]@{Name=if($p.Name){[string]$p.Name}else{'Dispositivo desconhecido'}; Maker=[string]$p.Manufacturer
        Provider=[string]$d.DriverProviderName; Version=[string]$d.DriverVersion; Code=$code
        Hardware=if($p.HardwareID){[string]($p.HardwareID | Select-Object -First 1)}else{''}; Class=[string]$p.PNPClass}
}
[pscustomobject]@{ComputerMaker=[string]$pc.Manufacturer; Model=[string]$pc.Model; Devices=@($rows)
    Board=[string]$board.Product; BoardMaker=[string]$board.Manufacturer
    SystemCode=if($pc.Manufacturer -match '^Dell' -and $pc.SystemSKUNumber -match '^[0-9a-f]{4}$'){[string]$pc.SystemSKUNumber}else{''}
} | ConvertTo-Json -Depth 4 -Compress
