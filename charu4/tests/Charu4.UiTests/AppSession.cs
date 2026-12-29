using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using Charu4.Core.Data;
using Charu4.Core.Settings;
using Charu4.Core.Storage;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;

namespace Charu4.UiTests;

/// <summary>画面を操作するテスト。CHARU4_UI_TESTS=1 のときだけ実行 (手元のデスクトップを勝手に操作しないため)。</summary>
public sealed class UiFactAttribute : FactAttribute
{
    public UiFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("CHARU4_UI_TESTS") != "1")
        {
            Skip = "画面を操作するテスト。CHARU4_UI_TESTS=1 で実行";
        }
    }
}

/// <summary>ホットキーやフォーカスは OS 全体で 1 つなので、E2E テストは並列に動かさない。</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class E2ECollection
{
    public const string Name = "E2E";
}

/// <summary>
/// Charu4.exe を一時フォルダにコピーし、ポータブル運用 (exe と同じフォルダの Charu4.toml) で起動する。
/// 利用者の設定・データ (%APPDATA%\Charu4) には触れない。Dispose で終了し、フォルダを消す。
/// </summary>
public sealed class AppSession : IDisposable
{
    /// <summary>ポップアップのホットキー。普段使われない組み合わせ (App.Tests は F24 を使う)。</summary>
    public const string PopupHotKey = "Ctrl+Alt+Shift+F23";

    /// <summary>ストックモードのホットキー (既定はなしなので、テスト用のキーを登録する)。</summary>
    public const string StockHotKey = "Ctrl+Alt+Shift+F22";

    public string Dir { get; }
    public Application App { get; private set; }
    public UIA3Automation Automation { get; } = new();
    public string LogPath => Path.Combine(Dir, "charu4.log");
    private readonly Stopwatch _watch = Stopwatch.StartNew();
    /// <summary>起動からの経過時間 (遅い箇所を調べる用)。</summary>
    public TimeSpan Elapsed => _watch.Elapsed;

    /// <param name="seed">起動前にデータ (Charu4.duckdb) を作る。null なら本体の初期データ (履歴 / 今日の日付)。</param>
    /// <param name="settings">Charu4.toml の内容 (TOML)。デバッグログとテスト用のホットキーは、書いていなければ足す。</param>
    /// <param name="plugins">起動前に plugins\ にコピーする samples\plugins のファイル名。</param>
    public AppSession(Action<DataTree>? seed = null, string settings = "", string[]? plugins = null)
    {
        // 本体は多重起動を防ぐので、利用者の Charu4 が動いていると起動できない
        if (Mutex.TryOpenExisting($"Charu4_SingleInstance_{Environment.UserName}", out var m))
        {
            m.Dispose();
            Assert.Fail("Charu4 が起動中です。終了してから実行してください。");
        }

        var exe = FindExe();
        Dir = Path.Combine(Path.GetTempPath(), "charu4-uitest-" + Guid.NewGuid().ToString("N")[..8]);
        CopyDir(Path.GetDirectoryName(exe)!, Dir);
        // ストックモードキーも専用のキーにする (既定はなし)
        var toml = TomlDoc.Parse(settings);
        Assert.False(toml.HasErrors, string.Join("\n", toml.Errors));
        var general = toml.GetOrAddTable("general");
        if (!general.Has("debug"))
        {
            general.Set("debug", true);
        }
        var popup = toml.GetOrAddTable("popup");
        if (!popup.Has("hotkey"))
        {
            popup.Set("hotkey", PopupHotKey);
        }
        if (!popup.Has("stock_key"))
        {
            popup.Set("stock_key", StockHotKey);
        }
        toml.Save(Path.Combine(Dir, Charu4Settings.FileName));
        if (seed is not null)
        {
            var tree = new DataTree();
            seed(tree);
            new DuckDbDataStore(Path.Combine(Dir, DuckDbDataStore.DefaultFileName)).Save(tree);
        }
        if (plugins is { Length: > 0 })
        {
            var pluginDir = Directory.CreateDirectory(Path.Combine(Dir, "plugins")).FullName;
            foreach (var p in plugins)
            {
                File.Copy(Path.Combine(RepoRoot, "samples", "plugins", p), Path.Combine(pluginDir, p));
            }
        }
        ExePath = Path.Combine(Dir, Path.GetFileName(exe));
        App = Launch();
    }

