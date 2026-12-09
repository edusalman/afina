using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Afina.Core.GameMode;

public sealed record RunningApp(string ProcessName, string DisplayName, string? ExePath, long MemoryBytes);

public static class RunningApps
{
    internal static readonly HashSet<string> Skip = new(StringComparer.OrdinalIgnoreCase)
    {
        "Afina", "Afina.App", "explorer", "dwm", "ApplicationFrameHost", "SystemSettings", "TextInputHost",
        "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "LockApp", "ShellHost", "Widgets",
        "WidgetService", "PhoneExperienceHost", "SecurityHealthSystray", "RuntimeBroker", "conhost", "sihost",
        "ctfmon", "taskhostw", "dllhost", "backgroundTaskHost", "WindowsTerminal", "OpenConsole", "audiodg",
        // Anti-cheat and launchers the game needs.
        "vgtray", "vgc", "FACEIT", "faceitclient", "faceit_ac",
        // Never close these, even if settings.json is edited by hand.
        "csrss", "lsass", "smss", "wininit", "winlogon", "services", "svchost", "System", "Registry", "fontdrvhost",
    };

    /// <summary>True for anything Afina must never close: Windows itself, anti-cheat, or Afina.</summary>
    internal static bool IsProtected(string processName, string? path)
    {
        if (Skip.Contains(processName)) return true;
        if (path is null) return true; // we cannot see what it is, so leave it alone
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        return path.StartsWith(windows, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>User apps running in this session, heaviest first, outside the Windows folder.</summary>
    public static IReadOnlyList<RunningApp> List()
    {
        using var self = Process.GetCurrentProcess();
        var all = Process.GetProcesses();
        try
        {
            var apps = new List<RunningApp>();
            foreach (var group in all.Where(p => p.SessionId == self.SessionId).GroupBy(p => p.ProcessName, StringComparer.OrdinalIgnoreCase))
            {
                if (Skip.Contains(group.Key)) continue;
                string? path = null;
                long memory = 0;
                foreach (var p in group)
                {
                    try
                    {
                        memory += p.WorkingSet64;
                        path ??= p.MainModule?.FileName;
                    }
                    catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { }
                }
                if (IsProtected(group.Key, path)) continue;
                apps.Add(new RunningApp(group.Key, Describe(path!, group.Key), path, memory));
            }
            return apps.OrderByDescending(a => a.MemoryBytes).ToList();
        }
        finally
        {
            foreach (var p in all) p.Dispose();
        }
    }

    private static string Describe(string path, string fallback)
    {
        try
        {
            var info = FileVersionInfo.GetVersionInfo(path);
            return new[] { info.FileDescription, info.ProductName }.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s))?.Trim() ?? fallback;
        }
        catch (IOException) { return fallback; }
    }
}

/// <summary>Windows timer resolution, in milliseconds. Held only while Afina runs; Windows drops it when Afina exits.</summary>
public static class TimerResolution
{
    [DllImport("ntdll.dll")] private static extern int NtSetTimerResolution(uint desired, [MarshalAs(UnmanagedType.U1)] bool set, out uint current);
    [DllImport("ntdll.dll")] private static extern int NtQueryTimerResolution(out uint coarsest, out uint finest, out uint current);

    /// <summary>Coarsest, finest and current resolution in ms (usually 15.625, 0.5 and something in between), or null if Windows refused.</summary>
    public static (double Coarsest, double Finest, double Current)? Query() =>
        NtQueryTimerResolution(out var coarsest, out var finest, out var current) >= 0
            ? (coarsest / 10_000d, finest / 10_000d, current / 10_000d)
            : null;

    /// <summary>The resolution Windows granted, or null if it refused.</summary>
    public static double? Request(double ms) =>
        NtSetTimerResolution((uint)(ms * 10_000), true, out var current) >= 0 ? current / 10_000d : null;

    public static void Release(double ms) => NtSetTimerResolution((uint)(ms * 10_000), false, out _);
}

public sealed record GameModeReport(IReadOnlyList<string> Closed, IReadOnlyList<string> Failed, double? TimerMs);

/// <summary>
/// The temporary game session: closes the apps the user picked and holds a fine timer.
/// Nothing here is permanent, so a crash leaves Windows as it was (apps just stay closed).
/// </summary>
public sealed class GameModeSession
{
    private const double TimerMs = 0.5;
    private readonly Dictionary<string, string> _closed = new(StringComparer.OrdinalIgnoreCase);
    private bool _timerHeld;

    public bool Active { get; private set; }

    public async Task<GameModeReport> StartAsync(IReadOnlyCollection<string> processNames, bool holdTimer)
    {
        if (Active) throw new InvalidOperationException("O Modo Jogo já está ligado.");
        Active = true;
        var closed = new List<string>();
        var failed = new List<string>();
        foreach (var name in processNames)
        {
            var processes = Process.GetProcessesByName(name);
            try
            {
                if (processes.Length == 0) continue;
                var path = processes.Select(TryPath).FirstOrDefault(p => p is not null);
                if (RunningApps.IsProtected(name, path)) { failed.Add(name); continue; }
                if (await CloseAsync(processes))
                {
                    closed.Add(name);
                    _closed[name] = path!;
                }
                else failed.Add(name);
            }
            finally
            {
                foreach (var p in processes) p.Dispose();
            }
        }

        double? timer = null;
        if (holdTimer)
        {
            timer = TimerResolution.Request(TimerMs);
            _timerHeld = timer is not null;
        }
        return new GameModeReport(closed, failed, timer);
    }

    public IReadOnlyList<string> Stop(bool reopen)
    {
        if (_timerHeld)
        {
            TimerResolution.Release(TimerMs);
            _timerHeld = false;
        }
        var reopened = new List<string>();
        if (reopen)
        {
            foreach (var (name, path) in _closed)
            {
                // Through explorer, so the app starts as the normal user and not as administrator.
                try
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = false })?.Dispose();
                    reopened.Add(name);
                }
                catch (Win32Exception) { }
            }
        }
        _closed.Clear();
        Active = false;
        return reopened;
    }

    /// <summary>Asks politely first (saves tabs and documents), then ends whatever is left after a few seconds.</summary>
    private static async Task<bool> CloseAsync(Process[] processes)
    {
        foreach (var p in processes)
        {
            try { if (p.MainWindowHandle != IntPtr.Zero) p.CloseMainWindow(); }
            catch (InvalidOperationException) { }
        }
        var deadline = DateTime.UtcNow.AddSeconds(4);
        while (DateTime.UtcNow < deadline && processes.Any(Alive)) await Task.Delay(250);
        foreach (var p in processes.Where(Alive))
        {
            try { p.Kill(entireProcessTree: true); }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { }
        }
        await Task.Delay(300);
        return !processes.Any(Alive);
    }

    private static bool Alive(Process p)
    {
        try { return !p.HasExited; }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { return false; }
    }

    private static string? TryPath(Process p)
    {
        try { return p.MainModule?.FileName; }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException) { return null; }
    }
}
