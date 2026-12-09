using System.Management;
using System.Runtime.InteropServices;

namespace Afina.Core.Diagnostics;

public sealed record GpuInfo(string Name, string DriverVersion, DateTime? DriverDate)
{
    public bool IsNvidia => Name.Contains("NVIDIA", StringComparison.OrdinalIgnoreCase);
    public bool IsVirtual => VirtualMarkers.Any(m => Name.Contains(m, StringComparison.OrdinalIgnoreCase));
    private static readonly string[] VirtualMarkers = ["Virtual", "Basic Display", "Basic Render", "Parsec", "Remote", "Meta Virtual", "Citrix"];
}

/// <param name="SmbiosType">26 = DDR4, 34 = DDR5.</param>
public sealed record RamStick(long Bytes, int ConfiguredMts, int RatedMts, int SmbiosType, string Slot);

public sealed record DisplayMode(int Width, int Height, int CurrentHz, int MaxHz);

public sealed record SystemInfo(
    string Cpu, int Cores, int Threads, string Board,
    IReadOnlyList<GpuInfo> Gpus, IReadOnlyList<RamStick> Ram, DisplayMode? Display,
    string Os, int Build, bool IsLaptop)
{
    public GpuInfo? MainGpu => Gpus.FirstOrDefault(g => !g.IsVirtual) ?? Gpus.FirstOrDefault();
    public double RamGb => Ram.Sum(r => r.Bytes) / 1024d / 1024 / 1024;

    public static SystemInfo Read()
    {
        string cpu = "?", board = "", os = "Windows";
        int cores = 0, threads = 0, build = 0;
        var gpus = new List<GpuInfo>();
        var ram = new List<RamStick>();
        var laptop = false;

        Try(() =>
        {
            foreach (var o in Query("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor"))
            {
                cpu = ((string)o["Name"]).Trim();
                cores = Convert.ToInt32(o["NumberOfCores"]);
                threads = Convert.ToInt32(o["NumberOfLogicalProcessors"]);
            }
        });
        Try(() =>
        {
            foreach (var o in Query("SELECT Manufacturer, Product FROM Win32_BaseBoard"))
                board = $"{o["Manufacturer"]} {o["Product"]}".Trim();
        });
        Try(() =>
        {
            foreach (var o in Query("SELECT Name, DriverVersion, DriverDate FROM Win32_VideoController"))
            {
                DateTime? date = null;
                if (o["DriverDate"] is string d && d.Length > 0)
                    try { date = ManagementDateTimeConverter.ToDateTime(d); } catch (ArgumentException) { }
                gpus.Add(new GpuInfo((string?)o["Name"] ?? "?", (string?)o["DriverVersion"] ?? "", date));
            }
        });
        Try(() =>
        {
            foreach (var o in Query("SELECT Capacity, ConfiguredClockSpeed, Speed, SMBIOSMemoryType, DeviceLocator FROM Win32_PhysicalMemory"))
                ram.Add(new RamStick(
                    Convert.ToInt64(o["Capacity"]),
                    Convert.ToInt32(o["ConfiguredClockSpeed"] ?? 0),
                    Convert.ToInt32(o["Speed"] ?? 0),
                    Convert.ToInt32(o["SMBIOSMemoryType"] ?? 0),
                    (string?)o["DeviceLocator"] ?? ""));
        });
        Try(() =>
        {
            foreach (var o in Query("SELECT Caption, BuildNumber FROM Win32_OperatingSystem"))
            {
                os = ((string)o["Caption"]).Replace("Microsoft ", "").Trim();
                build = int.TryParse((string?)o["BuildNumber"], out var b) ? b : 0;
            }
        });
        Try(() => laptop = Query("SELECT Name FROM Win32_Battery").Count > 0);

        return new SystemInfo(cpu, cores, threads, board, gpus, ram, DisplayInfo.Primary(), os, build, laptop);
    }

    internal static List<ManagementBaseObject> Query(string wql, string scope = @"root\cimv2")
    {
        using var searcher = new ManagementObjectSearcher(scope, wql);
        using var results = searcher.Get();
        return results.Cast<ManagementBaseObject>().ToList();
    }

    internal static void Try(Action read)
    {
        try { read(); }
        catch (Exception ex) when (ex is ManagementException or COMException or UnauthorizedAccessException or InvalidCastException) { }
    }
}

public static class DisplayInfo
{
    private const int EnumCurrentSettings = -1;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettings(string? deviceName, int modeNum, ref DevMode devMode);

    /// <summary>Primary monitor: current mode and the highest refresh rate it offers at that resolution.</summary>
    public static DisplayMode? Primary()
    {
        var current = New();
        if (!EnumDisplaySettings(null, EnumCurrentSettings, ref current)) return null;
        var max = current.dmDisplayFrequency;
        var mode = New();
        for (var i = 0; EnumDisplaySettings(null, i, ref mode); i++)
        {
            if (mode.dmPelsWidth == current.dmPelsWidth && mode.dmPelsHeight == current.dmPelsHeight)
                max = Math.Max(max, mode.dmDisplayFrequency);
            mode = New();
        }
        return new DisplayMode(current.dmPelsWidth, current.dmPelsHeight, current.dmDisplayFrequency, max);
    }

    private static DevMode New() => new() { dmSize = (short)Marshal.SizeOf<DevMode>() };
}
