using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using Afina.App.Services;
using Afina.Core.Measure;
using Afina.Core.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afina.App.ViewModels;

public sealed record GameWindow(string ExeName, string Title, bool KnownGame)
{
    public string Detail => KnownGame ? $"{ExeName}  ·  jogo" : ExeName;
}

public partial class DurationOption(int seconds) : ObservableObject
{
    public int Seconds { get; } = seconds;
    public string Label => $"{Seconds} s";
    [ObservableProperty] private bool _isSelected;
}

/// <summary>A measurement as shown on screen, with numbers already in Brazilian format.</summary>
public sealed class ResultView
{
    private static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    public ResultView(MeasurementResult r, MeasurementResult? previous)
    {
        Result = r;
        Title = string.IsNullOrWhiteSpace(r.Label) ? r.Game : $"{r.Game}  ·  {r.Label}";
        DateText = r.Date.ToString("dd/MM 'às' HH:mm", Br);
        Avg = r.AvgFps.ToString("0", Br);
        Low1 = r.Low1Fps.ToString("0", Br);
        Low01 = r.Low01Fps.ToString("0", Br);
        FrameTime = r.AvgFrameTimeMs.ToString("0.0", Br);
        Summary = $"{r.Frames.ToString("N0", Br)} quadros em {r.Seconds.ToString("0", Br)} s";
        Bottleneck = DescribeBottleneck(r.GpuBusyPct);
        PresentMode = r.PresentMode is null ? null : $"Como o quadro chega à tela: {PresentMonCsv.DescribePresentMode(r.PresentMode)}.";
        ClickToPhoton = r.ClickToPhotonMs is { } c ? $"Do clique até a tela: {c.ToString("0.0", Br)} ms em média." : null;

        if (previous is not null)
        {
            var avgDelta = Pct(r.AvgFps, previous.AvgFps);
            var lowDelta = Pct(r.Low1Fps, previous.Low1Fps);
            Delta = $"{Signed(avgDelta)} média  ·  {Signed(lowDelta)} 1% low";
            DeltaTone = (avgDelta + lowDelta) switch { > 2 => 1, < -2 => -1, _ => 0 };
            DeltaHint = $"Comparado com {previous.Date.ToString("dd/MM HH:mm", Br)}" +
                        (string.IsNullOrWhiteSpace(previous.Label) ? "" : $" ({previous.Label})") +
                        ". Diferenças abaixo de 2% são ruído de medição.";
        }
    }

    public MeasurementResult Result { get; }
    public string Title { get; }
    public string DateText { get; }
    public string Avg { get; }
    public string Low1 { get; }
    public string Low01 { get; }
    public string FrameTime { get; }
    public string Summary { get; }
    public string Bottleneck { get; }
    public string? PresentMode { get; }
    public string? ClickToPhoton { get; }
    public string? Delta { get; }
    public string? DeltaHint { get; }
    /// <summary>1 better, -1 worse, 0 within noise.</summary>
    public int DeltaTone { get; }
    public double[] Chart => Result.Chart;

    private static double Pct(double now, double before) => before > 0 ? (now - before) / before * 100 : 0;
    private static string Signed(double pct) => (pct >= 0 ? "+" : "") + pct.ToString("0.0", Br) + "%";

    internal static string DescribeBottleneck(double? gpuBusy) => gpuBusy switch
    {
        null => "Sem dados da placa de vídeo nesta medição.",
        >= 90 => $"A placa de vídeo é o limite (ocupada {gpuBusy:0}% do tempo). Ajustes do Windows mudam pouco aqui; as opções gráficas do jogo mudam muito.",
        < 75 => $"A placa de vídeo sobra (ocupada {gpuBusy:0}% do tempo): o limite é o processador, o jogo ou um limitador de FPS. É aqui que ajustes do sistema e o Modo Jogo podem ajudar.",
        _ => $"Equilibrado: a placa de vídeo ficou ocupada {gpuBusy:0}% do tempo.",
    };
}

