using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Winimize;

internal sealed class LegacyValues(bool machine,bool smartDelivery=false) : IValues
{
    const string Journal = @"SOFTWARE\Winimize\Legacy";
    RegistryKey Root => machine ? Registry.LocalMachine : Registry.CurrentUser;
    [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
    static extern int NetGetJoinInformation(string? server, out IntPtr name, out int join);
    [DllImport("netapi32.dll")]
    static extern int NetApiBufferFree(IntPtr name);
    [DllImport("mdmregistration.dll")]
    static extern int IsDeviceRegisteredWithManagement(out bool registered, uint length, IntPtr provider);

    internal static bool Managed()
    {
        try
        {
            int error = NetGetJoinInformation(null, out var name, out var type);
            if (name != IntPtr.Zero) NetApiBufferFree(name);
            return error != 0 || type == 3 || IsDeviceRegisteredWithManagement(out var registered, 0, IntPtr.Zero) != 0 || registered;
        }
        catch { return true; }
    }
    readonly bool managed = Managed();
    internal History Load()
    {
        using var key = Root.OpenSubKey(Journal);
        var data = key?.GetValue("Changes", null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (data == null) return new();
        if (data is not string json || JsonSerializer.Deserialize<History>(json) is not { Changes: not null } h)
            throw new InvalidDataException("Histórico dos scripts inválido.");
        foreach (var (id, record) in h.Changes)
        {
            var row = LegacyCatalog.Items.Append(Delivery.Policy).SingleOrDefault(x => x.Machine == machine && x.Setting.Id == id);
            if (row == null || record == null || record.Applied != row.Setting.Target ||
                record.Before != null && (row.Policy || !LegacyCatalog.Valid(row.Setting, record.Before)))
                throw new InvalidDataException("Cópia inválida. Nenhuma configuração será alterada.");
        }
        // Ignore an interrupted, unchanged attempt from older builds. Do not write on read.
        foreach (var row in LegacyCatalog.Items.Where(x=>x.Machine==machine && x.Module=="Serviços"))
        {
            var s = row.Setting;
            if (h.Changes.GetValueOrDefault(s.Id) is not {Pending:true, Restoring:false, Before:not null} entry) continue;
            if (s.Id==Delivery.ServiceId && Delivery.RefusedThisBoot(entry.DeliveryDeniedUtc)) continue;
            try
            {
                if (Get(s)==entry.Before && Protected(s)) h.Changes.Remove(s.Id);
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                // An inconclusive check must preserve the backup.
            }
        }
        return h;
    }
    internal void Save(History h)
    {
        if (machine && !Local.Admin) throw new UnauthorizedAccessException();
        using var key = Root.CreateSubKey(Journal);
        key.SetValue("Changes",JsonSerializer.Serialize(h),RegistryValueKind.String);
        key.Flush();
    }
    public Value? Get(Setting s)
    {
        var row = LegacyCatalog.Find(s);
        if (row == null || row.Machine != machine) throw new InvalidDataException("Escopo inválido.");
        string name = row.Module == "Serviços" ? "Start" : s.Name;
        using var key = Root.OpenSubKey(s.Path);
        var value = key?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (value == null) return null;
        var kind = key!.GetValueKind(name);
        if (kind is not (RegistryValueKind.DWord or RegistryValueKind.String))
            throw new InvalidDataException("Tipo incompatível.");
        return new(kind.ToString(), value is int n && n < 0 ? ((uint)n).ToString() : value.ToString()!);
    }
    internal static string? Restriction(Setting s, bool machine, bool managed, Value? current)
    {
        if (LegacyCatalog.Find(s) is not { } row || row.Machine != machine) return "Escopo inválido";
        if (managed) return "Gerenciamento externo ou indeterminado";
        if (row.Policy && current != null && current != s.Target) return "Política existente preservada";
        return null;
    }
    public bool Protected(Setting s) => machine && LegacyCatalog.Find(s)?.Module=="Serviços" && LegacyServices.IsProtected(s,smartDelivery);
    public string? Block(Setting s)
    {
        var why = Restriction(s,machine,managed,Get(s));
        if (why != null) return why;
        if (LegacyCatalog.Find(s)?.Module == "Serviços") return LegacyServices.Inspect(s);
        if (s.Name == "AllowNewsAndInterests" && Environment.OSVersion.Version.Build < 22000) return "Exige Windows 11";
        if (!machine && LegacyCatalog.Find(s)!.Policy)
        {
            using var pc = Registry.LocalMachine.OpenSubKey(s.Path);
            if (pc?.GetValue(s.Name) is object value && value.ToString() != s.Target.Data)
                return "Política do computador divergente";
        }
        if (s.Name == "LetAppsRunInBackground")
        {
            using var pc = Root.OpenSubKey(s.Path);
            if (pc?.GetValueNames().Any(x => x.StartsWith(s.Name+"_",StringComparison.OrdinalIgnoreCase)) == true)
                return "Há exceções configuradas para aplicativos";
        }
        return null;
    }
    public void Put(Setting s, Value? value)
    {
        if (machine && !Local.Admin || Block(s) != null || Managed()) throw new UnauthorizedAccessException();
        var entry = Load().Changes.GetValueOrDefault(s.Id);
        if (entry is not { Pending:true } || value != (entry.Restoring ? entry.Before : entry.Applied) ||
            Get(s) != (entry.Restoring ? entry.Applied : entry.Before))
            throw new InvalidOperationException("O estado ou a cópia mudou após a revisão.");
        if (LegacyCatalog.Find(s)?.Module == "Serviços")
        {
            if (value == null) throw new InvalidDataException("Modo de inicialização ausente.");
            if (LegacyServices.Inspect(s,value,entry.Restoring ? entry.Applied : entry.Before,smartDelivery) is string reason)
                throw new IOException(reason);
            return;
        }
        if (value == null)
        {
            using var original = Root.OpenSubKey(s.Path,true) ?? throw new IOException("Chave ausente");
            original.DeleteValue(s.Name);
            original.Flush();
            return;
        }
        if (!LegacyCatalog.Valid(s,value)) throw new InvalidDataException("Valor inválido");
        using var key = Root.CreateSubKey(s.Path);
        if (value.Type == "DWord") key.SetValue(s.Name,unchecked((int)uint.Parse(value.Data)),RegistryValueKind.DWord);
        else key.SetValue(s.Name,value.Data,RegistryValueKind.String);
        key.Flush();
    }
}
