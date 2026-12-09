using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using Afina.App.Services;
using Afina.Core.Backup;
using Afina.Core.Diagnostics;
using Afina.Core.Tweaks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afina.App.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly AppServices _s;
    private readonly MainViewModel _main;

    public HomeViewModel(AppServices services, MainViewModel main)
    {
        _s = services;
        _main = main;
        _s.TweaksChanged += (_, _) => UpdateSummary();
        UpdateSummary();
        RefreshCommand.Execute(null);
    }

    public ObservableCollection<DiagnosticCheck> Checks { get; } = [];
    public ObservableCollection<AntiCheatItem> AntiCheat { get; } = [];

    [ObservableProperty] private bool _loading = true;
    [ObservableProperty] private string _specs = "Lendo o hardware…";
    [ObservableProperty] private string _headline = "";
    [ObservableProperty] private string _subline = "";
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string? _message;
    [ObservableProperty] private bool _busy;
    [ObservableProperty] private bool _canOptimize;
    [ObservableProperty] private bool _canUndo;

    private void UpdateSummary()
    {
        var states = _s.Engine.Tweaks.Where(t => t.Recommended)
            .Select(t => (Tweak: t, State: _s.Engine.Detect(t)))
            .Where(x => x.State != TweakState.Unavailable)
            .ToList();
        var on = states.Count(x => x.State == TweakState.Applied);
        Headline = $"{on} de {states.Count} ativos";
        Progress = states.Count == 0 ? 0 : (double)on / states.Count;
        var pending = states.Where(x => x.State != TweakState.Applied).Select(x => x.Tweak).ToList();
        Subline = pending.Count == 0
            ? "Tudo no lugar. O que ainda dá para ganhar está no diagnóstico abaixo."
            : "Faltam: " + string.Join(", ", pending.Select(t => t.Title)) + ".";
        CanOptimize = !Busy && pending.Any(_s.CanApply);
        CanUndo = !Busy && _s.Engine.Changed().Count > 0;
    }

    [RelayCommand]
    private async Task OptimizeAsync()
    {
        var pending = _s.Engine.PendingRecommended().Where(_s.CanApply).ToList();
        if (pending.Count == 0) return;
        if (!Dialogs.Confirm("Otimizar",
                "Vou aplicar estes ajustes. Cada um guarda o valor de antes e pode ser desfeito aqui no Afina.",
                pending.Select(t => t.Title), "Aplicar"))
            return;

        Busy = true;
        UpdateSummary();
        try
        {
            if (_s.IsAdmin && _s.Settings.RestorePointAt is null)
            {
                Message = "Criando ponto de restauração do Windows… (pode levar uns segundos)";
                var point = await Task.Run(() => RestorePoint.Create("Afina: antes dos ajustes"));
                if (point.Created)
                {
                    _s.Settings.RestorePointAt = DateTime.Now;
                    _s.Settings.Save();
                }
                else if (!Dialogs.Confirm("Ponto de restauração", point.Message +
                             "\n\nContinuar mesmo assim? O Afina guarda o valor original de cada ajuste e desfaz sozinho."))
                {
                    Message = null;
                    return;
                }
            }

            Message = "Aplicando…";
            var results = await _s.RunTweaksAsync(() => _s.Engine.ApplyAll(pending));
            Message = Summarize(results, "aplicado", "aplicados");
        }
        finally
        {
            Busy = false;
            _s.NotifyTweaksChanged();
        }
    }

    [RelayCommand]
    private async Task UndoAllAsync()
    {
        var changed = _s.Engine.Changed();
        if (changed.Count == 0) return;
        if (!Dialogs.Confirm("Desfazer tudo", "Estes ajustes voltam ao valor que tinham antes do Afina:",
                changed.Select(t => t.Title), "Desfazer"))
            return;
        Busy = true;
        try
        {
            var results = await _s.RunTweaksAsync(_s.Engine.RevertAllChanged);
            Message = Summarize(results, "desfeito", "desfeitos");
        }
        finally
        {
            Busy = false;
            _s.NotifyTweaksChanged();
        }
    }

    internal static string Summarize(IReadOnlyList<TweakResult> results, string singular, string plural)
    {
        var ok = results.Where(r => r.Ok).ToList();
        var text = ok.Count == 1 ? $"1 ajuste {singular}." : $"{ok.Count} ajustes {plural}.";
        if (ok.Any(r => r.Tweak.RequiresRestart)) text += " Reinicie o PC para valer tudo.";
        var failed = results.Where(r => !r.Ok).ToList();
        if (failed.Count > 0) text += " Não deu: " + string.Join("; ", failed.Select(f => $"{f.Tweak.Title} ({f.Error})")) + ".";
        return text;
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        Loading = true;
        try
        {
            var report = await Task.Run(() => DiagnosticsRunner.Run(_s.Context.Registry));
            Specs = DescribeSystem(report.System);
            Checks.Clear();
            foreach (var c in report.Checks.OrderBy(c => c.Status switch { CheckStatus.Warn => 0, CheckStatus.Info => 2, _ => 1 }))
                Checks.Add(c);
            AntiCheat.Clear();
            foreach (var a in report.AntiCheat) AntiCheat.Add(a);
        }
        finally
        {
            Loading = false;
        }
    }

    [RelayCommand]
    private void RunAction(DiagnosticCheck check)
    {
        switch (check.Action)
        {
            case DiagnosticAction.OpenStartup: _main.Navigate("startup"); break;
            case DiagnosticAction.OpenGameMode: _main.Navigate("game"); break;
            case DiagnosticAction.OpenDisplaySettings: AppServices.OpenAsUser("ms-settings:display-advanced"); break;
            case DiagnosticAction.OpenGpuDriverPage: AppServices.OpenAsUser("https://www.nvidia.com/pt-br/drivers/"); break;
        }
    }

    private static string DescribeSystem(SystemInfo sys)
    {
        var cpu = Regex.Replace(sys.Cpu, @"\s*(\d+-Core Processor|Processor|CPU @.*|\(R\)|\(TM\))", "").Trim();
        var parts = new List<string> { cpu };
        if (sys.MainGpu is { } gpu) parts.Add(gpu.Name.Replace("NVIDIA ", "").Replace("AMD ", ""));
        if (sys.RamGb > 0) parts.Add($"{Math.Round(sys.RamGb):0} GB RAM");
        if (sys.Display is { } d) parts.Add($"{d.Width}×{d.Height} {d.CurrentHz} Hz");
        parts.Add(sys.Os);
        return string.Join("  ·  ", parts);
    }

    partial void OnBusyChanged(bool value) => UpdateSummary();
}
