$ErrorActionPreference='SilentlyContinue'
$names='SysMain TrkWks InventorySvc dptftcs DoSvc DPS WdiServiceHost WdiSystemHost PcaSvc whesvc DusmSvc CDPSvc WerSvc wercplsupport MapsBroker PhoneSvc RetailDemo wisvc WpcMonSvc WalletService cplspcon MicrosoftEdgeElevationService edgeupdate edgeupdatem WSearch RmSvc lfsvc'.Split(' ')
$services=Get-CimInstance Win32_Service
$first=@{}
Get-Process | ForEach-Object {if($_.CPU -ne $null){$first[$_.Id]=@($_.StartTime,$_.CPU)}}
$watch=[Diagnostics.Stopwatch]::StartNew()
Start-Sleep -Milliseconds 2000
$latest=@{}
Get-Process | ForEach-Object {$latest[$_.Id]=$_}
$elapsed=$watch.Elapsed.TotalSeconds
foreach($name in $names){
    $s=$services | Where-Object Name -eq $name
    if(!$s){"$name · indisponível";continue}
    $deps=(Get-Service -Name $name).DependentServices.Name -join ', '
    $why=if($name -in 'MapsBroker','PhoneSvc','CDPSvc','RetailDemo','wisvc','WalletService'){'avaliar se houver uso recorrente'}elseif($name -in 'InventorySvc','dptftcs','whesvc','cplspcon'){'origem a confirmar'}else{'preservar função do sistema'}
    $id=[int]$s.ProcessId
    $now=$latest[$id]
    $use='CPU indisponível'
    if($id -gt 0 -and $first[$id] -and $now.StartTime -and $now.StartTime -eq $first[$id][0] -and $now.CPU -ge $first[$id][1]){
        $pct=[math]::Round(100*($now.CPU-$first[$id][1])/$elapsed/[Environment]::ProcessorCount,2)
        $shared=@($services | Where-Object ProcessId -eq $id)
        $use="PID $id · $pct% de CPU do processo"
        if($shared.Count -gt 1){$use+=" compartilhado com $($shared.Count-1) outros serviços"}
    }
    "$name · $use · $($s.State) · $($s.StartMode) · $($s.DisplayName) · $why $(if($deps){"· dependentes: $deps"})"
}
''
'Tarefas visíveis nesta conta · nenhuma será desativada'
$peaks=@($env:WINOPT_SELECTION -split ',' | Where-Object {$_ -match '^[0-9]{18}$'} | Select-Object -First 30 | ForEach-Object {[long]$_})
if($peaks.Count){'Horários de CPU alta na última análise · coincidências de até 3 segundos não comprovam a causa.'}
$tasks=@(Get-ScheduledTask | Sort-Object TaskPath,TaskName)
$destinations=@{}
foreach($task in $tasks){
    foreach($action in $task.Actions){
        if(!$action.Execute){continue}
        $key="$($task.Principal.UserId)|$($action.Execute)|$($action.Arguments)"
        $destinations[$key]++
    }
}
$tasks | ForEach-Object {
    $task=$_
    $triggers=@($task.Triggers | ForEach-Object {($_.CimClass.CimClassName -replace '^MSFT_Task','')+' '+$_.Repetition.Interval})
    $info=$task | Get-ScheduledTaskInfo -ErrorAction SilentlyContinue
    $last=if($info -and $info.LastRunTime.Year -gt 2000){$info.LastRunTime.ToString('g')}else{'sem registro'}
    $notes=@()
    if($info.LastRunTime -and $peaks.Count){
        $ticks=$info.LastRunTime.ToUniversalTime().Ticks
        foreach($peak in $peaks){
            if([math]::Abs($peak-$ticks) -le 30000000){$notes+='próxima de pico de CPU';break}
        }
    }
    foreach($action in $task.Actions){
        $target=[Environment]::ExpandEnvironmentVariables([string]$action.Execute).Trim('"')
        if(!$target){continue}
        if($destinations["$($task.Principal.UserId)|$($action.Execute)|$($action.Arguments)"] -gt 1){$notes+='ação repetida'}
        if($target -match '^[a-zA-Z]:\\' -and $target.StartsWith($env:SystemRoot+'\',[StringComparison]::OrdinalIgnoreCase) -and !(Test-Path -LiteralPath $target -PathType Leaf)){$notes+='destino a verificar'}
    }
    foreach($trigger in $task.Triggers){
        try{
            if($trigger.Repetition.Interval -and [Xml.XmlConvert]::ToTimeSpan($trigger.Repetition.Interval).TotalMinutes -le 15){$notes+='intervalo de até 15 min'}
        }catch{}
    }
    if($info.LastRunTime -ge (Get-Date).AddMinutes(-5)){$notes+='execução nos últimos 5 min'}
    "$($notes -join ' · ') $($task.State) · $($task.TaskPath)$($task.TaskName) · autor declarado $($task.Author) · $($triggers -join ', ') · última execução $last"
}
