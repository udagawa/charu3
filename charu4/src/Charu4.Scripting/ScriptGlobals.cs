using Charu4.Core.Macro;

namespace Charu4.Scripting;

/// <summary>
/// C# マクロ (&lt;charuCS&gt;) のグローバル。スクリプトからは
/// <c>Arg</c>, <c>ScriptDir</c>, <c>Sel</c>, <c>Clip</c>, <c>Title</c>, <c>Data</c>, <c>WindowTitle</c>, <c>Now</c>,
/// <c>Keys.Send("ctrl,s")</c>, <c>Shell("notepad")</c>, <c>Open("https://...")</c> が使える。
/// </summary>
public sealed class ScriptGlobals
{
    internal ScriptGlobals(MacroContext ctx, IScriptActions actions, string arg = "", string scriptDir = "", CancellationToken cancel = default)
    {
        Cancel = cancel;
        Arg = arg;
        ScriptDir = scriptDir;
        Sel = ctx.Selection;
        Clip = ctx.Clipboard;
        Title = ctx.Item?.Title ?? "";
        Data = ctx.Item?.Data ?? "";
        WindowTitle = ctx.WindowTitle;
        Now = ctx.Now;
        Keys = new KeyApi(actions);
        _actions = actions;
    }

    private readonly IScriptActions _actions;

    /// <summary>C# プラグイン (plugins\*.csx) として呼ばれたときの引数 ($PLUG-IN&lt;名前,引数&gt;)。&lt;charuCS&gt; では空。</summary>
    public string Arg { get; }

    /// <summary>C# プラグインの .csx があるフォルダ (辞書ファイル等を置く場所)。&lt;charuCS&gt; では空。</summary>
    public string ScriptDir { get; }

    /// <summary>貼り付け先で選択されていた文字列。</summary>
    public string Sel { get; }
    /// <summary>実行前のクリップボード文字列。</summary>
    public string Clip { get; }
    /// <summary>実行中の項目のタイトル。</summary>
    public string Title { get; }
    /// <summary>実行中の項目の本文 (マクロ展開前)。</summary>
    public string Data { get; }
    /// <summary>貼り付け先ウィンドウのタイトル。</summary>
    public string WindowTitle { get; }
    /// <summary>マクロ実行時刻。</summary>
    public DateTime Now { get; }
    public KeyApi Keys { get; }
    /// <summary>中止 (Esc) またはタイムアウトで取り消される。外部プロセスや通信を待つときに使う。</summary>
    public CancellationToken Cancel { get; }

    public void Shell(string commandLine) => _actions.Shell(commandLine);
    public void Open(string target) => _actions.Open(target);

    public sealed class KeyApi(IScriptActions actions)
    {
        /// <summary>キーマクロ書式でキーを送る。例: Keys.Send("ctrl,s"), Keys.Send("tab;3")</summary>
        public void Send(string keyMacro) => actions.SendKeys(keyMacro);
    }
}
