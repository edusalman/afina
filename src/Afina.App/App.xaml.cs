using System.Windows;
using System.Windows.Threading;
using Afina.App.Services;
using Afina.App.ViewModels;
using Afina.Core.Platform;

namespace Afina.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Afina needs administrator for power, HKLM and PresentMon. Ask once with UAC;
        // if the user says no, it still opens in read-only mode. --no-elevate skips the prompt.
        var isAdmin = Elevation.IsAdmin();
        if (!isAdmin && !e.Args.Contains("--no-elevate") && AppServices.RelaunchElevated())
        {
            Shutdown();
            return;
        }

        DispatcherUnhandledException += OnUnhandled;
        var services = new AppServices(isAdmin);
        var window = new MainWindow { DataContext = new MainViewModel(services) };
        MainWindow = window;
        window.Show();
    }

    private static void OnUnhandled(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Dialogs.Info("Algo deu errado", e.Exception.Message);
        e.Handled = true;
    }
}
