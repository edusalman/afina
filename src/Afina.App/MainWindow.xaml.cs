using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Afina.App.ViewModels;

namespace Afina.App;

public partial class MainWindow : Window
{
    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmCaptionColor = 35;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => DarkTitleBar();
    }

    /// <summary>Dark title bar in the app's own background color (Windows 11).</summary>
    private void DarkTitleBar()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var on = 1;
        DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref on, sizeof(int));
        var color = 0x0015110F; // COLORREF is 0x00BBGGRR: #0F1115
        DwmSetWindowAttribute(hwnd, DwmCaptionColor, ref color, sizeof(int));
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            if (!vm.CanClose())
            {
                e.Cancel = true;
                return;
            }
            // Leaving with Game Mode on: give the user their apps back.
            vm.Shutdown();
        }
        base.OnClosing(e);
    }
}
