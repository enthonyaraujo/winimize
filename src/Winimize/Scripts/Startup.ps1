$rows=[Collections.Generic.List[object]]::new()
$sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
function Add-Entry($name,$origin,$raw,$owner,$folder=$false,$argsText=''){
    $raw=[Environment]::ExpandEnvironmentVariables([string]$raw).Trim()
    $path=''
    if($raw -match '^"([^"]+)"\s*(.*)$'){$path=$Matches[1];$argsText=$Matches[2]}
    elseif($raw -match '^(.*?\.exe)(?:\s+(.*))?$'){$path=$Matches[1];if($Matches[2]){$argsText=$Matches[2]}}
    $eligible=$false
    $state='Somente leitura'
    if($path -match '^[a-zA-Z]:\\' -and $origin -in @('Run','Pasta') -and $name -and $name.Length -lt 256){
        $file=[IO.Path]::GetFileName($path)
        if($file -in @('Spotify.exe','Discord.exe','steam.exe','EpicGamesLauncher.exe','Teams.exe','ms-teams.exe','Slack.exe','Zoom.exe','Telegram.exe','WhatsApp.exe','Creative Cloud.exe','Battle.net.exe','Skype.exe','Dropbox.exe','OneDrive.exe') -and (Test-Path -LiteralPath $path -PathType Leaf)){
            $kind=if($folder){'StartupFolder'}else{'Run'}
            $approved=[Microsoft.Win32.Registry]::GetValue("HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\$kind",$name,$null)
            if(!$approved -or ($approved.Length -eq 12 -and $approved[0] -in 2,3)){
                $eligible=$true
                $state=if($approved -and $approved[0] -eq 3){'Desativada'}else{'Opcional'}
            }
        }
    }
    $key=if($path -and $owner){"$owner|$($path.ToLowerInvariant())|$argsText"}else{''}
    $rows.Add([pscustomobject]@{Name=[string]$name; Origin=$origin; Key=$key; State=$state; Eligible=$eligible; Folder=$folder; Path=$path})
}
foreach($root in 'HKCU','HKLM','WOW6432Node'){
    $loc=if($root -eq 'WOW6432Node'){'HKLM:\SOFTWARE\WOW6432Node'}else{"$root" + ':\Software'}
    $reg=Get-Item "$loc\Microsoft\Windows\CurrentVersion\Run" -ErrorAction SilentlyContinue
    if($reg){
        foreach($name in $reg.GetValueNames()){
            Add-Entry $name $(if($root -eq 'HKCU'){'Run'}else{$root}) $reg.GetValue($name) $sid
        }
    }
}
$wsh=New-Object -ComObject WScript.Shell
foreach($folder in 'Startup','CommonStartup'){
    foreach($f in Get-ChildItem -LiteralPath ([Environment]::GetFolderPath($folder)) -Filter '*.lnk' -File -ErrorAction SilentlyContinue){
        $link=$wsh.CreateShortcut($f.FullName)
        Add-Entry $f.Name $(if($folder -eq 'Startup'){'Pasta'}else{'Pasta comum'}) $link.TargetPath $sid $true $link.Arguments
    }
}
foreach($task in Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object {$_.TaskPath -notlike '\Microsoft\*' -and $_.Triggers.CimClass.CimClassName -contains 'MSFT_TaskLogonTrigger'}){
    $owner=$task.Principal.UserId
    if($owner -eq [Security.Principal.WindowsIdentity]::GetCurrent().Name){$owner=$sid}
    foreach($a in $task.Actions){Add-Entry $task.TaskName 'Tarefa' $a.Execute $owner $false $a.Arguments}
}
ConvertTo-Json -InputObject @($rows.ToArray()) -Compress
