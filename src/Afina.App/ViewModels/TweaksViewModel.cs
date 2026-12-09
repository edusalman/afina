using System.Collections.ObjectModel;
using Afina.App.Services;
using Afina.Core.Tweaks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afina.App.ViewModels;

public sealed record TweakGroup(string Title, IReadOnlyList<TweakItem> Items);

public partial class TweakItem(Tweak tweak) : ObservableObject
{
    public Tweak Tweak { get; } = tweak;
    public string Title => Tweak.Title;
    public string Description => Tweak.Description;
    public string? Note => Tweak.Note;
    public Evidence Evidence => Tweak.Evidence;
    public bool RequiresRestart => Tweak.RequiresRestart;

    public string EvidenceText => Tweak.Evidence switch
    {
        Evidence.Comprovado => "Comprovado",
        Evidence.Situacional => "Depende do PC",
        Evidence.EfeitoPequeno => "Efeito pequeno",
        _ => "Conforto",
    };

    [ObservableProperty] private bool _isOn;
    [ObservableProperty] private bool _canToggle;
    [ObservableProperty] private string? _stateText;
    [ObservableProperty] private bool _busy;

    public void Refresh(AppServices s)
    {
        var state = s.Engine.Detect(Tweak);
        IsOn = state == TweakState.Applied;
        CanToggle = !Busy && state != TweakState.Unavailable && s.CanApply(Tweak);
        StateText = state switch
        {
            TweakState.Partial => "Parcial",
            TweakState.Unavailable => "Indisponível neste PC",
            _ when !s.CanApply(Tweak) => "Precisa de administrador",
            _ => null,
        };
    }
}

public partial class TweaksViewModel : ObservableObject, IPageActivated
{
    private readonly AppServices _s;

    public TweaksViewModel(AppServices services)
    {
        _s = services;
        Groups = services.Engine.Tweaks
            .GroupBy(t => t.Category)
            .Select(g => new TweakGroup(CategoryTitle(g.Key), g.Select(t => new TweakItem(t)).ToList()))
            .ToList();
        _s.TweaksChanged += (_, _) => Refresh();
        Refresh();
    }

    public IReadOnlyList<TweakGroup> Groups { get; }

    [ObservableProperty] private string? _message;
    [ObservableProperty] private bool _canUndo;

    private static string CategoryTitle(TweakCategory c) => c switch
    {
        TweakCategory.Energia => "ENERGIA",
        TweakCategory.Graficos => "GRÁFICOS",
        TweakCategory.Entrada => "MOUSE E TECLADO",
        _ => "SISTEMA",
    };

    public void OnActivated() => Refresh();

    private void Refresh()
    {
        foreach (var item in Groups.SelectMany(g => g.Items)) item.Refresh(_s);
        CanUndo = _s.Engine.Changed().Count > 0;
    }

    /// <summary>The switch has already flipped IsOn; make Windows match it.</summary>
    [RelayCommand]
    private async Task ToggleAsync(TweakItem item)
    {
        var turnOn = item.IsOn;
        item.Busy = true;
        item.CanToggle = false;
        var result = await _s.RunTweaksAsync(() => turnOn ? _s.Engine.Apply(item.Tweak) : _s.Engine.Revert(item.Tweak));
        item.Busy = false;
        Message = result.Ok
            ? $"“{item.Title}” {(turnOn ? "ligado" : "desligado")}." + (item.RequiresRestart ? " Reinicie o PC para valer." : "") + (item.Note is { } n && turnOn ? " " + n : "")
            : $"Não deu para mudar “{item.Title}”: {result.Error}";
        _s.NotifyTweaksChanged();
    }

    [RelayCommand]
    private async Task UndoAllAsync()
    {
        var changed = _s.Engine.Changed();
        if (changed.Count == 0) return;
        if (!Dialogs.Confirm("Desfazer tudo", "Estes ajustes voltam ao valor que tinham antes do Afina:",
                changed.Select(t => t.Title), "Desfazer"))
            return;
        var results = await _s.RunTweaksAsync(_s.Engine.RevertAllChanged);
        Message = HomeViewModel.Summarize(results, "desfeito", "desfeitos");
        _s.NotifyTweaksChanged();
    }
}
