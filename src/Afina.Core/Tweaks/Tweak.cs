using Afina.Core.Backup;
using Afina.Core.Platform;

namespace Afina.Core.Tweaks;

public enum TweakCategory { Energia, Graficos, Entrada, Sistema }

/// <summary>How sure we are that the tweak does something, said plainly in the UI.</summary>
public enum Evidence { Comprovado, Situacional, EfeitoPequeno, Conforto }

public enum TweakState { Applied, NotApplied, Partial, Unavailable }

public sealed class TweakContext(IRegistry registry, IPowerApi power, ISystemParams system, BackupStore backup)
{
    public IRegistry Registry { get; } = registry;
    public IPowerApi Power { get; } = power;
    public ISystemParams System { get; } = system;
    public BackupStore Backup { get; } = backup;

    public static TweakContext CreateReal(BackupStore backup) =>
        new(new WindowsRegistry(), new WindowsPowerApi(), new WindowsSystemParams(), backup);
}

/// <summary>
/// One change to Windows. Apply saves every original value first; Revert puts the saved
/// originals back, or the Windows default when Afina never changed the setting itself.
/// </summary>
public abstract class Tweak
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required TweakCategory Category { get; init; }
    public required Evidence Evidence { get; init; }
    public bool Recommended { get; init; }
    public bool RequiresRestart { get; init; }
    /// <summary>Shown under the description, e.g. "Reabra o jogo para valer".</summary>
    public string? Note { get; init; }
    public abstract bool NeedsAdmin { get; }

    public abstract TweakState Detect(TweakContext ctx);
    public abstract void Apply(TweakContext ctx);
    public abstract void Revert(TweakContext ctx);

    protected static TweakState Combine(IReadOnlyCollection<bool> parts) =>
        parts.All(p => p) ? TweakState.Applied
        : parts.Any(p => p) ? TweakState.Partial
        : TweakState.NotApplied;
}
