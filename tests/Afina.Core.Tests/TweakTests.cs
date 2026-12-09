using Afina.Core.Backup;
using Afina.Core.Platform;
using Afina.Core.Tweaks;

namespace Afina.Core.Tests;

public class RegistryTweakTests
{
    private static RegistryTweak Dvr() => (RegistryTweak)TweakCatalog.Create(false).Single(t => t.Id == "gfx.dvr");

    [Fact]
    public void Apply_then_revert_restores_original_values_and_deletes_values_that_did_not_exist()
    {
        var (ctx, reg, _, _) = Ctx.New();
        reg.Write(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", RegValue.DWord(1));
        var tweak = Dvr();

        Assert.Equal(TweakState.NotApplied, tweak.Detect(ctx));
        tweak.Apply(ctx);
        Assert.Equal(TweakState.Applied, tweak.Detect(ctx));

        tweak.Revert(ctx);
        Assert.Equal(1, reg.Read(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled")!.Data);
        Assert.Null(reg.Read(RegHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled"));
        Assert.False(ctx.Backup.Has(tweak.Id));
    }

    [Fact]
    public void Applying_twice_keeps_the_first_original()
    {
        var (ctx, reg, _, _) = Ctx.New();
        reg.Write(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", RegValue.DWord(1));
        var tweak = Dvr();

        tweak.Apply(ctx);
        tweak.Apply(ctx);
        tweak.Revert(ctx);

        Assert.Equal(1, reg.Read(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled")!.Data);
    }

    [Fact]
    public void Revert_without_backup_goes_to_windows_default()
    {
        var (ctx, reg, _, _) = Ctx.New();
        reg.Write(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", RegValue.DWord(0));
        reg.Write(RegHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", RegValue.DWord(0));
        var tweak = Dvr();

        Assert.Equal(TweakState.Applied, tweak.Detect(ctx));
        tweak.Revert(ctx);

        Assert.Equal(1, reg.Read(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled")!.Data);
        Assert.Null(reg.Read(RegHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled"));
    }

    [Fact]
    public void Partial_when_only_some_values_match()
    {
        var (ctx, reg, _, _) = Ctx.New();
        reg.Write(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", RegValue.DWord(0));
        Assert.Equal(TweakState.Partial, Dvr().Detect(ctx));
    }

    [Fact]
    public void Value_of_another_type_is_restored_with_its_type()
    {
        var (ctx, reg, _, _) = Ctx.New();
        reg.Write(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", RegValue.Str("weird"));
        var tweak = Dvr();
        tweak.Apply(ctx);
        tweak.Revert(ctx);
        var restored = reg.Read(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled")!;
        Assert.Equal(RegKind.String, restored.Kind);
        Assert.Equal("weird", restored.Data);
    }
}

public class DirectXSettingTests
{
    private const string Path = @"Software\Microsoft\DirectX\UserGpuPreferences";
    private const string Name = "DirectXUserGlobalSettings";

    private static DirectXGlobalSettingTweak Windowed() =>
        (DirectXGlobalSettingTweak)TweakCatalog.Create(false).Single(t => t.Id == "gfx.windowed");

    [Fact]
    public void Keeps_other_pairs_when_applying_and_reverting()
    {
        var (ctx, reg, _, _) = Ctx.New();
        reg.Write(RegHive.CurrentUser, Path, Name, RegValue.Str("AutoHDREnable=1;VRROptimizeEnable=0;"));
        var tweak = Windowed();

        tweak.Apply(ctx);
        Assert.Equal("AutoHDREnable=1;VRROptimizeEnable=0;SwapEffectUpgradeEnable=1;", reg.Read(RegHive.CurrentUser, Path, Name)!.Data);
        Assert.Equal(TweakState.Applied, tweak.Detect(ctx));

        tweak.Revert(ctx);
        Assert.Equal("AutoHDREnable=1;VRROptimizeEnable=0;", reg.Read(RegHive.CurrentUser, Path, Name)!.Data);
    }

    [Fact]
    public void Restores_a_previous_value_of_the_same_pair()
    {
        var (ctx, reg, _, _) = Ctx.New();
        reg.Write(RegHive.CurrentUser, Path, Name, RegValue.Str("SwapEffectUpgradeEnable=0;"));
        var tweak = Windowed();
        tweak.Apply(ctx);
        Assert.Equal("SwapEffectUpgradeEnable=1;", reg.Read(RegHive.CurrentUser, Path, Name)!.Data);
        tweak.Revert(ctx);
        Assert.Equal("SwapEffectUpgradeEnable=0;", reg.Read(RegHive.CurrentUser, Path, Name)!.Data);
    }

    [Fact]
    public void Deletes_the_value_when_it_did_not_exist()
    {
        var (ctx, reg, _, _) = Ctx.New();
        var tweak = Windowed();
        tweak.Apply(ctx);
        tweak.Revert(ctx);
        Assert.Null(reg.Read(RegHive.CurrentUser, Path, Name));
    }

    [Theory]
    [InlineData("A=1;B=2;", 2)]
    [InlineData("A=1;;B=2", 2)]
    [InlineData("", 0)]
    [InlineData(" A = 1 ; ", 1)]
    public void Parse_is_lenient(string raw, int count) => Assert.Equal(count, DirectXGlobalSettingTweak.Parse(raw).Count);
}

public class PowerTweakTests
{
    [Fact]
    public void Plan_apply_and_revert_returns_to_previous_plan()
    {
        var (ctx, _, power, _) = Ctx.New();
        var tweak = TweakCatalog.Create(false).Single(t => t.Id == "power.plan");
        tweak.Apply(ctx);
        Assert.Equal(PowerGuids.HighPerformance, power.Active);
        tweak.Revert(ctx);
        Assert.Equal(PowerGuids.Balanced, power.Active);
    }

    [Fact]
    public void Plan_restores_a_hidden_high_performance_scheme()
    {
        var (ctx, _, power, _) = Ctx.New();
        power.Schemes.Remove(PowerGuids.HighPerformance);
        TweakCatalog.Create(false).Single(t => t.Id == "power.plan").Apply(ctx);
        Assert.Equal(PowerGuids.HighPerformance, power.Active);
    }

    [Fact]
    public void Setting_is_restored_on_the_plan_it_was_changed_on_even_after_a_plan_switch()
    {
        var (ctx, _, power, _) = Ctx.New();
        power.Write(PowerGuids.Balanced, PowerGuids.SubUsb, PowerGuids.UsbSelectiveSuspend, 1, 1);
        power.Write(PowerGuids.HighPerformance, PowerGuids.SubUsb, PowerGuids.UsbSelectiveSuspend, 1, 1);
        var usb = TweakCatalog.Create(false).Single(t => t.Id == "power.usb");

        usb.Apply(ctx);
        Assert.Equal((0u, 0u), power.Settings[(PowerGuids.Balanced, PowerGuids.SubUsb, PowerGuids.UsbSelectiveSuspend)]);
        power.Active = PowerGuids.HighPerformance;
        usb.Revert(ctx);

        Assert.Equal((1u, 1u), power.Settings[(PowerGuids.Balanced, PowerGuids.SubUsb, PowerGuids.UsbSelectiveSuspend)]);
    }

    [Fact]
    public void Missing_setting_reads_as_unavailable()
    {
        var (ctx, _, _, _) = Ctx.New();
        var engine = new TweakEngine(ctx, TweakCatalog.Create(false));
        Assert.Equal(TweakState.Unavailable, engine.Detect(engine.Tweaks.Single(t => t.Id == "power.pcie")));
    }
}

public class InputTweakTests
{
    [Fact]
    public void Mouse_acceleration_round_trip()
    {
        var (ctx, _, _, sys) = Ctx.New();
        sys.Mouse = [4, 8, 1];
        var tweak = TweakCatalog.Create(false).Single(t => t.Id == "input.accel");
        tweak.Apply(ctx);
        Assert.Equal([0, 0, 0], sys.Mouse);
        tweak.Revert(ctx);
        Assert.Equal([4, 8, 1], sys.Mouse);
    }

    [Fact]
    public void Hotkeys_clear_only_the_hotkey_bit_and_restore_it()
    {
        var (ctx, _, _, sys) = Ctx.New();
        var tweak = TweakCatalog.Create(false).Single(t => t.Id == "input.hotkeys");
        tweak.Apply(ctx);
        Assert.Equal(506u, sys.Flags[AccessFeature.StickyKeys]);
        Assert.Equal(TweakState.Applied, tweak.Detect(ctx));
        tweak.Revert(ctx);
        Assert.Equal(510u, sys.Flags[AccessFeature.StickyKeys]);
        Assert.Equal(126u, sys.Flags[AccessFeature.FilterKeys]);
    }
}

public class EngineTests
{
    [Fact]
    public void Revert_all_only_touches_what_afina_changed()
    {
        var (ctx, reg, _, sys) = Ctx.New();
        sys.Mouse = [0, 0, 0]; // already off before Afina
        reg.Write(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", RegValue.DWord(1));
        var engine = new TweakEngine(ctx, TweakCatalog.Create(false));

        var dvr = engine.Tweaks.Single(t => t.Id == "gfx.dvr");
        Assert.True(engine.Apply(dvr).Ok);
        Assert.DoesNotContain(engine.PendingRecommended(), t => t.Id == "input.accel");

        var results = engine.RevertAllChanged();
        Assert.Single(results);
        Assert.Equal([0, 0, 0], sys.Mouse);
        Assert.Equal(1, reg.Read(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled")!.Data);
    }

    [Fact]
    public void Failures_become_results()
    {
        var (ctx, _, _, _) = Ctx.New();
        var engine = new TweakEngine(ctx, TweakCatalog.Create(false));
        var result = engine.Apply(engine.Tweaks.Single(t => t.Id == "power.pcie"));
        Assert.False(result.Ok);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public void Backup_survives_a_restart_of_the_app()
    {
        var file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"afina-test-{Guid.NewGuid():N}.json");
        try
        {
            var reg = new FakeRegistry();
            reg.Write(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", RegValue.DWord(1));
            var first = new TweakContext(reg, new FakePower(), new FakeSystem(), new BackupStore(file));
            TweakCatalog.Create(false).Single(t => t.Id == "gfx.dvr").Apply(first);

            var second = new TweakContext(reg, new FakePower(), new FakeSystem(), new BackupStore(file));
            TweakCatalog.Create(false).Single(t => t.Id == "gfx.dvr").Revert(second);
            Assert.Equal(1, reg.Read(RegHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled")!.Data);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void Catalog_never_touches_security_settings()
    {
        var forbidden = new[] { "DeviceGuard", "HypervisorEnforcedCodeIntegrity", "Windows Defender", "FeatureSettingsOverride", "SecureBoot", "WindowsUpdate" };
        foreach (var t in TweakCatalog.Create(false).OfType<RegistryTweak>())
            foreach (var s in t.Settings)
                Assert.DoesNotContain(forbidden, f => s.Path.Contains(f, StringComparison.OrdinalIgnoreCase));
    }
}

public class RealRegistryTests
{
    // Uses a throwaway key under HKCU\Software, so it is safe to run on a real PC.
    [Fact]
    public void Windows_registry_round_trips_every_type()
    {
        var reg = new WindowsRegistry();
        var path = $@"Software\AfinaTest\{Guid.NewGuid():N}";
        try
        {
            var values = new RegValue[]
            {
                RegValue.DWord(-1),
                new(RegKind.QWord, 5_000_000_000L),
                RegValue.Str("olá"),
                new(RegKind.ExpandString, "%SystemRoot%\\x"),
                new(RegKind.MultiString, new[] { "a", "b" }),
                new(RegKind.Binary, new byte[] { 3, 0, 0, 0 }),
            };
            for (var i = 0; i < values.Length; i++)
            {
                reg.Write(RegHive.CurrentUser, path, $"v{i}", values[i]);
                Assert.True(values[i].ValueEquals(reg.Read(RegHive.CurrentUser, path, $"v{i}")), values[i].ToString());
                Assert.True(values[i].ValueEquals(RegValue.Deserialize(values[i].Kind, values[i].Serialize())));
            }
            reg.Delete(RegHive.CurrentUser, path, "v0");
            Assert.Null(reg.Read(RegHive.CurrentUser, path, "v0"));
        }
        finally
        {
            Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\AfinaTest", throwOnMissingSubKey: false);
        }
    }
}
