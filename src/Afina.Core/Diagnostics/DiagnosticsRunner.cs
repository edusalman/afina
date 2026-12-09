using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Afina.Core.Platform;
using Afina.Core.Startup;

namespace Afina.Core.Diagnostics;

/// <summary>Where the UI should send the user to fix a finding.</summary>
public enum DiagnosticAction { None, OpenStartup, OpenGameMode, OpenDisplaySettings, OpenGpuDriverPage }

public sealed record DiagnosticCheck(string Id, string Title, CheckStatus Status, string Detail,
    string? Hint = null, DiagnosticAction Action = DiagnosticAction.None, string? ActionLabel = null);

public sealed record DiagnosticsReport(SystemInfo System, IReadOnlyList<DiagnosticCheck> Checks, IReadOnlyList<AntiCheatItem> AntiCheat);

/// <summary>
/// Read-only health checks for gaming. These find the mistakes that cost the most FPS
/// (wrong refresh rate, single-channel RAM, Resizable BAR off, games on a hard drive),
/// which no registry tweak can fix.
/// </summary>
public static partial class DiagnosticsRunner
{
    public static DiagnosticsReport Run(IRegistry registry)
    {
        var sys = SystemInfo.Read();
        var checks = new List<DiagnosticCheck>();
        Add(checks, () => Display(sys));
        Add(checks, () => Memory(sys));
        Add(checks, () => ResizableBar(sys));
        Add(checks, () => Driver(sys, DateTime.Today));
        Add(checks, () => Libraries(registry));
        Add(checks, SystemDrive);
        Add(checks, () => StartupApps(registry));
        Add(checks, MemoryInUse);
        return new DiagnosticsReport(sys, checks, AntiCheat.Check(registry, sys.Build));
    }

    private static void Add(List<DiagnosticCheck> checks, Func<DiagnosticCheck?> check)
    {
        try
        {
            if (check() is { } c) checks.Add(c);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // One broken check must not hide the others.
        }
    }

    internal static DiagnosticCheck? Display(SystemInfo sys)
    {
        if (sys.Display is not { } d) return null;
        var res = $"{d.Width}×{d.Height}";
        return d.CurrentHz >= d.MaxHz
            ? new("display", "Taxa de atualização do monitor", CheckStatus.Ok, $"{res} a {d.CurrentHz} Hz, o máximo do seu monitor.")
            : new("display", "Taxa de atualização do monitor", CheckStatus.Warn,
                $"Está em {d.CurrentHz} Hz, mas o monitor aceita {d.MaxHz} Hz.",
                "Configurações > Sistema > Tela > Tela avançada > Taxa de atualização.",
                DiagnosticAction.OpenDisplaySettings, "Abrir configurações de tela");
    }

    internal static DiagnosticCheck? Memory(SystemInfo sys)
    {
        if (sys.Ram.Count == 0) return null;
        var gb = Math.Round(sys.RamGb);
        var speed = sys.Ram.Max(r => r.ConfiguredMts);
        var rated = sys.Ram.Max(r => r.RatedMts);
        var type = sys.Ram[0].SmbiosType switch { 26 => "DDR4", 34 => "DDR5", _ => "" };
        var summary = $"{gb:0} GB {type}, {sys.Ram.Count} pente{(sys.Ram.Count > 1 ? "s" : "")} a {speed} MT/s.".Replace("  ", " ");

        if (sys.Ram.Count == 1)
            return new("ram", "Memória RAM", CheckStatus.Warn, summary + " Um pente só roda em single channel.",
                "Em jogos que dependem do processador, dois pentes iguais (dual channel) dão bem mais FPS.");

        if (speed > 0 && speed < rated)
            return new("ram", "Memória RAM", CheckStatus.Warn, summary + $" Os pentes aguentam {rated} MT/s: parece estar sem o perfil XMP/EXPO/DOCP.",
                "Na BIOS, ligue o XMP (Intel) ou DOCP/EXPO (AMD). Teste a estabilidade depois.");

        // Many kits report only the JEDEC speed, so a low number is a hint, not proof.
        var lowForType = (type == "DDR4" && speed is > 0 and <= 2666) || (type == "DDR5" && speed is > 0 and <= 4800);
        if (lowForType)
            return new("ram", "Memória RAM", CheckStatus.Info, summary + " Velocidade de fábrica (JEDEC).",
                "Se os seus pentes têm perfil XMP/EXPO/DOCP, ligue na BIOS: costuma dar FPS em jogos que dependem do processador.");

        return new("ram", "Memória RAM", CheckStatus.Ok, summary + " Dual channel e velocidade do perfil.");
    }

    internal static DiagnosticCheck? ResizableBar(SystemInfo sys)
    {
        if (sys.MainGpu is not { IsNvidia: true }) return
            new("rebar", "Resizable BAR", CheckStatus.Info, "Só consigo verificar em placas NVIDIA.");
        var result = ProcessRunner.Run("nvidia-smi", "-q -d MEMORY", TimeSpan.FromSeconds(8));
        var bar = ParseBar1TotalMiB(result.Output);
        if (bar is null) return new("rebar", "Resizable BAR", CheckStatus.Info, "Não consegui ler pelo nvidia-smi.");
        return bar >= 1024
            ? new("rebar", "Resizable BAR", CheckStatus.Ok, $"Ligado ({bar / 1024d:0.#} GB visíveis para o processador).")
            : new("rebar", "Resizable BAR", CheckStatus.Warn,
                "Desligado. Tua placa de vídeo é vista em janelas de 256 MB.",
                "Na BIOS: ligue \"Above 4G Decoding\" e \"Re-Size BAR Support\" (CSM precisa estar desligado). Ganho varia: zero em uns jogos, alguns % em outros.");
    }

