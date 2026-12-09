using System.Windows;
using Afina.App.Views;

namespace Afina.App.Services;

public static class Dialogs
{
    public static bool Confirm(string title, string message, IEnumerable<string>? items = null,
        string ok = "Continuar", string cancel = "Cancelar") =>
        Show(title, message, items, ok, cancel);

    public static void Info(string title, string message) => Show(title, message, null, "Ok", null);

    private static bool Show(string title, string message, IEnumerable<string>? items, string ok, string? cancel)
    {
        var dialog = new ConfirmDialog(title, message, items, ok, cancel);
        if (Application.Current?.MainWindow is { IsVisible: true } owner && !ReferenceEquals(owner, dialog))
            dialog.Owner = owner;
        else
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return dialog.ShowDialog() == true;
    }
}
