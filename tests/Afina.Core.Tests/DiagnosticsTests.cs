using Afina.Core.Diagnostics;
using Afina.Core.Platform;
using Afina.Core.Startup;

namespace Afina.Core.Tests;

public class DiagnosticsTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private static SystemInfo Sys(DisplayMode? display = null, params RamStick[] ram) =>
        new("Ryzen", 8, 16, "B550", [new GpuInfo("NVIDIA GeForce RTX 3060", "32.0.16.1742", new DateTime(2026, 9, 29))],
            ram, display, "Windows 11", 26300, false);

    private static RamStick Stick(int mts, int rated = 0, int type = 26) => new(8L << 30, mts, rated == 0 ? mts : rated, type, "DIMM");

    [Fact]
    public void Refresh_rate_below_max_is_a_warning()
    {
        Assert.Equal(CheckStatus.Warn, DiagnosticsRunner.Display(Sys(new DisplayMode(1920, 1080, 60, 240)))!.Status);
        Assert.Equal(CheckStatus.Ok, DiagnosticsRunner.Display(Sys(new DisplayMode(1920, 1080, 240, 240)))!.Status);
    }

    [Fact]
    public void Ram_checks_single_channel_and_xmp()
    {
        Assert.Equal(CheckStatus.Warn, DiagnosticsRunner.Memory(Sys(null, Stick(3200)))!.Status);
        Assert.Equal(CheckStatus.Info, DiagnosticsRunner.Memory(Sys(null, Stick(2133), Stick(2133)))!.Status);
        Assert.Equal(CheckStatus.Warn, DiagnosticsRunner.Memory(Sys(null, Stick(2400, 3200), Stick(2400, 3200)))!.Status);
        Assert.Equal(CheckStatus.Ok, DiagnosticsRunner.Memory(Sys(null, Stick(3200), Stick(3200)))!.Status);
        Assert.Equal(CheckStatus.Ok, DiagnosticsRunner.Memory(Sys(null, Stick(6000, type: 34), Stick(6000, type: 34)))!.Status);
    }

    [Fact]
    public void Reads_bar1_size_from_nvidia_smi()
    {
        const string output = """
            ==============NVSMI LOG==============
            FB Memory Usage
                Total                             : 12288 MiB
            BAR1 Memory Usage
                Total                             : 256 MiB
                Used                              : 227 MiB
            """;
        Assert.Equal(256, DiagnosticsRunner.ParseBar1TotalMiB(output));
        Assert.Null(DiagnosticsRunner.ParseBar1TotalMiB("nvidia-smi has failed"));
    }

    [Theory]
    [InlineData("32.0.16.1742", "617.42")]
    [InlineData("31.0.15.5222", "552.22")]
    public void Converts_nvidia_driver_versions(string windows, string nvidia) =>
        Assert.Equal(nvidia, DiagnosticsRunner.NvidiaVersion(windows));

    [Fact]
    public void Old_driver_is_a_warning()
    {
        var sys = Sys();
        Assert.Equal(CheckStatus.Ok, DiagnosticsRunner.Driver(sys, new DateTime(2026, 12, 8))!.Status);
        Assert.Equal(CheckStatus.Warn, DiagnosticsRunner.Driver(sys, new DateTime(2027, 3, 1))!.Status);
    }

    [Fact]
    public void Parses_steam_library_paths()
    {
        const string vdf = """
            "libraryfolders"
            {
                "0" { "path" "C:\\Program Files (x86)\\Steam" "label" "" }
                "1" { "path"		"D:\\SteamLibrary" }
            }
            """;
        Assert.Equal([@"C:\Program Files (x86)\Steam", @"D:\SteamLibrary"], GameLibraries.ParseSteamLibraries(vdf));
    }

    [Fact]
    public void Real_pc_diagnostics_run_without_throwing()
    {
        var report = DiagnosticsRunner.Run(new WindowsRegistry());
        output.WriteLine($"{report.System.Cpu} | {report.System.MainGpu?.Name} | {report.System.RamGb:0} GB | {report.System.Display} | {report.System.Os} {report.System.Build}");
        foreach (var c in report.Checks) output.WriteLine($"[{c.Status}] {c.Title}: {c.Detail} {c.Hint}");
        foreach (var a in report.AntiCheat) output.WriteLine($"[{a.Status}] {a.Name}: {a.Detail}");
        Assert.NotEmpty(report.Checks);
        Assert.NotEmpty(report.AntiCheat);
        Assert.False(string.IsNullOrWhiteSpace(report.System.Cpu));
    }
}

public class StartupTests
{
    private const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    [Theory]
    [InlineData(null, true)]
    [InlineData(new byte[] { 2, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 6, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 3, 0, 0, 0 }, false)]
    [InlineData(new byte[] { 7, 0, 0, 0 }, false)]
    public void Reads_task_manager_flags(byte[]? approved, bool enabled) =>
        Assert.Equal(enabled, StartupManager.IsEnabled(approved));

    [Fact]
    public void Disable_and_enable_go_through_startup_approved_and_keep_the_run_entry()
    {
        var reg = new FakeRegistry();
        reg.Write(RegHive.CurrentUser, Run, "Spotify", RegValue.Str("\"C:\\nope\\Spotify.exe\" --autostart"));
        var manager = new StartupManager(reg, userFolder: "Z:\\none", commonFolder: "Z:\\none");

        var spotify = manager.List().Single();
        Assert.True(spotify.Enabled);
        manager.SetEnabled(spotify, false);
        Assert.False(manager.List().Single().Enabled);
        Assert.NotNull(reg.Read(RegHive.CurrentUser, Run, "Spotify"));
        Assert.Equal(12, ((byte[])reg.Read(RegHive.CurrentUser, Approved, "Spotify")!.Data).Length);

        manager.SetEnabled(manager.List().Single(), true);
        Assert.True(manager.List().Single().Enabled);
    }

    [Fact]
    public void Vanguard_is_locked_and_faceit_only_gets_a_note()
    {
        var reg = new FakeRegistry();
        reg.Write(RegHive.LocalMachine, Run, "Riot Vanguard", RegValue.Str("\"C:\\Program Files\\Riot Vanguard\\vgtray.exe\""));
        reg.Write(RegHive.CurrentUser, Run, "FACEIT", RegValue.Str("C:\\x\\faceit.exe"));
        var manager = new StartupManager(reg, userFolder: "Z:\\none", commonFolder: "Z:\\none");
        var entries = manager.List();

        var vanguard = entries.Single(e => e.Name == "Riot Vanguard");
        Assert.True(vanguard.Locked);
        Assert.Throws<InvalidOperationException>(() => manager.SetEnabled(vanguard, false));

        var faceit = entries.Single(e => e.Name == "FACEIT");
        Assert.False(faceit.Locked);
        Assert.NotNull(faceit.Note);
    }

    [Theory]
    [InlineData("\"C:\\a b\\app.exe\" -x", "C:\\a b\\app.exe")]
    [InlineData("C:\\a\\app.exe --flag", "C:\\a\\app.exe")]
    [InlineData("rundll32.exe x.dll,Run", "rundll32.exe")]
    public void Finds_the_exe_in_a_command(string command, string exe) =>
        Assert.Equal(exe, StartupManager.ExePath(command));
}
