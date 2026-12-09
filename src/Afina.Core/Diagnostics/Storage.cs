using System.Text.Json;
using System.Text.RegularExpressions;
using Afina.Core.Platform;

namespace Afina.Core.Diagnostics;

public enum DiskKind { Unknown, Hdd, Ssd, Nvme }

/// <summary>Which kind of disk each drive letter lives on.</summary>
public static class DiskMap
{
    public static Dictionary<char, DiskKind> Read()
    {
        var map = new Dictionary<char, DiskKind>();
        SystemInfo.Try(() =>
        {
            const string scope = @"root\Microsoft\Windows\Storage";
            var disks = new Dictionary<string, DiskKind>();
            foreach (var o in SystemInfo.Query("SELECT DeviceId, MediaType, BusType FROM MSFT_PhysicalDisk", scope))
            {
                var media = Convert.ToInt32(o["MediaType"]);
                var bus = Convert.ToInt32(o["BusType"]);
                disks[Convert.ToString(o["DeviceId"])!] = bus == 17 ? DiskKind.Nvme
                    : media == 3 ? DiskKind.Hdd
                    : media == 4 ? DiskKind.Ssd
                    : DiskKind.Unknown;
            }
            foreach (var o in SystemInfo.Query("SELECT DriveLetter, DiskNumber FROM MSFT_Partition", scope))
            {
                var letter = o["DriveLetter"] switch
                {
                    char c => c,
                    ushort u => (char)u,
                    _ => '\0',
                };
                if (char.IsLetter(letter) && disks.TryGetValue(Convert.ToString(o["DiskNumber"])!, out var kind))
                    map[char.ToUpperInvariant(letter)] = kind;
            }
        });
        return map;
    }
}

public sealed record GameLibrary(string Launcher, string Path, int GameCount)
{
    public char Drive => char.ToUpperInvariant(Path[0]);
}

/// <summary>Finds where Steam, Epic and Riot keep games, without asking the launchers.</summary>
public static partial class GameLibraries
{
    public static IReadOnlyList<GameLibrary> Find(IRegistry registry)
    {
        var found = new List<GameLibrary>();
        Safe(() => found.AddRange(Steam(registry)));
        Safe(() => found.AddRange(Epic()));
        Safe(() => found.AddRange(Riot()));
        return found;
    }

    private static IEnumerable<GameLibrary> Steam(IRegistry registry)
    {
        var steam = registry.Read(RegHive.CurrentUser, @"Software\Valve\Steam", "SteamPath")?.Data as string;
        if (steam is null) yield break;
        var vdf = System.IO.Path.Combine(steam.Replace('/', '\\'), "steamapps", "libraryfolders.vdf");
        if (!File.Exists(vdf)) yield break;
        foreach (var lib in ParseSteamLibraries(File.ReadAllText(vdf)))
        {
            var common = System.IO.Path.Combine(lib, "steamapps", "common");
            var count = Directory.Exists(common)
                ? Directory.GetDirectories(common).Count(d => !System.IO.Path.GetFileName(d).StartsWith("Steamworks", StringComparison.OrdinalIgnoreCase))
                : 0;
            yield return new GameLibrary("Steam", lib, count);
        }
    }

    internal static IReadOnlyList<string> ParseSteamLibraries(string vdf) =>
        SteamPath().Matches(vdf).Select(m => m.Groups[1].Value.Replace(@"\\", @"\")).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex SteamPath();

    private static IEnumerable<GameLibrary> Epic()
    {
        var dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
        if (!Directory.Exists(dir)) yield break;
        var locations = new List<string>();
        foreach (var file in Directory.GetFiles(dir, "*.item"))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                if (doc.RootElement.TryGetProperty("InstallLocation", out var loc) && loc.GetString() is { Length: > 2 } path)
                    locations.Add(path);
            }
            catch (JsonException) { }
        }
        foreach (var group in locations.GroupBy(p => char.ToUpperInvariant(p[0])))
            yield return new GameLibrary("Epic", $"{group.Key}:\\", group.Count());
    }

    private static IEnumerable<GameLibrary> Riot()
    {
        foreach (var drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady))
        {
            var dir = System.IO.Path.Combine(drive.RootDirectory.FullName, "Riot Games");
            if (!Directory.Exists(dir)) continue;
            var games = Directory.GetDirectories(dir).Count(d => !System.IO.Path.GetFileName(d).StartsWith("Riot Client", StringComparison.OrdinalIgnoreCase));
            if (games > 0) yield return new GameLibrary("Riot", dir, games);
        }
    }

    private static void Safe(Action a)
    {
        try { a(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
