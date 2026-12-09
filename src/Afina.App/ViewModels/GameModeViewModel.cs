using System.Collections.ObjectModel;
using Afina.App.Services;
using Afina.Core.GameMode;
using Afina.Core.Tweaks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afina.App.ViewModels;

public partial class CloseApp : ObservableObject
{
    public required string Name { get; init; }
    public required string DisplayName { get; init; }
    public required string Detail { get; init; }

    [ObservableProperty] private bool _isSelected;
}

public partial class GameModeViewModel : ObservableObject, IPageActivated
{
    private readonly AppServices _s;
    private bool _loading;

    public GameModeViewModel(AppServices services)
    {
        _s = services;
        _holdTimer = services.Settings.GameModeTimer;
        _reopen = services.Settings.GameModeReopen;
        UpdateStatus();
    }

    public ObservableCollection<CloseApp> Apps { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditTimer))]
    private bool _active;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditTimer), nameof(NotBusy))]
    private bool _busy;

    /// <summary>The timer is set when Game Mode starts, so the switch only matters while it is off.</summary>
    public bool CanEditTimer => !Active && !Busy;
    public bool NotBusy => !Busy;
    [ObservableProperty] private bool _holdTimer;
    [ObservableProperty] private bool _reopen;
    [ObservableProperty] private string _statusText = "";
    [ObservableProperty] private string _buttonText = "";
    [ObservableProperty] private string _timerText = "";
    [ObservableProperty] private string? _report;
    [ObservableProperty] private bool _globalTimerOff;

    public void OnActivated()
    {
        LoadApps();
        UpdateStatus();
    }

    partial void OnHoldTimerChanged(bool value)
    {
        _s.Settings.GameModeTimer = value;
        _s.Settings.Save();
    }

    partial void OnReopenChanged(bool value)
    {
        _s.Settings.GameModeReopen = value;
        _s.Settings.Save();
    }

    [RelayCommand]
    private void LoadApps()
    {
        _loading = true;
        foreach (var app in Apps) app.PropertyChanged -= OnAppChanged;
        Apps.Clear();
        var saved = new HashSet<string>(_s.Settings.GameModeCloseApps, StringComparer.OrdinalIgnoreCase);
        foreach (var app in RunningApps.List().Take(30))
            Apps.Add(new CloseApp
            {
                Name = app.ProcessName,
                DisplayName = app.DisplayName,
                Detail = $"{app.ProcessName}.exe  ·  {app.MemoryBytes / 1024d / 1024:0} MB",
                IsSelected = saved.Remove(app.ProcessName),
            });
        // Apps chosen before that are not open right now stay on the list.
        foreach (var name in saved)
            Apps.Add(new CloseApp { Name = name, DisplayName = name, Detail = "Não está aberto agora", IsSelected = true });
        foreach (var app in Apps) app.PropertyChanged += OnAppChanged;
        _loading = false;
    }

    private void OnAppChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_loading || e.PropertyName != nameof(CloseApp.IsSelected)) return;
        _s.Settings.GameModeCloseApps = Apps.Where(a => a.IsSelected).Select(a => a.Name).ToList();
        _s.Settings.Save();
    }

    [RelayCommand]
    private async Task ToggleAsync()
    {
        Busy = true;
        try
        {
            if (!_s.GameMode.Active)
            {
                var names = Apps.Where(a => a.IsSelected).Select(a => a.Name).ToList();
                var result = await _s.GameMode.StartAsync(names, HoldTimer);
                var parts = new List<string>();
                parts.Add(result.Closed.Count > 0 ? $"Fechei: {string.Join(", ", result.Closed)}." : "Nenhum app para fechar.");
                if (result.Failed.Count > 0) parts.Add($"Não fechei: {string.Join(", ", result.Failed)}.");
                if (HoldTimer) parts.Add(result.TimerMs is { } t ? $"Timer em {t:0.###} ms." : "O Windows recusou o timer fino.");
                Report = string.Join(" ", parts);
            }
            else
            {
                var reopened = _s.GameMode.Stop(Reopen);
                Report = reopened.Count > 0 ? $"Reabri: {string.Join(", ", reopened)}." : "Modo Jogo desligado.";
            }
        }
        finally
        {
            Busy = false;
            UpdateStatus();
            LoadApps();
        }
    }

    public void StopIfActive()
    {
        if (_s.GameMode.Active) _s.GameMode.Stop(Reopen);
    }

    private void UpdateStatus()
    {
        Active = _s.GameMode.Active;
        StatusText = Active ? "Ligado" : "Desligado";
        ButtonText = Active ? "Desligar Modo Jogo" : "Ligar Modo Jogo";
        TimerText = TimerResolution.Query() is { } q
            ? $"Timer do Windows agora: {q.Current:0.###} ms (o mais fino possível é {q.Finest:0.###} ms)."
            : "";
        var global = _s.Engine.Tweaks.FirstOrDefault(t => t.Id == "sys.timer");
        GlobalTimerOff = global is not null && _s.Engine.Detect(global) != TweakState.Applied;
    }
}
