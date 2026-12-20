using Microsoft.Win32;

namespace Winimize;

internal static class AppInventory
{
    // Fast preview only. Neither removals nor bulk selection trust this snapshot.
    public static Inventory Preview()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages");
        var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string full in key?.GetSubKeyNames() ?? [])
        {
            var parts = full.Split('_');
            if (parts.Length == 5 && !found.Contains(parts[0]) && Profiles.Installed(parts[0] + "_" + parts[4]))
                found.Add(parts[0]);
        }
        return new(found.ToArray(), [], [], [], "conta atual", PreviewOnly:true);
    }
    static string[] Products()
    {
        const string key = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        var products = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (root,path) in new[] { (Registry.CurrentUser,key), (Registry.LocalMachine,key),
                     (Registry.LocalMachine,@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall") })
        {
            using var apps = root.OpenSubKey(path);
            if (apps == null) continue;
            foreach (var name in apps.GetSubKeyNames())
            {
                try
                {
                    using var item = apps.OpenSubKey(name);
                    if (item?.GetValue("DisplayName") is not string product ||
                        !new[] { "Microsoft Office", "Microsoft 365", "Microsoft Word", "Microsoft Excel", "Microsoft PowerPoint",
                            "Microsoft Outlook", "Microsoft Publisher", "Microsoft OneNote", "Microsoft Access", "Microsoft OneDrive",
                            "Microsoft Teams", "Microsoft Edge" }.Any(p => product.StartsWith(p, StringComparison.OrdinalIgnoreCase)) ||
                        product.Contains("WebView", StringComparison.OrdinalIgnoreCase) ||
                        product.Contains("Update", StringComparison.OrdinalIgnoreCase) ||
                        product.Contains("Redistributable", StringComparison.OrdinalIgnoreCase)) continue;
                    products.Add(product + (item.GetValue("WindowsInstaller") is 1 ? " (MSI)" :
                        item.GetValue("UninstallString") is string uninstall && uninstall.Contains("ClickToRun", StringComparison.OrdinalIgnoreCase)
                            ? " (Clique para Executar)" : ""));
                }
                catch (Exception e) when (e is UnauthorizedAccessException or IOException or System.Security.SecurityException) { }
            }
        }
        foreach (var folder in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.LocalApplicationData })
        {
            var root = Environment.GetFolderPath(folder);
            if (File.Exists(Path.Combine(root,@"Microsoft\Edge\Application\msedge.exe"))) products.Add("Microsoft Edge");
            if (File.Exists(Path.Combine(root,@"Microsoft OneDrive\OneDrive.exe")) ||
                File.Exists(Path.Combine(root,@"Microsoft\OneDrive\OneDrive.exe"))) products.Add("Microsoft OneDrive");
        }
        return products.Order().ToArray();
    }
    public static async Task<Inventory> Current(CancellationToken token)
    {
        var products = Task.Run(Products,token);
        var apps = await Scripts.Query<Inventory>("Inventory", token:token);
        return apps with { Products = await products };
    }
}