    public string ExePath { get; }

    /// <summary>charu4 フォルダ (Charu4.slnx のある所)。</summary>
    public static string RepoRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Charu4.slnx")))
            {
                dir = dir.Parent;
            }
            Assert.True(dir is not null, "Charu4.slnx が見つかりません");
            return dir!.FullName;
        }
    }

    private Application Launch()
    {
        var app = Application.Launch(new ProcessStartInfo(ExePath) { WorkingDirectory = Dir });
        // 起動処理 (データ読み込み・ホットキー登録) が終わってメッセージループに入るまで待つ
        app.WaitWhileBusy(TimeSpan.FromSeconds(15));
        Assert.True(Retry.WhileFalse(() => File.Exists(Path.Combine(Dir, "Charu4.duckdb")), TimeSpan.FromSeconds(15)).Result,
            "Charu4.duckdb が作られません (起動に失敗?)");
        Thread.Sleep(300);
        return app;
    }

    /// <summary>
    /// 強制終了して起動し直す (タスクマネージャーでの強制終了と同じ)。データは変更の約 3 秒後とポップアップを閉じたときに保存される。
    /// </summary>
    public void Restart()
    {
        if (!App.HasExited)
        {
            App.Kill();
        }
        Assert.True(Retry.WhileFalse(() => App.HasExited, TimeSpan.FromSeconds(5)).Result, "終了しません");
        App.Dispose();
        // 多重起動防止の Mutex は所有プロセスの終了で解放される
        App = Launch();
    }

    /// <summary>ホットキーでポップアップを開き、そのウィンドウを返す。</summary>
    public Window OpenPopup()
    {
        WaitIdle();
        PressPopupHotKey();
        var popup = Retry.WhileNull(FindPopup, TimeSpan.FromSeconds(5), TimeSpan.FromMilliseconds(100)).Result;
        Assert.True(popup is not null, "ポップアップが表示されません\n" + ReadLog());
        return popup!;
    }

    /// <summary><see cref="PopupHotKey"/> を押す。</summary>
    public static void PressPopupHotKey()
    {
        Chord(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, VirtualKeyShort.F23);
    }

    /// <summary><see cref="StockHotKey"/> を押す。</summary>
    public static void PressStockHotKey()
    {
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.ALT, VirtualKeyShort.SHIFT, VirtualKeyShort.F22);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>
    /// 修飾キー付きでキーを押す (Ctrl+C など)。人の操作と同じく、押してから離すまでに少し間を置く
    /// (一瞬で押して離すと、ホットキーを受けた本体の処理より先に修飾キーが離れることがある)。
    /// </summary>
    public static void Chord(params VirtualKeyShort[] keys)
    {
        foreach (var k in keys)
        {
            Keyboard.Press(k);
            Thread.Sleep(20);
        }
        Thread.Sleep(30);
        foreach (var k in keys.Reverse())
        {
            Keyboard.Release(k);
            Thread.Sleep(20);
        }
        Wait.UntilInputIsProcessed();
    }

    /// <summary>文字列を入力する。</summary>
    public static void Type(string text)
    {
        Keyboard.Type(text);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>表示中のポップアップ (なければ null)。</summary>
    public Window? FindPopup()
    {
        return App.GetAllTopLevelWindows(Automation)
            .FirstOrDefault(w => w.Title == "Charu4" && IsWindowVisible(w.Properties.NativeWindowHandle.Value));
    }

    /// <summary>
    /// ポップアップが開いたままか。違えば、閉じたのか UI Automation で見つからないだけかを分けられるよう、
    /// 前面のウィンドウとログを付けて失敗させる。
    /// </summary>
    public void AssertPopupOpen(Window popup)
    {
        if (FindPopup() is not null)
        {
            return;
        }
        var fg = GetForegroundWindow();
        bool visible = IsWindowVisible(popup.Properties.NativeWindowHandle.Value);
        Assert.Fail($"ポップアップが見つかりません (ウィンドウの表示: {visible}、前面: {WindowName(fg)})\n{ReadLog()}");
    }

    /// <summary>ウィンドウのタイトルとクラス名。</summary>
    private static string WindowName(nint hwnd)
    {
        var title = new StringBuilder(256);
        var cls = new StringBuilder(256);
        GetWindowTextW(hwnd, title, title.Capacity);
        GetClassNameW(hwnd, cls, cls.Capacity);
        return $"「{title}」 {cls}";
    }

    /// <summary>キーを 1 つ押して、処理されるまで待つ。</summary>
    public static void Press(VirtualKeyShort key)
    {
        Keyboard.Type(key);
        Wait.UntilInputIsProcessed();
    }

    /// <summary>タイトルが title の (表示中の) ウィンドウを待つ。</summary>
    public Window WaitWindow(string title, int timeoutMs = 5000)
    {
        var w = Retry.WhileNull(() => App.GetAllTopLevelWindows(Automation)
            .FirstOrDefault(w => w.Title == title && IsWindowVisible(w.Properties.NativeWindowHandle.Value)),
            TimeSpan.FromMilliseconds(timeoutMs), TimeSpan.FromMilliseconds(100)).Result;
        Assert.True(w is not null, $"「{title}」のウィンドウが出ません。出ているもの: {string.Join(", ", App.GetAllTopLevelWindows(Automation).Select(x => x.Title))}");
        return w!;
    }

    /// <summary>
    /// 本体のウィンドウ (とその子孫) から探す。所有されたウィンドウ (MessageBox・WPF の Popup) は UI Automation では
    /// デスクトップ直下ではなく所有者のウィンドウの子に見える。
    /// </summary>
    public AutomationElement? FindInApp(Func<FlaUI.Core.Conditions.ConditionFactory, FlaUI.Core.Conditions.ConditionBase> cond)
    {
        try
        {
            var c = cond(Automation.ConditionFactory);
            foreach (var w in App.GetAllTopLevelWindows(Automation))
            {
                if (w.FindFirst(FlaUI.Core.Definitions.TreeScope.Subtree, c) is { } e)
                {
                    return e;
                }
            }
        }
        catch
        {
            // 探している間にウィンドウが閉じた
        }
        return null;
    }

    /// <summary>本体の MessageBox (Win32 のダイアログ #32770) を待ち、本文を返す。</summary>
    public (Window Box, string Text) WaitMessageBox(int timeoutMs = 5000)
    {
        var box = Retry.WhileNull(() => FindInApp(cf => cf.ByClassName("#32770")),
            TimeSpan.FromMilliseconds(timeoutMs), TimeSpan.FromMilliseconds(100)).Result?.AsWindow();
        Assert.True(box is not null, "メッセージボックスが出ません");
        var text = string.Join("\n", box!.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Text)).Select(t => t.Name));
        return (box, text);
    }

    /// <summary>メッセージボックスが閉じるまで待つ。</summary>
    public bool WaitMessageBoxClosed(int timeoutMs = 3000)
    {
        return Retry.WhileFalse(() => FindInApp(cf => cf.ByClassName("#32770")) is null,
            TimeSpan.FromMilliseconds(timeoutMs), TimeSpan.FromMilliseconds(100)).Result;
    }

    /// <summary>
    /// Shift+矢印キー。FlaUI の TypeSimultaneously だと、矢印が拡張キーとして送られずテンキー扱いになり、
    /// Windows が Shift を一時的に離した入力に変えてしまう。
    /// </summary>
    public static void ShiftArrow(VirtualKeyShort arrow)
    {
        ushort vk = (ushort)arrow;
        var inputs = new[]
        {
            new INPUT { type = 1, ki = new KEYBDINPUT { wVk = 0x10 } },
            new INPUT { type = 1, ki = new KEYBDINPUT { wVk = vk, dwFlags = 1 } },
            new INPUT { type = 1, ki = new KEYBDINPUT { wVk = vk, dwFlags = 1 | 2 } },
            new INPUT { type = 1, ki = new KEYBDINPUT { wVk = 0x10, dwFlags = 2 } },
        };
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        Wait.UntilInputIsProcessed();
    }

    /// <summary>アプリケーションキー (拡張キー)。</summary>
    public static void PressApps() => PressVk(0x5D, extended: true);

    /// <summary>Alt 単独 (左 Alt)。FlaUI の ALT は拡張キー (右 Alt) で送られる。</summary>
    public static void PressAlt() => PressVk(0x12, extended: false);

    /// <summary>メッセージボックスのボタン ("はい" "いいえ" "OK" など。アクセスキー付きの名前でも前方一致で探す) を押す。</summary>
    public static void ClickButton(AutomationElement parent, string name)
    {
        var b = Retry.WhileNull(() => parent.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Button))
            .FirstOrDefault(e => e.Name == name || e.Name.StartsWith(name + "(", StringComparison.Ordinal)), TimeSpan.FromSeconds(3)).Result;
        Assert.True(b is not null, $"ボタン「{name}」がありません");
        b!.AsButton().Invoke();
    }

    /// <summary>表示中のコンテキストメニュー (WPF の ContextMenu は独立したポップアップのウィンドウ)。</summary>
    public AutomationElement WaitContextMenu()
    {
        var menu = Retry.WhileNull(() => FindInApp(cf => cf.ByClassName("ContextMenu")),
            TimeSpan.FromSeconds(3), TimeSpan.FromMilliseconds(100)).Result;
        Assert.True(menu is not null, "メニューが出ません");
        return menu!;
    }

    /// <summary>メニュー項目の名前 (アクセスキーの "_" は UIA の名前では消える)。</summary>
    public static string[] MenuItemNames(AutomationElement menu)
    {
        return menu.FindAllChildren(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.MenuItem)).Select(e => e.Name).ToArray();
    }

    public static void InvokeMenuItem(AutomationElement menu, string prefix)
    {
        var mi = menu.FindAllChildren(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.MenuItem))
            .FirstOrDefault(e => e.Name.StartsWith(prefix, StringComparison.Ordinal));
        Assert.True(mi is not null, $"メニュー「{prefix}」がありません: {string.Join(", ", MenuItemNames(menu))}");
        mi!.AsMenuItem().Invoke();
    }

    /// <summary>仮想キーを SendInput で押して離す。FlaUI の Keyboard は Apps キーなどに拡張キーのフラグを付けないので、こちらを使う。</summary>
    public static void PressVk(ushort vk, bool extended)
    {
        uint flags = extended ? 1u : 0u; // KEYEVENTF_EXTENDEDKEY
        var inputs = new[]
        {
            new INPUT { type = 1, ki = new KEYBDINPUT { wVk = vk, dwFlags = flags } },
            new INPUT { type = 1, ki = new KEYBDINPUT { wVk = vk, dwFlags = flags | 2 /* KEYUP */ } },
        };
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
        Wait.UntilInputIsProcessed();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public nint dwExtraInfo;
    }

    /// <summary>INPUT (キーボードのみ使う。union の大きさは MOUSEINPUT に合わせる)。</summary>
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct INPUT
    {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public KEYBDINPUT ki;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint n, INPUT[] inputs, int size);

    /// <summary>ウィンドウが非表示になるまで待つ。</summary>
    public static bool WaitHidden(Window w, int timeoutMs = 3000)
    {
        var hwnd = w.Properties.NativeWindowHandle.Value;
        return Retry.WhileTrue(() => IsWindowVisible(hwnd), TimeSpan.FromMilliseconds(timeoutMs), TimeSpan.FromMilliseconds(50)).Result;
    }

    /// <summary>ログ (debug = true) の全文。本体が書き込み中でも読めるよう共有で開く。</summary>
    public string ReadLog()
    {
        if (!File.Exists(LogPath))
        {
            return "";
        }
        using var fs = new FileStream(LogPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var r = new StreamReader(fs, Encoding.UTF8);
        return r.ReadToEnd();
    }

    /// <summary>
    /// 前のポップアップの後処理 (貼り付け・クリップボードの復元・保存) が終わるまで待つ。その間のホットキーは本体が無視する。
    /// ログの「Popup: 閉じる」と「OnPopupClosed: 保存」の行数が揃えば終わっている。
    /// </summary>
    public void WaitIdle(int timeoutMs = 15000)
    {
        static int Count(string log, string s)
        {
            int n = 0;
            for (int i = log.IndexOf(s, StringComparison.Ordinal); i >= 0; i = log.IndexOf(s, i + s.Length, StringComparison.Ordinal))
            {
                n++;
            }
            return n;
        }
        Assert.True(Retry.WhileFalse(() =>
        {
            var log = ReadLog();
            return Count(log, "Popup: 閉じる") == Count(log, "OnPopupClosed: 保存");
        }, TimeSpan.FromMilliseconds(timeoutMs), TimeSpan.FromMilliseconds(50)).Result, "前の貼り付けが終わりません\n" + ReadLog());
        Thread.Sleep(50);
    }

    /// <summary>貼り付け先のテキストが expected になるのを待つ。違えばログ付きで失敗させる。</summary>
    public void AssertText(TargetWindow target, string expected, int timeoutMs = 5000)
    {
        var text = target.WaitText(t => t == expected, timeoutMs);
        Assert.True(text == expected, $"期待「{expected}」実際「{text}」\n{ReadLog()}\n--- 貼り付け先が受け取ったもの\n{target.Events}");
    }

    /// <summary>ログに text を含む行が出るまで待つ。</summary>
    public void WaitLog(string text, int timeoutMs = 5000)
    {
        Assert.True(Retry.WhileFalse(() => ReadLog().Contains(text), TimeSpan.FromMilliseconds(timeoutMs), TimeSpan.FromMilliseconds(100)).Result,
            $"ログに「{text}」が出ません:\n{ReadLog()}");
    }

    /// <summary>ポップアップを開き、絞り込みで title を選んで Enter (貼り付け)。</summary>
    public void Paste(string filter, string? title = null)
    {
        var p = new PopupView(this, OpenPopup());
        p.Filter(filter, title ?? filter);
        Press(VirtualKeyShort.ENTER);
    }

    /// <summary>ログに [ERROR] が出ていない (ST-13)。</summary>
    public void AssertNoErrorInLog()
    {
        var errors = ReadLog().Split('\n').Where(l => l.Contains("[ERROR]")).ToList();
        Assert.True(errors.Count == 0, "ログに [ERROR]:\n" + string.Join("\n", errors));
    }

    public void Dispose()
    {
        try
        {
            App.Kill();
        }
        catch
        {
            // 既に終了している
        }
        App.Dispose();
        Automation.Dispose();
        try
        {
            Retry.WhileException(() => Directory.Delete(Dir, true), TimeSpan.FromSeconds(5));
        }
        catch
        {
            // 消せなくてもテストの結果には関係しない (一時フォルダ)
        }
    }

    /// <summary>CHARU4_EXE、なければ同じ構成の build.ps1 の出力 (単一ファイルに発行した exe)。</summary>
    private static string FindExe()
    {
        if (Environment.GetEnvironmentVariable("CHARU4_EXE") is { Length: > 0 } env)
        {
            Assert.True(File.Exists(env), $"CHARU4_EXE のファイルがありません: {env}");
            return env;
        }
#if DEBUG
        const string config = "Debug";
#else
        const string config = "Release";
#endif
        var exe = Path.Combine(RepoRoot, "src", "Charu4.App", "bin", "Windows_NT", "x64", config,
            "net10.0-windows10.0.19041.0", "win-x64", "publish", "Charu4.exe");
        Assert.True(File.Exists(exe), $"Charu4.exe がありません。先に .\\build.ps1 {config} でビルドしてください: {exe}");
        return exe;
    }

    /// <summary>ビルド出力をコピーする。ビルドした PC で前に動かしたときの設定・データ・ログは持ち込まない。</summary>
    private static void CopyDir(string src, string dst)
    {
        string[] skip = { "Charu4.toml", "Charu4.duckdb", "Charu4.duckdb.wal", "charu4.log" };
        Directory.CreateDirectory(dst);
        foreach (var f in Directory.GetFiles(src))
        {
            if (!skip.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase))
            {
                File.Copy(f, Path.Combine(dst, Path.GetFileName(f)));
            }
        }
        foreach (var d in Directory.GetDirectories(src))
        {
            CopyDir(d, Path.Combine(dst, Path.GetFileName(d)));
        }
    }

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint hwnd);

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetWindowTextW(nint hwnd, StringBuilder text, int max);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassNameW(nint hwnd, StringBuilder name, int max);
}
