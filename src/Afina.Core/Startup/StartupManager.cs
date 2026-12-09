using System.Diagnostics;
using Afina.Core.Platform;

namespace Afina.Core.Startup;

public enum StartupSource { UserRun, MachineRun, MachineRun32, UserFolder, CommonFolder }

public sealed record StartupEntry(
    string Name, string DisplayName, string Command, StartupSource Source,
    bool Enabled, string? LockReason, string? Publisher, string? Note = null)
{
    public bool Locked => LockReason is not null;
}

/// <summary>
/// Turns startup apps on and off the same way Task Manager does: through the StartupApproved
/// keys. The app's own Run entry or shortcut is never deleted, so nothing is lost.
/// </summary>
public sealed class StartupManager(IRegistry registry, string? userFolder = null, string? commonFolder = null)
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Run32 = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";

    private readonly string _userFolder = userFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.Startup);
    private readonly string _commonFolder = commonFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);

    /// <summary>Switching these off causes problems, so the UI locks them.</summary>
    private static readonly (string Marker, string Text)[] Locks =
    [
        ("Vanguard", "Valorant e LoL precisam do Vanguard desde que o Windows liga."),
        ("SecurityHealth", "Segurança do Windows."),
    ];

    /// <summary>Fine to switch off, but worth a word.</summary>
    private static readonly (string Marker, string Text)[] Notes =
    [
        ("FACEIT", "Pode desligar: só abra o FACEIT antes de jogar."),
    ];

    private static (RegHive Hive, string Path) ApprovedKey(StartupSource source) => source switch
    {
        StartupSource.UserRun => (RegHive.CurrentUser, $@"{Approved}\Run"),
        StartupSource.MachineRun => (RegHive.LocalMachine, $@"{Approved}\Run"),
        StartupSource.MachineRun32 => (RegHive.LocalMachine, $@"{Approved}\Run32"),
        StartupSource.UserFolder => (RegHive.CurrentUser, $@"{Approved}\StartupFolder"),
        _ => (RegHive.LocalMachine, $@"{Approved}\StartupFolder"),
    };

    public IReadOnlyList<StartupEntry> List()
    {
        var entries = new List<StartupEntry>();
        AddRun(entries, StartupSource.UserRun, RegHive.CurrentUser, Run);
        AddRun(entries, StartupSource.MachineRun, RegHive.LocalMachine, Run);
        AddRun(entries, StartupSource.MachineRun32, RegHive.LocalMachine, Run32);
        AddFolder(entries, StartupSource.UserFolder, _userFolder);
        AddFolder(entries, StartupSource.CommonFolder, _commonFolder);
        return entries.OrderBy(e => e.Locked).ThenBy(e => e.DisplayName, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public void SetEnabled(StartupEntry entry, bool enabled)
    {
        if (entry.Locked) throw new InvalidOperationException(entry.LockReason);
        var (hive, path) = ApprovedKey(entry.Source);
        registry.Write(hive, path, entry.Name, new RegValue(RegKind.Binary, EncodeApproved(enabled, DateTime.UtcNow)));
    }

    /// <summary>Byte 0: 0x02 or 0x06 = on, 0x03 or 0x07 = off. Disabled entries carry the time as a FILETIME.</summary>
    internal static bool IsEnabled(byte[]? approved) => approved is not { Length: > 0 } || (approved[0] & 1) == 0;

    internal static byte[] EncodeApproved(bool enabled, DateTime utc)
    {
        var bytes = new byte[12];
        bytes[0] = enabled ? (byte)2 : (byte)3;
        if (!enabled) BitConverter.GetBytes(utc.ToFileTimeUtc()).CopyTo(bytes, 4);
        return bytes;
    }

    private void AddRun(List<StartupEntry> entries, StartupSource source, RegHive hive, string path)
    {
        var (aHive, aPath) = ApprovedKey(source);
        foreach (var name in registry.ValueNames(hive, path))
        {
            if (registry.Read(hive, path, name)?.Data is not string command || command.Length == 0) continue;
            var approved = registry.Read(aHive, aPath, name)?.Data as byte[];
            var exe = ExePath(command);
            var (display, publisher) = Describe(exe, name);
            entries.Add(new StartupEntry(name, display, command, source, IsEnabled(approved),
                Match(Locks, name, command), publisher, Match(Notes, name, command)));
        }
    }

    private void AddFolder(List<StartupEntry> entries, StartupSource source, string folder)
    {
        if (!Directory.Exists(folder)) return;
        var (aHive, aPath) = ApprovedKey(source);
        foreach (var file in Directory.GetFiles(folder))
        {
            var name = Path.GetFileName(file);
            if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
            var approved = registry.Read(aHive, aPath, name)?.Data as byte[];
            entries.Add(new StartupEntry(name, Path.GetFileNameWithoutExtension(file), file, source,
                IsEnabled(approved), Match(Locks, name, file), null, Match(Notes, name, file)));
        }
    }

    private static string? Match((string Marker, string Text)[] rules, string name, string command) =>
        rules.FirstOrDefault(l => name.Contains(l.Marker, StringComparison.OrdinalIgnoreCase)
                                  || command.Contains(l.Marker, StringComparison.OrdinalIgnoreCase)).Text;

    /// <summary>The executable inside a Run command such as "C:\x\app.exe" --minimized.</summary>
    internal static string? ExePath(string command)
    {
        var c = Environment.ExpandEnvironmentVariables(command.Trim());
        if (c.StartsWith('"'))
        {
            var end = c.IndexOf('"', 1);
            return end > 1 ? c[1..end] : null;
        }
        var exe = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe > 0 ? c[..(exe + 4)] : c.Split(' ')[0];
    }

    // File descriptions that say nothing about the app (Discord ships "Update", Lightshot "Starter Module").
    private static readonly HashSet<string> GenericNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Update", "Updater", "Starter Module", "Launcher", "Helper", "Setup", "Bootstrapper", "Application", "App",
    };

    private static (string Display, string? Publisher) Describe(string? exe, string fallback)
    {
        try
        {
            if (exe is not null && File.Exists(exe))
            {
                var info = FileVersionInfo.GetVersionInfo(exe);
                var display = new[] { info.FileDescription, info.ProductName }
                    .FirstOrDefault(s => !string.IsNullOrWhiteSpace(s) && !GenericNames.Contains(s.Trim()))?.Trim() ?? fallback;
                return (display, string.IsNullOrWhiteSpace(info.CompanyName) ? null : info.CompanyName.Trim());
            }
        }
        catch (IOException) { }
        return (fallback, null);
    }
}
