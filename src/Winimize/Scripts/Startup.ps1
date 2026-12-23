$rows=[Collections.Generic.List[object]]::new()
$sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$publishers=@{
 'Spotify.exe'='Spotify AB'; 'Discord.exe'='Discord Inc.'; 'steam.exe'='Valve Corp.|Valve Corporation'
 'EpicGamesLauncher.exe'='Epic Games Inc.'; 'Teams.exe'='Microsoft Corporation'; 'ms-teams.exe'='Microsoft Corporation'
 'Slack.exe'='Slack Technologies, LLC|Slack Technologies, Inc.'; 'Zoom.exe'='Zoom Video Communications, Inc.|Zoom Communications, Inc.'
 'Telegram.exe'='Telegram FZ-LLC|Telegram Messenger Inc.'; 'WhatsApp.exe'='WhatsApp LLC|WhatsApp Inc.'
 'Creative Cloud.exe'='Adobe Inc.|Adobe Systems Incorporated'; 'Battle.net.exe'='Blizzard Entertainment, Inc.'
 'Skype.exe'='Microsoft Corporation|Skype Software Sarl'; 'Dropbox.exe'='Dropbox, Inc.'; 'OneDrive.exe'='Microsoft Corporation'
}
$fixed=@([IO.DriveInfo]::GetDrives() | Where-Object DriveType -eq Fixed | ForEach-Object Name)
function Test-LocalPath($p){
    if($p -notmatch '^[a-zA-Z]:\\' -or $p.Substring(0,3) -notin $fixed){return $false}
    try {
        $absolute=[IO.Path]::GetFullPath($p)
        $parent=[IO.Path]::GetPathRoot($absolute)
        foreach($part in $absolute.Substring($parent.Length).Split('\')){
            $parent=[IO.Path]::Combine($parent,$part)
            if(([IO.File]::GetAttributes($parent) -band [IO.FileAttributes]::ReparsePoint) -ne 0){return $false}
        }
        return $true
    }catch{return $false}
}
function Add-Entry($name,$origin,$raw,$owner,$folder=$false,$argsText='',$declaredState=$null,$source='',$actions=$null){
    $raw=[Environment]::ExpandEnvironmentVariables([string]$raw).Trim()
    $path=''
    if($raw -match '^"([^"]+)"\s*(.*)$'){$path=$Matches[1];$argsText=$Matches[2]}
    elseif($raw -match '^(.*?\.exe)(?:\s+(.*))?$'){$path=$Matches[1];if($Matches[2]){$argsText=$Matches[2]}}
    $eligible=$false
    $publisher=''
    $fingerprint=''
    $state='Somente leitura'
    $enabled=$null
    if($path -match '^[a-zA-Z]:\\' -and $origin -in @('Run','Pasta') -and $name -and $name.Length -lt 256){
        $file=[IO.Path]::GetFileName($path)
        $local=Test-LocalPath $path
        if(!$local){
            $state='Alvo não verificado'
            if($path.Substring(0,3) -in $fixed -and (Test-LocalPath ([IO.Path]::GetDirectoryName($path))) -and !(Test-Path -LiteralPath $path -PathType Leaf -ErrorAction SilentlyContinue)){$state='Possível órfã'}
        }
        if($local -and $publishers.ContainsKey($file)){
            $sig=Get-AuthenticodeSignature -LiteralPath $path -ErrorAction SilentlyContinue
            if($sig.Status -eq 'Valid'){
                $publisher=$sig.SignerCertificate.GetNameInfo([Security.Cryptography.X509Certificates.X509NameType]::SimpleName,$false)
            }
            $state='Editora não confirmada'
        }
        if($publisher -and $publisher -in ($publishers[$file] -split '\|')){
            $fingerprint=$sig.SignerCertificate.Thumbprint
            $state='Formato desconhecido'
        }
    }
    if($origin -in 'Run','Pasta','Pasta comum','HKLM','WOW6432Node'){
        $kind=if($folder){'StartupFolder'}elseif($origin -eq 'WOW6432Node'){'Run32'}else{'Run'}
        $hive=if($origin -in 'Run','Pasta'){'HKEY_CURRENT_USER'}else{'HKEY_LOCAL_MACHINE'}
        try {
            $approved=[Microsoft.Win32.Registry]::GetValue("$hive\Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\$kind",$name,$null)
            $flag=if($null -eq $approved){2}elseif($approved -is [byte[]] -and $approved.Length -eq 12){[BitConverter]::ToUInt32($approved,0)}else{-1}
            if($flag -in 0,1,2,3,6,7){
                $enabled=($flag -band 1) -eq 0
                if($name -and $name.Length -lt 256){
                    $eligible=$true
                    $state=if($enabled){'Ativada'}else{'Desativada'}
                }
            }
        }catch{$state='Não foi possível consultar a preferência'}
    }
    if($origin -in 'Tarefa','Pacote' -or $origin -like 'RunOnce *'){
        $enabled=$declaredState
        $eligible=($null -ne $enabled -and $source.Length -gt 0)
        if($eligible){$state=if($enabled){'Ativada'}else{'Desativada'}}
    }
    $key=if($path -and $owner){"$owner|$($path.ToLowerInvariant())|$argsText"}else{"$owner|$raw|$argsText"}
    if($origin -eq 'Tarefa' -and $actions.Count -gt 1){
        $key+='|'+($actions | Select-Object Execute,Arguments,WorkingDirectory,ClassId | ConvertTo-Json -Compress)
    }
    $rows.Add([pscustomobject]@{Name=[string]$name; Origin=$origin; Key=$key; State=$state; Eligible=$eligible; Folder=$folder; Path=$path; Publisher=$publisher; Signer=$fingerprint; Enabled=$enabled; Source=$source})
}
foreach($root in 'HKCU','HKLM','WOW6432Node'){
    $loc=if($root -eq 'WOW6432Node'){'HKLM:\SOFTWARE\WOW6432Node'}else{"$root" + ':\Software'}
    $oncePath="$loc\Microsoft\Windows\CurrentVersion\RunOnce"
    $once=Get-Item $oncePath -ErrorAction SilentlyContinue
    $held=Get-Item "$oncePath\Winimize.Disabled" -ErrorAction SilentlyContinue
    foreach($key in @($once,$held)){
        if(!$key){continue}
        foreach($name in $key.GetValueNames()){
            $active=$key -eq $once
            $conflict=$once -and $held -and $name -in $once.GetValueNames() -and $name -in $held.GetValueNames()
            if($conflict -and !$active){continue}
            $value=$key.GetValue($name,$null,[Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
            $source=''
            if(!$conflict -and $name -and $value -is [string] -and $value.Length){
                $source=[BitConverter]::ToString([Security.Cryptography.SHA256]::Create().ComputeHash([Text.Encoding]::Unicode.GetBytes($value)))
            }
            Add-Entry $name "RunOnce $root" $value $sid $false '' $active $source
        }
    }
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
        if(!(Test-LocalPath $f.FullName)){continue}
        $link=$wsh.CreateShortcut($f.FullName)
        Add-Entry $f.Name $(if($folder -eq 'Startup'){'Pasta'}else{'Pasta comum'}) $link.TargetPath $sid $true $link.Arguments
    }
}
foreach($task in Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object {$_.TaskPath -notlike '\Microsoft\*' -and $_.Triggers.CimClass.CimClassName -contains 'MSFT_TaskLogonTrigger'}){
    $owner=$task.Principal.UserId
    if($owner -eq [Security.Principal.WindowsIdentity]::GetCurrent().Name){$owner=$sid}
    $triggers=@($task.Triggers | Where-Object {$_.CimClass.CimClassName -eq 'MSFT_TaskLogonTrigger' -and $_.Enabled -ne $false})
    $active=if($triggers.Count -gt 0){$task.State -ne 'Disabled' -and $task.Settings.Enabled -ne $false}else{$null}
    $a=$task.Actions[0]
    $source=$task.TaskPath+$task.TaskName
    Add-Entry $task.TaskName 'Tarefa' $a.Execute $owner $false $a.Arguments $active $source $task.Actions
}
foreach($app in Get-AppxPackage -ErrorAction SilentlyContinue){
    try{
        $manifest=Get-AppxPackageManifest -Package $app.PackageFullName -ErrorAction Stop
        foreach($entry in $manifest.SelectNodes("//*[local-name()='StartupTask']")){
            $stamp=Get-ItemPropertyValue -LiteralPath "HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\$($app.PackageFamilyName)\$($entry.TaskId)" -Name State -ErrorAction SilentlyContinue
            $active=if($null -ne $stamp -and $stamp -in 0,1,2,3,4){$stamp -in 2,4}else{$null}
            $source=if($stamp -in 0,1,2 -and $null -ne $stamp -and $entry.TaskId -match '^[^\\/]+$'){"$($app.PackageFamilyName)\$($entry.TaskId)"}else{''}
            Add-Entry "$($app.Name) · $($entry.TaskId)" 'Pacote' '' $sid $false '' $active $source
        }
    }catch{}
}
ConvertTo-Json -InputObject @($rows.ToArray()) -Compress
