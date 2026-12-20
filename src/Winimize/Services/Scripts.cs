using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace Winimize;

internal static class Scripts
{
    public static string Shell => Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
    public static string Body(string name)
    {
        using var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Winimize.Scripts." + name + ".ps1")!);
        return reader.ReadToEnd();
    }
    public static ProcessStartInfo Command(string body)
    {
        var info = new ProcessStartInfo(Shell) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Environment.SystemDirectory };
        info.Environment["PSModulePath"] = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\Modules");
        foreach (string arg in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", body }) info.ArgumentList.Add(arg);
        return info;
    }
    public static async Task<string> Run(string name, string input = "", int timeout = 90, CancellationToken token = default)
    {
        var info = Command("$ErrorActionPreference='Stop'; $ProgressPreference=$WarningPreference='SilentlyContinue'; [Console]::OutputEncoding=[Text.UTF8Encoding]::new($false);\n" + Body(name));
        info.RedirectStandardOutput = info.RedirectStandardError = true;
        info.StandardOutputEncoding = info.StandardErrorEncoding = Encoding.UTF8;
        info.Environment["WINOPT_SELECTION"] = input;
        token.ThrowIfCancellationRequested();
        using var p = Process.Start(info) ?? throw new InvalidOperationException("Não foi possível abrir o Windows PowerShell.");
        var output = p.StandardOutput.ReadToEndAsync();
        var errors = p.StandardError.ReadToEndAsync();
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(name == "RemoveApps" ? CancellationToken.None : token);
        if (name != "RemoveApps") cancel.CancelAfter(TimeSpan.FromSeconds(timeout));
        try { await p.WaitForExitAsync(cancel.Token); }
        catch (OperationCanceledException)
        {
            if (name != "RemoveApps" && !p.HasExited) p.Kill(true);
            token.ThrowIfCancellationRequested();
            throw new TimeoutException("Tempo limite. Verifique o estado antes de repetir.");
        }
        var text = (await output).Trim();
        var error = (await errors).Trim();
        if (p.ExitCode != 0 || error.Length > 0) throw new InvalidOperationException(string.IsNullOrEmpty(error) ? "Consulta indisponível." : error[..Math.Min(error.Length, 800)]);
        return text;
    }
    public static async Task<T> Query<T>(string name, string input = "", CancellationToken token = default) =>
        JsonSerializer.Deserialize<T>(await Run(name, input, token: token)) ?? throw new InvalidDataException("Nenhum dado retornado.");
}
