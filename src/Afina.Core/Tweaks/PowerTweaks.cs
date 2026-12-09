using System.Globalization;
using Afina.Core.Backup;
using Afina.Core.Platform;

namespace Afina.Core.Tweaks;

/// <summary>Makes a power plan the active one.</summary>
public sealed class PowerPlanTweak : Tweak
{
    public required Guid Scheme { get; init; }
    public Guid Fallback { get; init; } = PowerGuids.Balanced;

    public override bool NeedsAdmin => true;

    public override TweakState Detect(TweakContext ctx) =>
        ctx.Power.GetActiveScheme() == Scheme ? TweakState.Applied : TweakState.NotApplied;

    public override void Apply(TweakContext ctx)
    {
        var active = ctx.Power.GetActiveScheme();
        if (active == Scheme) return;
        ctx.Backup.SaveOriginal(Id, new BackupItem { Kind = "plan", Key = "active", Existed = true, Data = active.ToString() });
        if (!ctx.Power.SchemeExists(Scheme)) ctx.Power.RestoreBuiltInScheme(Scheme);
        ctx.Power.SetActiveScheme(Scheme);
    }

    public override void Revert(TweakContext ctx)
    {
        var saved = ctx.Backup.Find(Id, "plan", "active");
        var target = saved?.Data is { } d && Guid.TryParse(d, out var g) && ctx.Power.SchemeExists(g) ? g : Fallback;
        ctx.Power.SetActiveScheme(target);
        ctx.Backup.Clear(Id);
    }
}

/// <summary>One setting of the active power plan, for both plugged-in and battery.</summary>
public sealed class PowerSettingTweak : Tweak
{
    public required Guid Subgroup { get; init; }
    public required Guid Setting { get; init; }
    public required uint Desired { get; init; }
    /// <summary>Used when Windows cannot tell us the plan's own default.</summary>
    public required uint Default { get; init; }

    public override bool NeedsAdmin => true;

    private string KeyFor(Guid scheme) => $"{scheme}|{Subgroup}|{Setting}";

    public override TweakState Detect(TweakContext ctx)
    {
        var scheme = ctx.Power.GetActiveScheme();
        try
        {
            return Combine([ctx.Power.ReadAc(scheme, Subgroup, Setting) == Desired, ctx.Power.ReadDc(scheme, Subgroup, Setting) == Desired]);
        }
        catch (InvalidOperationException)
        {
            return TweakState.Unavailable; // this PC's plan has no such setting
        }
    }

    public override void Apply(TweakContext ctx)
    {
        var scheme = ctx.Power.GetActiveScheme();
        var ac = ctx.Power.ReadAc(scheme, Subgroup, Setting);
        var dc = ctx.Power.ReadDc(scheme, Subgroup, Setting);
        ctx.Backup.SaveOriginal(Id, new BackupItem
        {
            Kind = "power",
            Key = KeyFor(scheme),
            Existed = true,
            Data = string.Create(CultureInfo.InvariantCulture, $"{ac},{dc}"),
        });
        ctx.Power.Write(scheme, Subgroup, Setting, Desired, Desired);
    }

    public override void Revert(TweakContext ctx)
    {
        var saved = ctx.Backup.Items(Id).Where(i => i.Kind == "power" && i.Data is not null).ToList();
        if (saved.Count == 0)
        {
            // Afina never changed it: go back to the plan's Windows default.
            var active = ctx.Power.GetActiveScheme();
            ctx.Power.Write(active, Subgroup, Setting,
                ctx.Power.ReadAcDefault(active, Subgroup, Setting) ?? Default,
                ctx.Power.ReadDcDefault(active, Subgroup, Setting) ?? Default);
        }
        // Put back every plan we changed, even if the user switched plans since.
        foreach (var item in saved)
        {
            if (!Guid.TryParse(item.Key.Split('|')[0], out var scheme) || !ctx.Power.SchemeExists(scheme)) continue;
            var parts = item.Data!.Split(',').Select(p => uint.Parse(p, CultureInfo.InvariantCulture)).ToArray();
            ctx.Power.Write(scheme, Subgroup, Setting, parts[0], parts[1]);
        }
        ctx.Backup.Clear(Id);
    }
}
