using System.Collections.ObjectModel;
using Afina.App.Services;
using Afina.Core.Startup;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Afina.App.ViewModels;

public partial class StartupItem(StartupEntry entry, bool canToggle) : ObservableObject
{
    public StartupEntry Entry { get; set; } = entry;
    public string DisplayName => Entry.DisplayName;
    public string Subtitle => Entry.Publisher is { } p ? $"{p}  ·  {Entry.Name}" : Entry.Name;
    public string Command => Entry.Command;
    public string? LockReason => Entry.LockReason;
    public string? Note => Entry.Note;
    public bool Locked => Entry.Locked;
    public bool CanToggle { get; } = canToggle;
    public string? AdminNote => !Locked && !CanToggle
        ? "Este vale para todos os usuários do PC: abra o Afina como administrador para mudar."
        : null;

    [ObservableProperty] private bool _isOn = entry.Enabled;
}

public partial class StartupViewModel(AppServices services) : ObservableObject, IPageActivated
{
    public ObservableCollection<StartupItem> Items { get; } = [];

    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private string? _message;

    public void OnActivated() => Load();

    [RelayCommand]
    private void Load()
    {
        Items.Clear();
        foreach (var e in services.Startup.List())
        {
            var machineWide = e.Source is StartupSource.MachineRun or StartupSource.MachineRun32 or StartupSource.CommonFolder;
            Items.Add(new StartupItem(e, !e.Locked && (services.IsAdmin || !machineWide)));
        }
        UpdateSummary();
    }

    private void UpdateSummary() =>
        Summary = $"{Items.Count(i => i.IsOn)} de {Items.Count} abrem com o Windows.";

    [RelayCommand]
    private void Toggle(StartupItem item)
    {
        try
        {
            services.Startup.SetEnabled(item.Entry, item.IsOn);
            item.Entry = item.Entry with { Enabled = item.IsOn };
            Message = item.IsOn
                ? $"“{item.DisplayName}” volta a abrir com o Windows."
                : $"“{item.DisplayName}” não abre mais com o Windows. Vale a partir do próximo login.";
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or InvalidOperationException or System.Security.SecurityException)
        {
            item.IsOn = !item.IsOn;
            Message = ex is InvalidOperationException ? ex.Message : "Esse precisa do Afina aberto como administrador.";
        }
        UpdateSummary();
    }
}