public partial class MeasureViewModel : ObservableObject, IPageActivated
{
    private const int DelaySeconds = 5;

    // Process names of popular PC games, so they show first in the list.
    private static readonly HashSet<string> KnownGames = new(StringComparer.OrdinalIgnoreCase)
    {
        "cs2", "csgo", "VALORANT-Win64-Shipping", "League of Legends", "FortniteClient-Win64-Shipping", "r5apex", "r5apex_dx12",
        "Overwatch", "RainbowSix", "RainbowSix_Vulkan", "dota2", "GTA5", "GTA5_Enhanced", "PlayGTAV", "RDR2", "eldenring",
        "cod", "cod22-cod", "Minecraft.Windows", "javaw", "RocketLeague", "PUBG-Win64-Shipping", "TslGame", "destiny2",
        "MarvelRivals-Win64-Shipping", "deadlock", "Cyberpunk2077", "witcher3", "bg3", "bg3_dx11", "Warframe.x64",
        "FC25", "FC26", "EA SPORTS FC 25", "EAFC26", "NBA2K25", "ForzaHorizon5", "HaloInfinite", "Tarkov", "EscapeFromTarkov",
        "arma3_x64", "rust", "RustClient", "Palworld-Win64-Shipping", "Helldivers2", "PathOfExile", "PathOfExile_x64Steam",
        "PathOfExileSteam", "Diablo IV", "WoW", "Hearthstone", "TheFinals", "Discovery", "SplitgateGame",
    };

