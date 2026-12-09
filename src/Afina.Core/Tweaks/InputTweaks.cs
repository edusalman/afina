using System.Globalization;
using Afina.Core.Backup;
using Afina.Core.Platform;

namespace Afina.Core.Tweaks;

/// <summary>Turns off "Enhance pointer precision" live, without logging off.</summary>
public sealed class MouseAccelerationTweak : Tweak
{
    internal static readonly int[] WindowsDefault = [6, 10, 1];

    public override bool NeedsAdmin => false;

    public override TweakState Detect(TweakContext ctx) =>
        ctx.System.GetMouse()[2] == 0 ? TweakState.Applied : TweakState.NotApplied;

    public override void Apply(TweakContext ctx)
    {
        var current = ctx.System.GetMouse();
        ctx.Backup.SaveOriginal(Id, new BackupItem
        {
            Kind = "mouse",
            Key = "params",
            Existed = true,
            Data = string.Join(',', current.Select(v => v.ToString(CultureInfo.InvariantCulture))),
        });
        ctx.System.SetMouse([0, 0, 0]);
    }

    public override void Revert(TweakContext ctx)
    {
        var saved = ctx.Backup.Find(Id, "mouse", "params");
        var values = saved?.Data?.Split(',').Select(v => int.Parse(v, CultureInfo.InvariantCulture)).ToArray()
            ?? WindowsDefault;
        ctx.System.SetMouse(values);
        ctx.Backup.Clear(Id);
    }
}

/// <summary>Disables the Sticky/Filter/Toggle Keys shortcuts that pop up mid-game.</summary>
public sealed class AccessibilityHotkeysTweak : Tweak
{
    /// <summary>SKF_HOTKEYACTIVE, FKF_HOTKEYACTIVE and TKF_HOTKEYACTIVE share this bit.</summary>
    internal const uint HotkeyActive = 0x4;
    private static readonly AccessFeature[] Features = [AccessFeature.StickyKeys, AccessFeature.FilterKeys, AccessFeature.ToggleKeys];

    public override bool NeedsAdmin => false;

    public override TweakState Detect(TweakContext ctx) =>
        Combine(Features.Select(f => (ctx.System.GetAccessFlags(f) & HotkeyActive) == 0).ToList());

    public override void Apply(TweakContext ctx)
    {
        foreach (var f in Features)
        {
            var flags = ctx.System.GetAccessFlags(f);
            ctx.Backup.SaveOriginal(Id, new BackupItem
            {
                Kind = "access",
                Key = f.ToString(),
                Existed = true,
                Data = flags.ToString(CultureInfo.InvariantCulture),
            });
            ctx.System.SetAccessFlags(f, flags & ~HotkeyActive);
        }
    }

    public override void Revert(TweakContext ctx)
    {
        foreach (var f in Features)
        {
            var saved = ctx.Backup.Find(Id, "access", f.ToString());
            var flags = saved?.Data is { } d
                ? uint.Parse(d, CultureInfo.InvariantCulture)
                : ctx.System.GetAccessFlags(f) | HotkeyActive;
            ctx.System.SetAccessFlags(f, flags);
        }
        ctx.Backup.Clear(Id);
    }
}
