using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Winimize;

internal static class LegacyServices
{
    internal static string? Impact(string name) => name switch
    {
        "MicrosoftEdgeElevationService" => "Pode impedir operações do Edge que exigem privilégios elevados.",
        "edgeupdate" or "edgeupdatem" => "Pode impedir atualizações automáticas e correções de segurança do Edge.",
        "WSearch" => "Interrompe a indexação e pode tornar a pesquisa de arquivos e emails mais lenta.",
        "RmSvc" => "Pode afetar o modo avião e os controles de rádio sem fio.",
        "lfsvc" => "Pode impedir o uso da localização por aplicativos.",
        "SysMain" => "Pode aumentar o tempo de abertura de programas e do Windows.",
        "TrkWks" => "Pode impedir a atualização de links para arquivos movidos.",
        "InventorySvc" => "Pode afetar inventário de aplicativos e verificações de compatibilidade.",
        "dptftcs" => "Pode afetar o gerenciamento térmico e de energia do fabricante.",
        "DoSvc" => "Pode afetar Windows Update e Store. O Winimize não força a parada. Confira o resultado após reiniciar.",
        "DPS" => "Interrompe diagnósticos e solução automática de problemas.",
        "WdiServiceHost" or "WdiSystemHost" => "Impede a execução de diagnósticos do Windows.",
        "PcaSvc" => "Interrompe o assistente de compatibilidade de programas.",
        "whesvc" or "cplspcon" => "Verifique o fornecedor antes de desativar. Pode interromper funções do equipamento.",
        "DusmSvc" => "Pode interromper a medição de dados e limites de rede.",
        "CDPSvc" => "Interrompe funções de dispositivos conectados.",
        "WerSvc" or "wercplsupport" => "Pode impedir análises e relatórios de erros do Windows.",
        "wisvc" => "Pode interromper o recebimento de versões do Windows Insider.",
        "WpcMonSvc" => "Afeta o controle parental do Windows e a supervisão de contas.",
        "MapsBroker" => "Impede o acesso a mapas baixados e sua atualização.",
        "PhoneSvc" => "Impede recursos de telefonia do computador.",
        "RetailDemo" => "Impede o modo de demonstração comercial.",
        "WalletService" => "Pode interromper aplicativos que usam a carteira digital.",
        _ => null
    };
    internal static string? Check(string name, int start, bool delayed, bool independent)
    {
        if (Impact(name) == null) return "Serviço preservado";
        if (start is not (2 or 3 or 4) || delayed) return "Inicialização especial preservada";
        if (!independent) return "Dependentes presentes ou consulta indisponível";
        return null;
    }
    const string Library = "advapi32.dll";
    const uint QueryConfig = 1, QueryStatus = 4, EnumerateDependents = 8, ChangeConfig = 2, NoChange = uint.MaxValue;
    const uint LaunchProtected = 12; // SERVICE_CONFIG_LAUNCH_PROTECTED
    [DllImport(Library, CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr OpenSCManager(string? machine, string? db, uint access);
    [DllImport(Library, CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr OpenService(IntPtr manager, string service, uint access);
    [DllImport(Library, EntryPoint="QueryServiceConfig2W", ExactSpelling=true, SetLastError=true)]
    static extern bool QueryServiceConfig2(IntPtr service,uint infoLevel,out uint protection,uint size,out uint needed);
    [DllImport(Library,SetLastError=true)]
    static extern bool QueryServiceStatusEx(IntPtr service,uint level,[Out] uint[] status,uint size,out uint needed);
    [DllImport(Library)]
    static extern bool CloseServiceHandle(IntPtr handle);
    [DllImport(Library, CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool EnumDependentServices(IntPtr service, uint state, IntPtr buffer, uint size, out uint needed, out uint count);
    [DllImport(Library, CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool ChangeServiceConfig(IntPtr service, uint type, uint start, uint error, IntPtr binary,
        IntPtr group, IntPtr tag, IntPtr deps, IntPtr account, IntPtr password, IntPtr display);

    static T WithService<T>(Setting s,uint access,Func<IntPtr,T> action)
    {
        if (LegacyCatalog.Find(s) is not { Module:"Serviços" } || Impact(s.Name) == null)
            throw new InvalidDataException("Serviço fora do catálogo.");
        var manager = OpenSCManager(null,null,1);
        if (manager == IntPtr.Zero) throw new Win32Exception();
        try
        {
            var service = OpenService(manager,s.Name,QueryConfig | access);
            if (service == IntPtr.Zero) throw new Win32Exception();
            try { return action(service); }
            finally { CloseServiceHandle(service); }
        }
        finally { CloseServiceHandle(manager); }
    }

    static bool ProtectedHandle(IntPtr service)
    {
        if (!QueryServiceConfig2(service,LaunchProtected,out uint level,sizeof(uint),out _))
            throw new Win32Exception();
        return level!=0;
    }
    static uint State(IntPtr service)
    {
        // SERVICE_STATUS_PROCESS contains nine DWORDs, with dwCurrentState second.
        var status = new uint[9];
        if (!QueryServiceStatusEx(service,0,status,9*sizeof(uint),out _)) throw new Win32Exception();
        return status[1];
    }
    internal static uint ServiceState(Setting s) => WithService(s,QueryStatus,State);
    internal static uint DeliveryState() => ServiceState(Delivery.Service);
    internal static bool Preserve(bool delivery,bool smart,bool protection,uint state) =>
        protection && !(delivery && smart && state==1); // SERVICE_STOPPED
    static bool Preserve(Setting s,IntPtr service,bool smart)
    {
        bool protection = ProtectedHandle(service);
        bool delivery = s==Delivery.Service;
        return Preserve(delivery,smart,protection,delivery && smart && protection ? State(service) : 0);
    }
    internal static bool IsProtected(Setting s,bool smart=false) =>
        WithService(s,smart && s==Delivery.Service ? QueryStatus : 0,handle=>Preserve(s,handle,smart));

    // Only change the startup mode. Never stop, restart or reconfigure the binary of a service.
    internal static string? Inspect(Setting s, Value? target = null, Value? expected = null,bool smart=false)
    {
        if (target != null && (!Local.Admin || !LegacyCatalog.Valid(s,target) || expected == null))
            throw new UnauthorizedAccessException();
        uint access = EnumerateDependents | (target == null ? 0u : ChangeConfig);
        if (smart && s==Delivery.Service) access |= QueryStatus;
        return WithService<string?>(s,access,service =>
        {
            using var key = Registry.LocalMachine.OpenSubKey(s.Path);
            if (key?.GetValue("Start") is not int start) return "Serviço indisponível";
            bool independent = EnumDependentServices(service,3,IntPtr.Zero,0,out var needed,out var count) && needed == 0 && count == 0;
            var reason = Check(s.Name,start,key.GetValue("DelayedAutoStart") is 1,independent || start == 4);
            if (reason != null || target == null) return reason;
            if (expected != Value.Dword(start)) throw new IOException("O serviço foi alterado.");
            if (Preserve(s,service,smart)) return Planner.ProtectionReason;
            if (!ChangeServiceConfig(service,NoChange,uint.Parse(target.Data),NoChange,0,0,0,0,0,0,0))
                throw new Win32Exception();
            return null;
        });
    }
}
