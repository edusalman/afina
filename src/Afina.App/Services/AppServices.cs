using System.ComponentModel;
using System.Diagnostics;
using Afina.Core.Backup;
using Afina.Core.GameMode;
using Afina.Core.Platform;
using Afina.Core.Settings;
using Afina.Core.Startup;
using Afina.Core.Tweaks;

namespace Afina.App.Services;

/// <summary>Everything the screens share. One instance for the life of the app.</summary>
public sealed class AppServices
{
    public AppServices(bool isAdmin)
    {
        IsAdmin = isAdmin;
        Backup = new BackupStore(AppPaths.Backup);
        Context = TweakContext.CreateReal(Backup);
        Engine = new TweakEngine(Context, TweakCatalog.Create(PowerStatus.HasBattery()));
        Settings = AppSettings.Load();
        Startup = new StartupManager(Context.Registry);
    }

    public bool IsAdmin { get; }
    public BackupStore Backup { get; }
    public TweakContext Context { get; }
    public TweakEngine Engine { get; }
    public AppSettings Settings { get; }
    public StartupManager Startup { get; }
    public GameModeSession GameMode { get; } = new();

    /// <summary>Raised after any tweak changes, so every screen shows the same state.</summary>
    public event EventHandler? TweaksChanged;
    public void NotifyTweaksChanged() => TweaksChanged?.Invoke(this, EventArgs.Empty);

    public bool CanApply(Tweak tweak) => IsAdmin || !tweak.NeedsAdmin;

    private readonly SemaphoreSlim _tweakLock = new(1, 1);

    /// <summary>
    /// Runs tweak work off the UI thread, one batch at a time, so a switch on Ajustes
    /// and "Otimizar" on Início never write the same settings at once.
    /// </summary>
    public async Task<T> RunTweaksAsync<T>(Func<T> work)
    {
        await _tweakLock.WaitAsync();
        try { return await Task.Run(work); }
        finally { _tweakLock.Release(); }
    }

    /// <summary>Opens a URL or ms-settings: page as the normal user, never as administrator.</summary>
    public static void OpenAsUser(string target)
    {
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{target}\"") { UseShellExecute = false })?.Dispose(); }
        catch (Win32Exception) { }
    }

    /// <summary>Starts Afina again with the UAC prompt. False if the user said no.</summary>
    public static bool RelaunchElevated()
    {
        try
        {
            Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true, Verb = "runas" })?.Dispose();
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }
}
