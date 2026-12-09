using System.Windows;
using System.Windows.Input;

namespace Afina.App.Views;

public partial class ConfirmDialog : Window
{
    public ConfirmDialog(string title, string message, IEnumerable<string>? items, string ok, string? cancel)
    {
        InitializeComponent();
        TitleText.Text = title;
        MessageText.Text = message;
        var list = items?.ToList() ?? [];
        ItemsList.ItemsSource = list;
        ItemsList.Visibility = list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        OkButton.Content = ok;
        CancelButton.Content = cancel;
        CancelButton.Visibility = cancel is null ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnOk(object sender, RoutedEventArgs e) => DialogResult = true;
    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;

    private void OnDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed) DragMove();
    }
}
