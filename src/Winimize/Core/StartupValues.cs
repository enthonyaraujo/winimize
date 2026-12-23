using Microsoft.Win32;

namespace Winimize;

// Only resolve settings from the current scan. History supplies values, never paths or commands.
internal sealed class StartupValues(IEnumerable<Launch> entries) : IValues
{
    readonly Dictionary<string, Launch> targets = entries.Where(x => x.Eligible)
        .DistinctBy(x => x.Setting.Id).ToDictionary(x => x.Setting.Id);

    Launch Resolve(Setting item)
    {
        if (!targets.TryGetValue(item.Id, out var entry) || (!entry.Once && entry.Origin is not
            ("Run" or "Pasta" or "HKLM" or "WOW6432Node" or "Pasta comum" or "Tarefa" or "Pacote")) ||
            item.Path != entry.Setting.Path || item.Name != entry.Setting.Name)
            throw new InvalidDataException("Origem de inicialização inválida.");
        if (entry.Origin == "Pacote" && (entry.Source.Split('\\') is not [var family, var task] ||
            family.Length == 0 || task.Length == 0 || entry.Source.Contains('/')))
            throw new InvalidDataException("Pacote inválido.");
        return entry;
    }

    static dynamic Scheduled(string path)
    {
        if (!path.StartsWith('\\') || path.StartsWith(@"\Microsoft\", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Tarefa inválida.");
        dynamic scheduler = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true)!)!;
        scheduler.Connect();
        return scheduler.GetFolder(@"\").GetTask(path);
    }

    // Never load executable commands from the backup. Keep them under the original hive and ACL.
    static Value RunOnce(Launch entry, Setting item, bool? enable = null)
    {
        var root = entry.Machine ? Registry.LocalMachine : Registry.CurrentUser;
        using var live = root.OpenSubKey(item.Path, enable.HasValue) ?? throw new IOException("RunOnce ausente.");
        const string folder = "Winimize.Disabled";
        using var held = enable == false ? live.CreateSubKey(folder) : live.OpenSubKey(folder, enable.HasValue);
        object? Read(RegistryKey? key) => key?.GetValue(item.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        var current = Read(live);
        var paused = Read(held);
        if ((current == null) == (paused == null) || (current ?? paused) is not string command ||
            BitConverter.ToString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.Unicode.GetBytes(command))) != entry.Source)
            throw new IOException("A entrada temporária mudou ou tem uma cópia conflitante.");
        if (enable == null || enable == (current != null)) return Value.Dword(current == null ? 0 : 1);
        var from = enable.Value ? held! : live;
        var to = enable.Value ? live : held!;
        var kind = from.GetValueKind(item.Name);
        if (kind is not (RegistryValueKind.String or RegistryValueKind.ExpandString)) throw new InvalidDataException();
        to.SetValue(item.Name, command, kind);
        if (Read(to) as string != command || Read(from) as string != command) throw new IOException("Cópia não confirmada.");
        from.DeleteValue(item.Name);
        return Value.Dword(enable.Value ? 1 : 0);
    }

    public Value? Get(Setting item)
    {
        var entry = Resolve(item);
        if (entry.Once) return RunOnce(entry, item);
        if (entry.Origin == "Tarefa") return Value.Dword((bool)Scheduled(item.Path).Enabled ? 1 : 0);
        using var key = (entry.Machine ? Registry.LocalMachine : Registry.CurrentUser).OpenSubKey(item.Path);
        var raw = key?.GetValue(item.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (entry.Origin == "Pacote")
        {
            if (raw is int state && state is 0 or 1 or 2) return Value.Dword(state);
            throw new IOException("Estado do pacote indisponível ou controlado por política.");
        }
        if (raw == null) return null;
        if (raw is byte[] bytes && key!.GetValueKind(item.Name) == RegistryValueKind.Binary)
            return new("Binary", Convert.ToBase64String(bytes));
        throw new IOException("Preferência de inicialização incompatível.");
    }

    public string? Block(Setting item) => null;

    public void Put(Setting item, Value? value)
    {
        var entry = Resolve(item);
        if (!Planner.Compatible(entry.Setting, value)) throw new InvalidDataException("Valor incompatível.");
        if (entry.Once)
        {
            if (value == null) throw new InvalidDataException();
            RunOnce(entry, item, value.Data == "1");
            return;
        }
        if (entry.Origin == "Tarefa")
        {
            if (value == null) throw new InvalidDataException();
            Scheduled(item.Path).Enabled = value.Data == "1";
            return;
        }
        if (entry.Origin == "Pacote")
        {
            using var package = Registry.CurrentUser.OpenSubKey(item.Path, true) ?? throw new IOException("Pacote ausente.");
            if (value == null) throw new InvalidDataException();
            package.SetValue("State", int.Parse(value.Data), RegistryValueKind.DWord);
            return;
        }
        var root = entry.Machine ? Registry.LocalMachine : Registry.CurrentUser;
        using var key = root.CreateSubKey(item.Path);
        if (value == null) key.DeleteValue(item.Name, false);
        else key.SetValue(item.Name, Convert.FromBase64String(value.Data), RegistryValueKind.Binary);
    }
}
