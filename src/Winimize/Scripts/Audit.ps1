$ErrorActionPreference='SilentlyContinue'
$names='SysMain TrkWks InventorySvc dptftcs DoSvc DPS WdiServiceHost WdiSystemHost PcaSvc whesvc DusmSvc CDPSvc WerSvc wercplsupport MapsBroker PhoneSvc RetailDemo wisvc WpcMonSvc WalletService cplspcon'.Split(' ')
$services=Get-CimInstance Win32_Service
foreach($name in $names){
    $s=$services | Where-Object Name -eq $name
    if(!$s){"$name · indisponível";continue}
    $deps=(Get-Service -Name $name).DependentServices.Name -join ', '
    $why=if($name -in 'MapsBroker','PhoneSvc','CDPSvc','RetailDemo','wisvc','WalletService'){'avaliar se houver uso recorrente'}elseif($name -in 'InventorySvc','dptftcs','whesvc','cplspcon'){'origem a confirmar'}else{'preservar função do sistema'}
    "$name · $($s.State) · $($s.StartMode) · $($s.DisplayName) · $why $(if($deps){"· dependentes: $deps"})"
}
''
'Tarefas visíveis nesta conta · nenhuma será desativada'
Get-ScheduledTask | Sort-Object TaskPath,TaskName | ForEach-Object {"$($_.State) · $($_.TaskPath)$($_.TaskName)"}
