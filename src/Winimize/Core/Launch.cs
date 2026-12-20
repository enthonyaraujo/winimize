namespace Winimize;

internal record Launch(string Name, string Origin, string Key, string State, bool Eligible, bool Folder, string Path, string Publisher = "", string Signer = "", bool? Enabled = null)
{
    public Setting Setting
    {
        get
        {
            var item = Profiles.Startup(Name, Folder);
            var fingerprint = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(Key));
            return item with { Id = item.Id + "." + Convert.ToHexString(fingerprint) };
        }
    }
    public Setting ActionFor(History history)
    {
        var disable = Setting;
        var enable = Profiles.Startup(Name, Folder, true) with { Id = disable.Id };
        return history.Changes.TryGetValue(disable.Id, out var saved)
            ? saved.Applied == enable.Target ? enable : disable
            : Enabled == false ? enable : disable;
    }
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
    public string Identity => Origin + "|" + Name + "|" + Key;
    public bool Duplicate(Launch[] all) => Key != "" && all.Count(x => x.Key == Key) > 1;
}
