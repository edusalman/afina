namespace Afina.Core.Tweaks;

public sealed record TweakResult(Tweak Tweak, bool Ok, string? Error);

/// <summary>Applies and reverts tweaks, turning failures into results instead of crashes.</summary>
public sealed class TweakEngine(TweakContext context, IReadOnlyList<Tweak> tweaks)
{
    public TweakContext Context { get; } = context;
    public IReadOnlyList<Tweak> Tweaks { get; } = tweaks;

    public TweakState Detect(Tweak tweak)
    {
        try { return tweak.Detect(Context); }
        catch (Exception) { return TweakState.Unavailable; }
    }

    public TweakResult Apply(Tweak tweak) => Run(tweak, tweak.Apply);

    public TweakResult Revert(Tweak tweak) => Run(tweak, tweak.Revert);

    /// <summary>Recommended tweaks that are not on yet, in catalog order.</summary>
    public IReadOnlyList<Tweak> PendingRecommended() =>
        Tweaks.Where(t => t.Recommended && Detect(t) is TweakState.NotApplied or TweakState.Partial).ToList();

    public IReadOnlyList<TweakResult> ApplyAll(IEnumerable<Tweak> toApply) => toApply.Select(Apply).ToList();

    /// <summary>Only what Afina changed itself (has a backup), newest first.</summary>
    public IReadOnlyList<Tweak> Changed() =>
        Tweaks.Where(t => Context.Backup.Has(t.Id)).Reverse().ToList();

    public IReadOnlyList<TweakResult> RevertAllChanged() => Changed().Select(Revert).ToList();

    private TweakResult Run(Tweak tweak, Action<TweakContext> action)
    {
        try
        {
            action(Context);
            return new TweakResult(tweak, true, null);
        }
        catch (UnauthorizedAccessException)
        {
            return new TweakResult(tweak, false, "Precisa abrir o Afina como administrador.");
        }
        catch (Exception ex)
        {
            return new TweakResult(tweak, false, ex.Message);
        }
    }
}
