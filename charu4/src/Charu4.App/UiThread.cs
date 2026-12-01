using System.Windows;
using System.Windows.Threading;

namespace Charu4;

/// <summary>UI スレッドへの処理の受け渡し・タイマー・終了。UI スレッドで生成する。</summary>
internal sealed class UiThread
{
    private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;

    public bool HasAccess => _dispatcher.CheckAccess();

    public void Post(Action action)
    {
        _dispatcher.BeginInvoke(action);
    }

    /// <summary>1 回だけ実行するタイマー。戻り値を Dispose すると止める。</summary>
    public IDisposable StartOnce(TimeSpan delay, Action action)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher) { Interval = delay };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            action();
        };
        timer.Start();
        return new Stopper(timer.Stop);
    }

    public static void ExitApp()
    {
        Application.Current.Shutdown();
    }

    private sealed class Stopper(Action stop) : IDisposable
    {
        public void Dispose()
        {
            stop();
        }
    }
}
