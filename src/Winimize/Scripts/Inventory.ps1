$admin=$env:WINOPT_SELECTION -eq 'all' -and ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if($env:WINOPT_SELECTION -eq 'all' -and !$admin){throw 'Confirme a elevação para revisar todas as contas.'}
$params=@{}
$future=@()
$optional=@()
if($admin){
    $params.AllUsers=$true
    $future=@(Get-AppxProvisionedPackage -Online | ForEach-Object DisplayName)
    $optional=@(Get-WindowsCapability -Online | Where-Object State -eq Installed | ForEach-Object {"cap:$($_.Name)"})
    $optional+=@(Get-WindowsOptionalFeature -Online | Where-Object State -eq Enabled | ForEach-Object {"feature:$($_.FeatureName)"})
}
$packages=@(Get-AppxPackage @params -PackageTypeFilter Main,Bundle -ErrorAction Stop)
# Staging and provisioning alone do not establish that a user has the app installed.
$installed=@($packages | Where-Object {!$admin -or $_.PackageUserInformation.InstallState -contains 'Installed'})
$blocked=@($packages | Where-Object {$_.NonRemovable -or $_.IsFramework -or $_.IsResourcePackage -or $_.SignatureKind -notin 'Store','System'} | ForEach-Object Name | Sort-Object -Unique)
$current=@($installed | ForEach-Object Name | Sort-Object -Unique)
$unknown=@($packages | Where-Object {$admin -and !$_.PackageUserInformation -and $_.Name -notin $current} | ForEach-Object Name | Sort-Object -Unique)
if(!$admin){
    [pscustomobject]@{Self=$current; Current=$current; Future=@(); Optional=@(); Products=@(); Blocked=$blocked; Unknown=$unknown; Scope='conta atual'} | ConvertTo-Json -Compress
    return
}
$products=@(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*','HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*','HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue |
    Where-Object {$_.DisplayName -match 'Microsoft (Office|365|Word|Excel|PowerPoint|Outlook|Publisher|OneNote|Access|OneDrive|Edge|Teams)' -and $_.DisplayName -notmatch 'WebView|Update|Redistributable'} |
    ForEach-Object { $_.DisplayName + $(if($_.WindowsInstaller){" (MSI)"}elseif($_.UninstallString -match 'ClickToRun'){" (Clique para Executar)"}) } | Sort-Object -Unique)
foreach($base in @([Environment]::GetFolderPath('ProgramFilesX86'),$env:ProgramFiles,$env:LOCALAPPDATA)){
    if(!$base){continue}
    if(Test-Path -LiteralPath (Join-Path $base 'Microsoft\Edge\Application\msedge.exe')){$products+='Microsoft Edge'}
    if(Test-Path -LiteralPath (Join-Path $base 'Microsoft OneDrive\OneDrive.exe')){$products+='Microsoft OneDrive'}
}
if(Test-Path -LiteralPath (Join-Path $env:LOCALAPPDATA 'Microsoft\OneDrive\OneDrive.exe')){$products+='Microsoft OneDrive'}
$sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value
$self=@()
$other=@()
if($admin){
    foreach($pkg in $installed){
        foreach($user in $pkg.PackageUserInformation){
            if($user.InstallState -ne 'Installed'){continue}
            if([string]$user.UserSecurityId -eq $sid){$self+=$pkg.Name}else{$other+=$pkg.Name}
        }
    }
}
[pscustomobject]@{Self=$self; Other=if($admin){,$other}else{$null}; Current=$current; Future=$future; Optional=$optional; Products=@($products | Sort-Object -Unique); Blocked=$blocked; Unknown=$unknown; Scope=if($admin){'contas atuais'}else{'conta atual'}} | ConvertTo-Json -Compress
