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

    /// <summary>データ追加ダイアログ。anchor の直後 (asChild ならフォルダの先頭) に追加。</summary>
    public static void ShowAddData(AppController app, DataItem? anchor, bool asChild, Action<DataItem?>? done = null)
    {
        _ = new DataEditWindow(app, null, anchor, asChild, r =>
        {
            app.SetAppendHotKeysLater();
            done?.Invoke(r);
        });
    }

    /// <summary>データ編集 (プロパティ) ダイアログ。</summary>
    public static void ShowEditData(AppController app, DataItem item, Action<bool>? done = null)
    {
        _ = new DataEditWindow(app, item, null, false, r => done?.Invoke(r is not null));
    }

    /// <summary>検索ダイアログ。</summary>
    public static void ShowSearch(AppController app, DataItem? start, Action<DataItem?> done)
    {
        _ = new SearchWindow(app, start, done);
    }

    /// <summary>設定画面。OK なら編集後の設定、キャンセルなら null を返す。</summary>
    public static void ShowSettings(AppController app, Action<Core.Settings.Charu4Settings?> done)
    {
        _ = new SettingsWindow(app.Settings, done);
    }
}
