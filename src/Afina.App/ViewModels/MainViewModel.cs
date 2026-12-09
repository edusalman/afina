using System.Windows;
using Afina.App.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afina.App.ViewModels;

public sealed record NavItem(string Key, string Title, string Glyph, object ViewModel);

/// <summary>Screens that refresh what they show each time the user opens them.</summary>
public interface IPageActivated
{
    void OnActivated();
}

public partial class MainViewModel : ObservableObject
{
    private readonly AppServices _services;
    private readonly GameModeViewModel _gameMode;
    private readonly MeasureViewModel _measure;

    public MainViewModel(AppServices services)
    {
        _services = services;
        _gameMode = new GameModeViewModel(services);
        _measure = new MeasureViewModel(services);
        Pages =
        [
            new("home", "Início", "", new HomeViewModel(services, this)),
            new("tweaks", "Ajustes", "", new TweaksViewModel(services)),
            new("game", "Modo Jogo", "", _gameMode),
            new("startup", "Inicialização", "", new StartupViewModel(services)),
            new("measure", "Medir", "", _measure),
            new("myths", "O que não fazemos", "", new MythsViewModel()),
        ];
        _selected = Pages[0];
    }

    public IReadOnlyList<NavItem> Pages { get; }
    public bool IsAdmin => _services.IsAdmin;

    [ObservableProperty]
    private NavItem _selected;

    partial void OnSelectedChanged(NavItem? oldValue, NavItem newValue)
    {
        // Ctrl+click on the current item clears the ListBox selection: put the page back.
        if (newValue is null)
        {
            if (oldValue is not null) Application.Current.Dispatcher.BeginInvoke(() => Selected = oldValue);
            return;
        }
        if (newValue.ViewModel is IPageActivated page) page.OnActivated();
    }

    public void Navigate(string key) => Selected = Pages.First(p => p.Key == key);

    [RelayCommand]
    private void RelaunchAsAdmin()
    {
        if (!CanClose()) return;
        if (!AppServices.RelaunchElevated()) return;
        Shutdown();
        Application.Current.Shutdown();
    }

    /// <summary>False while Game Mode is still closing apps: leaving then could strand them closed.</summary>
    public bool CanClose()
    {
        if (!_gameMode.Busy) return true;
        Dialogs.Info("Modo Jogo", "Espere o Modo Jogo terminar de ligar (leva alguns segundos) e tente de novo.");
        return false;
    }

    /// <summary>Gives the user their apps back and stops any running measurement.</summary>
    public void Shutdown()
    {
        _measure.Cancel();
        _gameMode.StopIfActive();
    }
}
