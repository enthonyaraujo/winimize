namespace Winimize;

internal record Launch(string Name, string Origin, string Key, string State, bool Eligible, bool Folder, string Path, string Publisher = "", string Signer = "", bool? Enabled = null, string Source = "")
{
    public bool Machine => Origin is "HKLM" or "WOW6432Node" or "Pasta comum" or "RunOnce HKLM" or "RunOnce WOW6432Node";
    public bool Once => Origin is "RunOnce HKCU" or "RunOnce HKLM" or "RunOnce WOW6432Node";
    public Setting Setting => Target(false);
    Setting Target(bool enable)
    {
        var item = Profiles.Startup(Name, Folder, enable);
        var identity = Origin is "Run" or "Pasta" ? Key : $"{Origin}\0{Source}\0{Key}";
        var fingerprint = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(identity));
        var id = item.Id + "." + Convert.ToHexString(fingerprint);
        return Origin switch
        {
            _ when Once => item with { Id = id, Path = (Origin == "RunOnce WOW6432Node" ? @"Software\WOW6432Node" : "Software") +
                @"\Microsoft\Windows\CurrentVersion\RunOnce", Target = Value.Dword(enable ? 1 : 0) },
            "Tarefa" => item with { Id = id, Path = Source, Target = Value.Dword(enable ? 1 : 0) },
            "Pacote" => item with { Id = "startup.package." + Convert.ToHexString(fingerprint),
                Path = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData\" + Source,
                Name = "State", Target = Value.Dword(enable ? 2 : 1) },
            "WOW6432Node" => item with { Id = id, Path = item.Path + "32" },
            _ => item with { Id = id }
        };
    }
    public Setting ActionFor(History history)
    {
        var disable = Setting;
        var enable = Target(true);
        return history.Changes.TryGetValue(disable.Id, out var saved)
            ? saved.Applied == enable.Target ? enable : disable
            : Enabled == false ? enable : disable;
    }
    public bool? Active(Value? raw) => Origin switch
    {
        _ when Once || Origin == "Tarefa" => raw == Value.Dword(1),
        "Pacote" => raw == Value.Dword(2),
        _ => IsEnabled(raw)
    };
    public static bool? IsEnabled(Value? raw)
    {
        if (raw == null) return true;
        Span<byte> bytes = stackalloc byte[12];
        if (raw.Type != "Binary" || !Convert.TryFromBase64String(raw.Data, bytes, out int length) || length != 12) return null;
        return BitConverter.ToUInt32(bytes) switch { 0 or 2 or 6 => true, 1 or 3 or 7 => false, _ => null };
    }
    public string Status => Enabled switch { true => "Ativada", false => "Desativada", _ => "Não verificada" };
    public bool Matches(Launch other) => Identity == other.Identity && Signer == other.Signer && Enabled == other.Enabled &&
        Eligible && other.Eligible && State == other.State && Folder == other.Folder;
    public string Identity => Origin + "|" + Source + "|" + Name + "|" + Key;
    public bool Duplicate(Launch[] all) => Key != "" && all.Count(x => x.Key == Key) > 1;
}
