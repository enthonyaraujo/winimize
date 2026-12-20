namespace Winimize;

internal record Launch(string Name, string Origin, string Key, string State, bool Eligible, bool Folder, string Path, string Publisher = "", string Signer = "")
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
    public bool Matches(Launch other) => Identity == other.Identity && Signer == other.Signer &&
        Eligible && other.Eligible && State == other.State && Folder == other.Folder;
    public string Identity => Origin + "|" + Name + "|" + Key;
    public bool Duplicate(Launch[] all) => Key != "" && all.Count(x => x.Key == Key) > 1;
}
