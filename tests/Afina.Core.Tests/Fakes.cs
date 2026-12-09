using Afina.Core.Backup;
using Afina.Core.Platform;
using Afina.Core.Tweaks;

namespace Afina.Core.Tests;

/// <summary>In-memory registry; like the real one, key and value names ignore case but keep it.</summary>
internal sealed class FakeRegistry : IRegistry
{
    private sealed class IgnoreCase : IEqualityComparer<(RegHive Hive, string Path, string Name)>
    {
        public bool Equals((RegHive Hive, string Path, string Name) a, (RegHive Hive, string Path, string Name) b) =>
            a.Hive == b.Hive && StringComparer.OrdinalIgnoreCase.Equals(a.Path, b.Path) && StringComparer.OrdinalIgnoreCase.Equals(a.Name, b.Name);
        public int GetHashCode((RegHive Hive, string Path, string Name) k) =>
            HashCode.Combine(k.Hive, StringComparer.OrdinalIgnoreCase.GetHashCode(k.Path), StringComparer.OrdinalIgnoreCase.GetHashCode(k.Name));
    }

    public Dictionary<(RegHive Hive, string Path, string Name), RegValue> Values { get; } = new(new IgnoreCase());

    public RegValue? Read(RegHive hive, string path, string name) => Values.GetValueOrDefault((hive, path, name));
    public void Write(RegHive hive, string path, string name, RegValue value)
    {
        Values.Remove((hive, path, name));
        Values[(hive, path, name)] = value;
    }
    public void Delete(RegHive hive, string path, string name) => Values.Remove((hive, path, name));
    public IReadOnlyList<string> ValueNames(RegHive hive, string path) =>
        Values.Keys.Where(k => k.Hive == hive && k.Path.Equals(path, StringComparison.OrdinalIgnoreCase)).Select(k => k.Name).ToList();
}

internal sealed class FakePower : IPowerApi
{
    public Guid Active { get; set; } = PowerGuids.Balanced;
    public HashSet<Guid> Schemes { get; } = [PowerGuids.Balanced, PowerGuids.HighPerformance];
    public Dictionary<(Guid, Guid, Guid), (uint Ac, uint Dc)> Settings { get; } = [];

    public Guid GetActiveScheme() => Active;
    public void SetActiveScheme(Guid scheme)
    {
        if (!Schemes.Contains(scheme)) throw new InvalidOperationException("no scheme");
        Active = scheme;
    }
    public bool SchemeExists(Guid scheme) => Schemes.Contains(scheme);
    public void RestoreBuiltInScheme(Guid scheme) => Schemes.Add(scheme);
    public uint ReadAc(Guid s, Guid g, Guid k) => Settings.TryGetValue((s, g, k), out var v) ? v.Ac : throw new InvalidOperationException("missing");
    public uint ReadDc(Guid s, Guid g, Guid k) => Settings.TryGetValue((s, g, k), out var v) ? v.Dc : throw new InvalidOperationException("missing");
    public void Write(Guid s, Guid g, Guid k, uint ac, uint dc) => Settings[(s, g, k)] = (ac, dc);
    public uint? ReadAcDefault(Guid s, Guid g, Guid k) => null;
    public uint? ReadDcDefault(Guid s, Guid g, Guid k) => null;
}

internal sealed class FakeSystem : ISystemParams
{
    public int[] Mouse { get; set; } = [6, 10, 1];
    public Dictionary<AccessFeature, uint> Flags { get; } = new()
    {
        [AccessFeature.StickyKeys] = 510,
        [AccessFeature.FilterKeys] = 126,
        [AccessFeature.ToggleKeys] = 62,
    };

    public int[] GetMouse() => (int[])Mouse.Clone();
    public void SetMouse(int[] values) => Mouse = (int[])values.Clone();
    public uint GetAccessFlags(AccessFeature feature) => Flags[feature];
    public void SetAccessFlags(AccessFeature feature, uint flags) => Flags[feature] = flags;
}

internal static class Ctx
{
    public static (TweakContext Ctx, FakeRegistry Reg, FakePower Power, FakeSystem Sys) New()
    {
        var reg = new FakeRegistry();
        var power = new FakePower();
        var sys = new FakeSystem();
        return (new TweakContext(reg, power, sys, new BackupStore(null)), reg, power, sys);
    }
}
