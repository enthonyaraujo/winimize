$ErrorActionPreference='SilentlyContinue'
$boot=Get-WinEvent -FilterHashtable @{LogName='Microsoft-Windows-Diagnostics-Performance/Operational';Id=100} -MaxEvents 1 -ErrorAction SilentlyContinue
$duration=$null
if($boot -and $boot.TimeCreated -gt (Get-CimInstance Win32_OperatingSystem).LastBootUpTime){
    $data=([xml]$boot.ToXml()).Event.EventData.Data
    $ms=($data | Where-Object Name -eq 'BootTime').'#text'
    if($ms -as [int]){$duration=[double]$ms/1000}
}
$mp=Get-MpComputerStatus
$fw=@(Get-NetFirewallProfile -PolicyStore ActiveStore)
$services=@(Get-Service | Where-Object Status -eq Running)
[pscustomobject]@{
    Services=if($services.Count){$services.Count}else{$null}
    BootSeconds=$duration
    Defender=if($mp -and $null -ne $mp.RealTimeProtectionEnabled){[bool]($mp.AntivirusEnabled -and $mp.RealTimeProtectionEnabled)}else{$null}
    Firewall=if($fw.Count -eq 3){@($fw | Where-Object {$_.Enabled -ne 'True'}).Count -eq 0}else{$null}
} | ConvertTo-Json -Compress
