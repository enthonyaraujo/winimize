using System.Security.Cryptography;
using System.Security.Principal;
using System.Text.Json;

namespace Winimize;

internal static class Backups
{
    const string FileName = "historico.json";
    static string Account => WindowsIdentity.GetCurrent().User!.Value;
    // A valid old JSON file is upgraded only after an explicit change.
    public static History Read()
    {
        if (!File.Exists(Local.FilePath(FileName))) return new();
        return Decode(File.ReadAllBytes(Local.FilePath(FileName)));
    }
    internal static History Decode(byte[] encoded)
    {
        using var data = JsonDocument.Parse(encoded);
        var root = data.RootElement;
        bool sealedData = root.TryGetProperty("Protected", out var blob);
        var state = sealedData
            ? JsonSerializer.Deserialize<History>(ProtectedData.Unprotect(blob.GetBytesFromBase64(), null, DataProtectionScope.CurrentUser))
            : root.Deserialize<History>();
        if ((!sealedData && !root.TryGetProperty("Changes", out _)) || state?.Changes == null || state.Changes.Count > 4096 || state.Changes.Values.Any(x => x == null) ||
            (sealedData ? state.Owner != Account : state.Owner != null))
            throw new InvalidDataException("Histórico incompatível com esta conta. Nenhuma alteração foi feita.");
        return state;
    }
    internal static byte[] Seal(History state)
    {
        state.Owner = Account;
        var bytes = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(state), null, DataProtectionScope.CurrentUser);
        return bytes;
    }
    public static void Save(History state) => Local.Save(FileName, new { Protected = Seal(state) });
}