    private static readonly HashSet<string> NotGames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Afina", "explorer", "ApplicationFrameHost", "TextInputHost", "SystemSettings", "ShellExperienceHost",
        "StartMenuExperienceHost", "SearchHost", "LockApp", "Taskmgr", "WindowsTerminal", "Claude",
        // Overlays, launchers and chat: they have windows but are never the game being measured.
        "NVIDIA Overlay", "NVIDIA app", "steamwebhelper", "steam", "Discord", "EpicGamesLauncher", "RiotClientUx",
        "Riot Client", "RiotClientServices", "Battle.net", "EADesktop", "EALauncher", "upc", "UbisoftConnect", "Spotify",
        "FACEIT", "vgtray", "MCHOSE HUB", "RTSS", "MSIAfterburner",
    };

    private readonly AppServices _s;
    private readonly List<MeasurementResult> _all;
    private CancellationTokenSource? _cts;

    public MeasureViewModel(AppServices services)
    {
        _s = services;
        _all = MeasurementStore.Load();
        Durations = [new(30), new(60) { IsSelected = true }, new(120)];
        Unavailable = !services.IsAdmin
            ? "Medir precisa do Afina aberto como administrador: o PresentMon lê os quadros direto do Windows."
            : !PresentMonRunner.Available
                ? "O PresentMon não está na pasta do Afina (tools\\PresentMon.exe). Rode scripts\\get-presentmon.ps1 e recompile."
                : null;
        RebuildHistory();
        DeleteLeftoverCaptures();
    }

    /// <summary>A capture cut short by closing Afina leaves its CSV behind; nothing reads it later.</summary>
    private static void DeleteLeftoverCaptures()
    {
        try
        {
            if (!Directory.Exists(AppPaths.Captures)) return;
            foreach (var csv in Directory.EnumerateFiles(AppPaths.Captures, "*.csv")) File.Delete(csv);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public ObservableCollection<GameWindow> Games { get; } = [];
    public ObservableCollection<ResultView> History { get; } = [];
    public IReadOnlyList<DurationOption> Durations { get; }
    public string? Unavailable { get; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    private GameWindow? _selectedGame;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(StartCommand))]
    [NotifyPropertyChangedFor(nameof(Idle))]
    private bool _running;

    public bool Idle => !Running;

    [ObservableProperty] private string _label = "";
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string? _status;
    [ObservableProperty] private ResultView? _current;

    public void OnActivated()
    {
        if (!Running) LoadGames();
    }

    [RelayCommand]
    private void LoadGames()
    {
        var keep = SelectedGame?.ExeName;
        Games.Clear();
        foreach (var g in ListWindows()) Games.Add(g);
        SelectedGame = Games.FirstOrDefault(g => g.ExeName == keep) ?? Games.FirstOrDefault(g => g.KnownGame);
    }

    private static List<GameWindow> ListWindows()
    {
        var session = Process.GetCurrentProcess().SessionId;
        var list = new List<GameWindow>();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                try
                {
                    if (p.SessionId != session || p.MainWindowHandle == IntPtr.Zero || NotGames.Contains(p.ProcessName)) continue;
                    var title = string.IsNullOrWhiteSpace(p.MainWindowTitle) ? p.ProcessName : p.MainWindowTitle;
                    list.Add(new GameWindow(p.ProcessName + ".exe", title, KnownGames.Contains(p.ProcessName)));
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }
        return list.DistinctBy(g => g.ExeName, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.KnownGame).ThenBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private bool CanStart() => Unavailable is null && !Running && SelectedGame is not null;

    [RelayCommand(CanExecute = nameof(CanStart))]
    private async Task StartAsync()
    {
        var game = SelectedGame!;
        var seconds = Durations.FirstOrDefault(d => d.IsSelected)?.Seconds ?? 60;
        var total = DelaySeconds + seconds;
        _cts = new CancellationTokenSource();
        Running = true;
        Progress = 0;
        Current = null;
        var progress = new Progress<int>(s =>
        {
            Progress = s * 100.0 / total;
            Status = s < DelaySeconds
                ? $"Volte para o jogo. Começo a gravar em {DelaySeconds - s} s."
                : s < total
                    ? $"Gravando: {s - DelaySeconds} de {seconds} s. Jogue normalmente, de preferência sempre o mesmo trecho."
                    : "Analisando os quadros…";
        });
        try
        {
            var result = await PresentMonRunner.RunAsync(game.ExeName, seconds, DelaySeconds, Label.Trim(), progress, _cts.Token);
            _all.Add(result);
            MeasurementStore.Save(_all);
            RebuildHistory();
            Current = History.FirstOrDefault(h => h.Result.Id == result.Id);
            Status = null;
        }
        catch (OperationCanceledException)
        {
            Status = "Medição cancelada.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or TimeoutException
                                       or FileNotFoundException or System.ComponentModel.Win32Exception or IOException)
        {
            Status = ex.Message;
        }
        finally
        {
            Running = false;
            Progress = 0;
            _cts.Dispose();
            _cts = null;
        }
    }

    [RelayCommand]
    public void Cancel() => _cts?.Cancel();

    [RelayCommand]
    private void Show(ResultView item) => Current = item;

    [RelayCommand]
    private void Delete(ResultView item)
    {
        _all.RemoveAll(r => r.Id == item.Result.Id);
        MeasurementStore.Save(_all);
        if (Current?.Result.Id == item.Result.Id) Current = null;
        RebuildHistory();
    }

    /// <summary>Newest first; each entry is compared with the one before it for the same game.</summary>
    private void RebuildHistory()
    {
        History.Clear();
        var ordered = _all.OrderBy(r => r.Date).ToList();
        var views = new List<ResultView>();
        for (var i = 0; i < ordered.Count; i++)
        {
            var previous = ordered.Take(i).LastOrDefault(r => string.Equals(r.Game, ordered[i].Game, StringComparison.OrdinalIgnoreCase));
            views.Add(new ResultView(ordered[i], previous));
        }
        for (var i = views.Count - 1; i >= 0; i--) History.Add(views[i]);
        if (Current is not null) Current = History.FirstOrDefault(h => h.Result.Id == Current.Result.Id);
    }
}
