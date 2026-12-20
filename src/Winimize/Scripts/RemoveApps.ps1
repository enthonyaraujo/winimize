# Only names from the reviewed catalog, never a display-name pattern or a command line.
$ids=$env:WINOPT_SELECTION.Split('|')
if(!([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){
    throw 'O inventário completo exige uma sessão administrativa.'
}
foreach($id in $ids){
    if($id -notmatch '^[A-Za-z0-9.:_~-]+$'){throw 'Identificador inválido'}
}
foreach($id in $ids){
    try {
        if($id.StartsWith('cap:')){
            $name=$id.Substring(4)
            $current=Get-WindowsCapability -Online -Name $name
            if($current.Name -ne $name -or $current.State -ne 'Installed'){throw 'Estado alterado desde a revisão'}
            $r=Remove-WindowsCapability -Online -Name $name
            if($r.RestartNeeded){"Reinicie e verifique · $name"}
            elseif((Get-WindowsCapability -Online -Name $name).State -eq 'NotPresent'){"Removido do computador · $name"}
            else{"Verifique o estado · $name"}
            continue
        }
        if($id.StartsWith('feature:')){
            $name=$id.Substring(8)
            if((Get-WindowsOptionalFeature -Online -FeatureName $name).State -ne 'Enabled'){throw 'Estado alterado desde a revisão'}
            $r=Disable-WindowsOptionalFeature -Online -FeatureName $name -NoRestart
            if($r.RestartNeeded){"Reinicie e verifique · $name"}
            elseif((Get-WindowsOptionalFeature -Online -FeatureName $name).State -eq 'Disabled'){"Desativado no computador · $name"}
            else{"Verifique o estado · $name"}
            continue
        }
        $pkgs=@(Get-AppxPackage -AllUsers -Name $id -PackageTypeFilter Main,Bundle | Where-Object Name -eq $id)
        if($pkgs | Where-Object {$_.IsFramework -or $_.NonRemovable -or $_.IsResourcePackage -or $_.SignatureKind -notin 'Store','System'}){throw 'Pacote protegido ou origem não confirmada'}
        if($pkgs.Count -and (Get-AppxPackage -AllUsers -PackageTypeFilter Main | Where-Object {$_.Name -ne $id -and $_.Dependencies.Name -contains $id})){
            throw 'Outro aplicativo depende deste pacote'
        }
        $bundles=@($pkgs | Where-Object IsBundle)
        if($bundles.Count){$pkgs=$bundles}
        foreach($pkg in $pkgs){
            if($pkg.IsFramework -or $pkg.NonRemovable -or $pkg.IsResourcePackage){throw 'Pacote protegido'}
            Remove-AppxPackage -Package $pkg.PackageFullName -AllUsers -ErrorAction Stop
        }
        $left=@(Get-AppxPackage -AllUsers -Name $id -PackageTypeFilter Main,Bundle | Where-Object {$_.Name -eq $id -and $_.PackageUserInformation.InstallState -contains 'Installed'})
        if($left.Count){throw 'Ainda instalado para uma ou mais contas'}
        "Contas atuais · $id · ausente após verificação"
    }catch{"Falha na remoção · $id · $($_.Exception.Message)"; continue}
    try{
        foreach($p in Get-AppxProvisionedPackage -Online | Where-Object DisplayName -eq $id){
            $null=Remove-AppxProvisionedPackage -Online -PackageName $p.PackageName -ErrorAction Stop
        }
        if(Get-AppxProvisionedPackage -Online | Where-Object DisplayName -eq $id){throw 'Pacote ainda provisionado'}
        "Novas contas · $id · fora da instalação padrão"
    }catch{"Falha em novas contas · $id · $($_.Exception.Message)"}
}
