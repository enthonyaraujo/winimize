using System.Security.Principal;
using System.Text.Json;

namespace Winimize;

internal static class Local
{
    public static string Folder { get; } = ResolveFolder(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData));
    internal static string ResolveFolder(string root)
    {
        // Keep the original location for existing accounts and their scheduled collectors.
        var legacy = Path.Combine(root, "OtimizadorWindows");
        var current = Path.Combine(root, "Winimize");
        return !Directory.Exists(current) && Directory.Exists(legacy) ? legacy : current;
    }
    internal static string FilePath(string name) => Path.Combine(Folder, name);
    internal static T? Read<T>(string name) => File.Exists(FilePath(name)) ? JsonSerializer.Deserialize<T>(File.ReadAllText(FilePath(name)))
        ?? throw new InvalidDataException("Histórico inválido. Verifique " + Folder) : default;
    internal static void Save<T>(string name, T item)
    {
        Directory.CreateDirectory(Folder);
        string temp = FilePath(Guid.NewGuid() + ".tmp");
        try
        {
            using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(file, item);
                file.Flush(true);
            }
            File.Move(temp, FilePath(name), true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    public static bool Admin => new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
}
