using System.Windows;

namespace Charu4;

public partial class App : Application
{
    private AppController? _controller;

    public App()
    {
        InitializeComponent();
        DispatcherUnhandledException += (_, e) =>
        {
            Log.Error("UnhandledException", e.Exception);
            e.Handled = true;
        };
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            _controller = new AppController();
            _controller.Start();
        }
        catch (Exception ex)
        {
            Log.Error("Start", ex);
            Interop.Win32Dialogs.Error($"起動に失敗しました。\n{ex.Message}");
            Shutdown();
        }
    }
}
