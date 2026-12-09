using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using System.Text.Json;

namespace Afina.Core.Platform;

public static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Afina");

    public static string Backup => Path.Combine(Root, "backup.json");
    public static string Settings => Path.Combine(Root, "settings.json");
    public static string Measurements => Path.Combine(Root, "measurements.json");
    public static string Captures => Path.Combine(Root, "captures");
    public static string PresentMon => Path.Combine(AppContext.BaseDirectory, "tools", "PresentMon.exe");
}

public static class Elevation
{
    public static bool IsAdmin()
    {
        using var identity = WindowsIdentity.GetCurrent();
        return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    }
}

public sealed record ProcessResult(int ExitCode, string Output, bool TimedOut);

public static class ProcessRunner
{
    public static ProcessResult Run(string file, string arguments, TimeSpan timeout)
    {
        var psi = new ProcessStartInfo(file, arguments)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        using var p = Process.Start(psi) ?? throw new InvalidOperationException($"Não consegui iniciar {file}");
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(timeout))
        {
            try { p.Kill(entireProcessTree: true); } catch { /* already gone */ }
            return new ProcessResult(-1, stdout.IsCompleted ? stdout.Result : "", true);
        }
        return new ProcessResult(p.ExitCode, stdout.Result + stderr.Result, false);
    }
}

/// <summary>Small JSON files in %LOCALAPPDATA%\Afina, written atomically.</summary>
public static class JsonFile
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static T Load<T>(string path) where T : new()
    {
        try
        {
            return File.Exists(path)
                ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), Options) ?? new T()
                : new T();
        }
        catch (JsonException)
        {
            // A damaged file must not take the app down; keep a dated copy so nothing is lost.
            File.Copy(path, $"{path}.{DateTime.Now:yyyyMMdd-HHmmss}.damaged", overwrite: true);
            return new T();
        }
    }

    public static void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, Options));
        File.Move(tmp, path, overwrite: true);
    }
}
