using Afina.Core.Backup;
using Afina.Core.Platform;

namespace Afina.Core.Tweaks;

/// <param name="Default">The Windows default, or null when the default is "value absent".</param>
public sealed record RegSetting(RegHive Hive, string Path, string Name, RegValue Desired, RegValue? Default)
{
    public string Key => $"{(Hive == RegHive.CurrentUser ? "HKCU" : "HKLM")}\\{Path}|{Name}";
}

public sealed class RegistryTweak : Tweak
{
    public required IReadOnlyList<RegSetting> Settings { get; init; }

    public override bool NeedsAdmin => Settings.Any(s => s.Hive == RegHive.LocalMachine);

    public override TweakState Detect(TweakContext ctx) =>
        Combine(Settings.Select(s => s.Desired.ValueEquals(ctx.Registry.Read(s.Hive, s.Path, s.Name))).ToList());

    public override void Apply(TweakContext ctx)
    {
        foreach (var s in Settings)
        {
            var current = ctx.Registry.Read(s.Hive, s.Path, s.Name);
            ctx.Backup.SaveOriginal(Id, new BackupItem
            {
                Kind = "reg",
                Key = s.Key,
                Existed = current is not null,
                ValueKind = current?.Kind.ToString(),
                Data = current?.Serialize(),
            });
            ctx.Registry.Write(s.Hive, s.Path, s.Name, s.Desired);
        }
    }

    public override void Revert(TweakContext ctx)
    {
        foreach (var s in Settings)
        {
            var saved = ctx.Backup.Find(Id, "reg", s.Key);
            RegValue? target = saved switch
            {
                null => s.Default,
                { Existed: false } => null,
                _ => RegValue.Deserialize(Enum.Parse<RegKind>(saved.ValueKind!), saved.Data!),
            };
            if (target is null) ctx.Registry.Delete(s.Hive, s.Path, s.Name);
            else ctx.Registry.Write(s.Hive, s.Path, s.Name, target);
        }
        ctx.Backup.Clear(Id);
    }
}

/// <summary>
/// One "Name=Value;" pair inside HKCU\Software\Microsoft\DirectX\UserGpuPreferences\DirectXUserGlobalSettings.
/// The string holds other Windows graphics settings too (Auto HDR, VRR), so only our pair is touched.
/// </summary>
public sealed class DirectXGlobalSettingTweak : Tweak
{
    internal const string Path = @"Software\Microsoft\DirectX\UserGpuPreferences";
    internal const string ValueName = "DirectXUserGlobalSettings";

    public required string Setting { get; init; }
    public required string Desired { get; init; }

    public override bool NeedsAdmin => false;

    internal static List<KeyValuePair<string, string>> Parse(string? raw) =>
        (raw ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(part => part.Split('=', 2))
            .Where(kv => kv[0].Length > 0)
            .Select(kv => new KeyValuePair<string, string>(kv[0], kv.Length > 1 ? kv[1] : ""))
            .ToList();

    internal static string Format(IEnumerable<KeyValuePair<string, string>> pairs) =>
        string.Concat(pairs.Select(p => $"{p.Key}={p.Value};"));

    private static List<KeyValuePair<string, string>> ReadPairs(TweakContext ctx) =>
        Parse(ctx.Registry.Read(RegHive.CurrentUser, Path, ValueName)?.Data as string);

    private static void WritePairs(TweakContext ctx, List<KeyValuePair<string, string>> pairs)
    {
        if (pairs.Count == 0) ctx.Registry.Delete(RegHive.CurrentUser, Path, ValueName);
        else ctx.Registry.Write(RegHive.CurrentUser, Path, ValueName, RegValue.Str(Format(pairs)));
    }

    private static void Set(List<KeyValuePair<string, string>> pairs, string key, string? value)
    {
        var i = pairs.FindIndex(p => p.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (value is null) { if (i >= 0) pairs.RemoveAt(i); return; }
        if (i >= 0) pairs[i] = new(pairs[i].Key, value);
        else pairs.Add(new(key, value));
    }

    public override TweakState Detect(TweakContext ctx) =>
        ReadPairs(ctx).Any(p => p.Key.Equals(Setting, StringComparison.OrdinalIgnoreCase) && p.Value == Desired)
            ? TweakState.Applied
            : TweakState.NotApplied;

    public override void Apply(TweakContext ctx)
    {
        var pairs = ReadPairs(ctx);
        var current = pairs.FirstOrDefault(p => p.Key.Equals(Setting, StringComparison.OrdinalIgnoreCase));
        ctx.Backup.SaveOriginal(Id, new BackupItem
        {
            Kind = "dxpair",
            Key = Setting,
            Existed = current.Key is not null,
            Data = current.Value,
        });
        Set(pairs, Setting, Desired);
        WritePairs(ctx, pairs);
    }

    public override void Revert(TweakContext ctx)
    {
        var saved = ctx.Backup.Find(Id, "dxpair", Setting);
        var pairs = ReadPairs(ctx);
        // No backup: go back to the Windows default, which is "pair absent".
        Set(pairs, Setting, saved is { Existed: true } ? saved.Data : null);
        WritePairs(ctx, pairs);
        ctx.Backup.Clear(Id);
    }
}
