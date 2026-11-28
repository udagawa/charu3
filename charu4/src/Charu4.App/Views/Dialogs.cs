using Charu4.Core.Data;
using Charu4.Interop;

namespace Charu4.Views;

/// <summary>各種ダイアログの呼び出し口。</summary>
internal static class Dialogs
{
    public static void ShowAbout()
    {
        Win32Dialogs.Show($"{AppController.AppName} Version {AppController.Version}\n\nCharu3 (c) Keizi の C# + WinUI 3 移植版");
    }

    /// <summary>データ追加ダイアログ (TODO11 で実装)。</summary>
    public static void ShowAddData(AppController app, DataItem? anchor, bool asChild, Action<DataItem?>? done = null)
    {
        Win32Dialogs.Show("データ追加ダイアログは未実装です (TODO11)");
        done?.Invoke(null);
    }

    /// <summary>データ編集ダイアログ (TODO11 で実装)。</summary>
    public static void ShowEditData(AppController app, DataItem item, Action<bool>? done = null)
    {
        Win32Dialogs.Show("編集ダイアログは未実装です (TODO11)");
        done?.Invoke(false);
    }

    /// <summary>検索ダイアログ (TODO11 で実装)。</summary>
    public static void ShowSearch(AppController app, DataItem? start, Action<DataItem?> done)
    {
        Win32Dialogs.Show("検索ダイアログは未実装です (TODO11)");
        done(null);
    }

    /// <summary>設定画面 (TODO12 で実装)。</summary>
    public static void ShowSettings(AppController app, Action<bool> done)
    {
        Win32Dialogs.Show("設定画面は未実装です (TODO12)");
        done(false);
    }
}