    internal static int? ParseBar1TotalMiB(string smiOutput)
    {
        var m = Bar1Total().Match(smiOutput);
        return m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : null;
    }

    [GeneratedRegex(@"BAR1 Memory Usage\s+Total\s*:\s*(\d+)\s*MiB", RegexOptions.IgnoreCase)]
    private static partial Regex Bar1Total();

    internal static DiagnosticCheck? Driver(SystemInfo sys, DateTime today)
    {
        if (sys.MainGpu is not { } gpu) return null;
        var version = gpu.IsNvidia ? NvidiaVersion(gpu.DriverVersion) : gpu.DriverVersion;
        if (gpu.DriverDate is not { } date)
            return new("driver", "Driver de vídeo", CheckStatus.Info, $"{gpu.Name}, versão {version}.");
        var days = (int)(today - date.Date).TotalDays;
        return days > 120
            ? new("driver", "Driver de vídeo", CheckStatus.Warn, $"{gpu.Name}: driver {version} de {date:dd/MM/yyyy}, com {days} dias.",
                "Drivers novos costumam trazer correções para jogos recentes.", DiagnosticAction.OpenGpuDriverPage, "Baixar driver")
            : new("driver", "Driver de vídeo", CheckStatus.Ok, $"{gpu.Name}: driver {version} de {date:dd/MM/yyyy}.");
    }

    /// <summary>Windows shows NVIDIA drivers as 32.0.16.1742; NVIDIA calls that 617.42.</summary>
    internal static string NvidiaVersion(string windowsVersion)
    {
        var digits = windowsVersion.Replace(".", "");
        return digits.Length >= 5 ? $"{digits[^5..^2]}.{digits[^2..]}" : windowsVersion;
    }

    private static DiagnosticCheck? Libraries(IRegistry registry)
    {
        var libraries = GameLibraries.Find(registry).Where(l => l.GameCount > 0).ToList();
        if (libraries.Count == 0) return null;
        var disks = DiskMap.Read();
        var onHdd = libraries.Where(l => disks.GetValueOrDefault(l.Drive) == DiskKind.Hdd).ToList();
        if (onHdd.Count == 0)
            return new("libraries", "Onde estão seus jogos", CheckStatus.Ok,
                $"{libraries.Sum(l => l.GameCount)} jogos encontrados, todos em SSD.");
        var where = string.Join(", ", onHdd.Select(l => $"{l.GameCount} da {l.Launcher} em {l.Drive}:"));
        return new("libraries", "Onde estão seus jogos", CheckStatus.Warn, $"Jogos num HD mecânico: {where}.",
            "Mover os jogos que você mais joga para o SSD reduz travadas ao carregar mapas e texturas.");
    }

    private static DiagnosticCheck? SystemDrive()
    {
        var c = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
        var freeGb = c.AvailableFreeSpace / 1024d / 1024 / 1024;
        var pct = 100d * c.AvailableFreeSpace / c.TotalSize;
        return freeGb < 20 || pct < 10
            ? new("disk", "Espaço no disco do Windows", CheckStatus.Warn, $"{freeGb:0} GB livres ({pct:0}%).",
                "Com o disco quase cheio, o Windows e os jogos ficam mais lentos para gravar cache e atualizações.")
            : new("disk", "Espaço no disco do Windows", CheckStatus.Ok, $"{freeGb:0} GB livres ({pct:0}%).");
    }

    private static DiagnosticCheck? StartupApps(IRegistry registry)
    {
        var enabled = new StartupManager(registry).List().Count(e => e.Enabled);
        return enabled > 8
            ? new("startup", "Apps abrindo com o Windows", CheckStatus.Warn, $"{enabled} apps abrem sozinhos e ficam rodando enquanto você joga.",
                "Desligue os que você não usa todo dia.", DiagnosticAction.OpenStartup, "Gerenciar")
            : new("startup", "Apps abrindo com o Windows", CheckStatus.Ok, $"{enabled} apps abrem com o Windows.",
                null, DiagnosticAction.OpenStartup, "Ver lista");
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx status);

    private static readonly HashSet<string> SystemProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "System", "Idle", "Registry", "Memory Compression", "smss", "csrss", "wininit", "services", "lsass",
        "svchost", "dwm", "fontdrvhost", "WmiPrvSE", "MsMpEng", "explorer", "Afina", "Afina.App",
    };

    private static DiagnosticCheck? MemoryInUse()
    {
        var status = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        if (!GlobalMemoryStatusEx(ref status)) return null;
        var top = Process.GetProcesses()
            .GroupBy(p => p.ProcessName)
            .Where(g => !SystemProcesses.Contains(g.Key))
            .Select(g => (Name: g.Key, Bytes: g.Sum(p => { try { return p.WorkingSet64; } catch (InvalidOperationException) { return 0L; } })))
            .OrderByDescending(x => x.Bytes)
            .Take(4)
            .Select(x => $"{x.Name} {x.Bytes / 1024d / 1024 / 1024:0.0} GB");
        var detail = $"{status.dwMemoryLoad}% em uso agora. Mais pesados: {string.Join(", ", top)}.";
        return status.dwMemoryLoad >= 70
            ? new("memory", "Memória em uso", CheckStatus.Warn, detail,
                "Fechar esses apps antes de jogar libera memória. O Modo Jogo faz isso por você.", DiagnosticAction.OpenGameMode, "Configurar Modo Jogo")
            : new("memory", "Memória em uso", CheckStatus.Info, detail, null, DiagnosticAction.OpenGameMode, "Configurar Modo Jogo");
    }
}
