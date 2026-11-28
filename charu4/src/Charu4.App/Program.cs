using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace Charu4;

public static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // 多重起動防止 (ユーザーごと)
        using var mutex = new Mutex(true, $"Charu4_SingleInstance_{Environment.UserName}", out bool created);
        if (!created)
        {
            Interop.Win32Dialogs.Show("Charu4 は既に起動しています。");
            return 0;
        }
        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(p =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            _ = new App();
        });
        return 0;
    }
}
