$ErrorActionPreference='SilentlyContinue'
$s=Get-MpComputerStatus
if($s){"Defender · antivírus ativo: $($s.AntivirusEnabled) · tempo real: $($s.RealTimeProtectionEnabled)"}else{'Estado do Defender indisponível'}
$prefs=Get-MpPreference
if(!$prefs -or !$prefs.ExclusionPath -or $prefs.ExclusionPath -match 'N/A'){
    'Exclusão da Steam · lista indisponível ou vazia nesta sessão'
}elseif($prefs.ExclusionPath -match '\\Steam\\steamapps\\?$'){
    'Atenção · há uma exclusão da Steam visível. Revise na Segurança do Windows.'
}else{'Exclusão explícita Steam\steamapps não encontrada na lista visível.'}
if(Get-Command New-MpPerformanceRecording){'Analisador instalado. Consulte as instruções da Microsoft para registrar uma verificação.'}else{'Analisador indisponível nesta sessão.'}
''
$wsl=Get-ChildItem 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Lxss' | Get-ItemProperty | Where-Object Version -eq 2
if($wsl){
    'WSL 2 detectado'
    $ini=Join-Path $env:USERPROFILE '.wslconfig'
    $setting='Sem configuração explícita. O padrão depende da versão.'
    $section=''
    foreach($line in Get-Content -LiteralPath $ini){
        if($line -match '^\s*\[([^\]]+)\]'){$section=$Matches[1]}
        if($section -eq 'experimental' -and $line -match '^\s*autoMemoryReclaim\s*=\s*(\w+)'){$setting="autoMemoryReclaim = $($Matches[1])"}
    }
    $setting
    if($setting -match '=\s*disabled'){'Em Configurações do WSL, avalie a recuperação gradual. Preserve seus limites e as máquinas ativas.'}
}else{'WSL 2 · nenhuma distribuição identificada nesta conta.'}
