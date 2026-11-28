using Microsoft.UI.Xaml;

namespace Charu4;

public partial class App : Application
{
    private AppController? _controller;

    public App()
    {
        InitializeComponent();
        // ウィンドウが無くても常駐し続ける
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;
        UnhandledException += (_, e) =>
        {
            Log.Error("UnhandledException", e.Exception);
            e.Handled = true;
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            _controller = new AppController();
            _controller.Start();
        }
        catch (Exception ex)
        {
            Log.Error("Start", ex);
            Interop.Win32Dialogs.Error($"起動に失敗しました。\n{ex.Message}");
            Exit();
        }
    }
}
