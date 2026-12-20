using Microsoft.Win32;

namespace Winimize;

internal sealed class UserRegistry(Preview? projected = null) : IValues
{
    const string AppPrivacy = @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy";
    const string Dsh = @"SOFTWARE\Policies\Microsoft\Dsh";
    // Preview only. Actual writes always use a fresh, unprojected view of the PC.
    object? Policy(string path,string name)
    {
        var change = projected?.Changes.FirstOrDefault(c=>c.Item.Name == name &&
            string.Equals(c.Item.Path,path,StringComparison.OrdinalIgnoreCase));
        if (change != null) return change.To == null ? null : int.Parse(change.To.Data);
        using var key = Registry.LocalMachine.OpenSubKey(path);
        return key?.GetValue(name);
    }
    public Value? Get(Setting item)
    {
        using var key = Registry.CurrentUser.OpenSubKey(item.Path);
        var obj = key?.GetValue(item.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (obj == null) return null;
        var kind = key!.GetValueKind(item.Name);
        if (kind is not (RegistryValueKind.DWord or RegistryValueKind.String or RegistryValueKind.Binary))
            throw new InvalidDataException("Formato incompatível");
        return new(kind.ToString(), obj is byte[] bytes ? Convert.ToBase64String(bytes) : obj.ToString()!);
    }
    public void Put(Setting item, Value? value)
    {
        if (!Profiles.KnownTarget(item) || !Planner.Compatible(item, value))
            throw new InvalidDataException("Destino ou valor fora do catálogo de ajustes.");
        if (value == null)
        {
            using var original = Registry.CurrentUser.OpenSubKey(item.Path, true);
            original?.DeleteValue(item.Name, false);
            return;
        }
        if (value.Type != item.Target.Type) throw new InvalidDataException("Tipo de dado divergente");
        using var key = item.Id.StartsWith("bg.") ? Registry.CurrentUser.OpenSubKey(item.Path, true)
            ?? throw new IOException("Permissão de segundo plano indisponível") : Registry.CurrentUser.CreateSubKey(item.Path);
        object data = value.Type switch
        {
            "String" => value.Data,
            "DWord" => int.Parse(value.Data),
            "Binary" => Convert.FromBase64String(value.Data),
            _ => throw new InvalidDataException()
        };
        key.SetValue(item.Name, data, Enum.Parse<RegistryValueKind>(value.Type));
        key.Flush();
    }
    public bool Enforced(Setting item)
    {
        if (item.Id.StartsWith("edge"))
        {
            return Policy(item.Path,item.Name) is 0;
        }
        if (item.Id == "widgets")
        {
            return Policy(Dsh,"AllowNewsAndInterests") is 0 || Policy(Dsh,"DisableWidgetsBoard") is 1;
        }
        if (item.Id.StartsWith("bg.") && Policy(AppPrivacy,"LetAppsRunInBackground") is 2)
        {
            using var key = Registry.LocalMachine.OpenSubKey(AppPrivacy);
            return key?.GetValueNames().Any(n=>n.StartsWith("LetAppsRunInBackground_",StringComparison.OrdinalIgnoreCase)) != true;
        }
        return false;
    }
    public string? Block(Setting item)
    {
        if (item.Id.StartsWith("edge"))
        {
            if (Policy(item.Path,item.Name) != null) return "A política do computador exige outro valor";
            if (!File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe")))
                return "Edge não detectado";
        }
        if (item.Id == "widgets" && Environment.OSVersion.Version.Build < 22000) return "Exige Windows 11";
        if (item.Id is "motion" or "glass" && SystemInformation.HighContrast) return "Contraste alto ativo";
        if (item.Id.StartsWith("bg."))
        {
            if (!Profiles.Available(item)) return "Pacote ausente ou permissão indisponível";
            using var policy = Registry.LocalMachine.OpenSubKey(AppPrivacy);
            if (Policy(AppPrivacy,"LetAppsRunInBackground") != null ||
                policy?.GetValueNames().Any(s => s.StartsWith("LetAppsRunInBackground_", StringComparison.OrdinalIgnoreCase)) == true)
                return "Preferência controlada por política da máquina";
        }
        return null;
    }
}
