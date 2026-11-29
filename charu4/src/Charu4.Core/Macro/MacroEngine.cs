using Charu4.Core.Data;

namespace Charu4.Core.Macro;

/// <summary>マクロ実行時の外部操作 (App 側で実装。テストではモック)。</summary>
public interface IMacroHost
{
    /// <summary>$RELATE&lt;...&gt;: 関連付けで開く。</summary>
    void ShellOpen(string target);
    /// <summary>$SHELL&lt;...&gt;: コマンドラインを起動し入力待ちになるまで待つ。</summary>
    void RunCommand(string commandLine);
    /// <summary>警告 (未対応マクロ等) の通知。</summary>
    void Warn(string message);
}

/// <summary>C# マクロ (&lt;charuCS&gt;) の実行器 (TODO7b で実装)。</summary>
public interface ICSharpMacroRunner
{
    string Run(string code, MacroContext context);
}

/// <summary>
/// $PLUG-IN&lt;DLL名,引数&gt; の実行 (組み込みプラグインやユーザーの C# プラグイン)。
/// 該当プラグインが無ければ null を返す。
/// </summary>
public interface IMacroPluginResolver
{
    string? Invoke(string dllPath, string argument, MacroContext context);
}

/// <summary>マクロ展開時の入力。</summary>
public sealed record MacroContext(
    string Selection, string Clipboard, DataItem? Item, string WindowTitle, DateTime Now)
{
    /// <summary>ユーザーの中止 (Esc)。C# マクロには Cancel として渡す。</summary>
    public CancellationToken Cancellation { get; init; }
}

/// <summary>貼り付け単位 (テキストとその後に押すキーマクロ)。</summary>
public sealed record PasteSegment(string Text, string? KeyMacro);

/// <summary>
/// Charu3 互換マクロの展開 (旧 convertMacro / execData の分割処理)。
/// </summary>
public sealed class MacroEngine
{
    public const string MacroStart = "<charuMACRO>", MacroEnd = "</charuMACRO>";
    public const string KeyStart = "<charuMACRO_KEY>", KeyEnd = "</charuMACRO_KEY>";
    public const string CsStart = "<charuCS>", CsEnd = "</charuCS>";
    const string ShellStart = "$SHELL<", ShellEnd = ">$SHELL";
    const string RelateStart = "$RELATE<", RelateEnd = ">$RELATE";
    public const string PlugStart = "$PLUG-IN<", PlugEnd = ">$PLUG-IN";

    // 選択文字列などに含まれるタグを誤って解釈しないための退避文字列 (旧実装と同じ)
    const string Esc1 = "<charuMACR@c3mO@>", Esc2 = "</charuMACR@c3mO@>",
                 Esc3 = "@c3m$@PLUG-IN<", Esc4 = ">@c3m$@PLUG-IN", Esc5 = "@c3m$@CLIP";

    private readonly IMacroHost _host;
    public ICSharpMacroRunner? CSharpRunner { get; set; }
    public IMacroPluginResolver? Plugins { get; set; }

    public MacroEngine(IMacroHost host) => _host = host;

    /// <summary>
    /// 本文のマクロを展開する。macroName が "no" なら展開しない。
    /// それ以外 (旧版のマクロプラグイン名含む) は内蔵マクロとして扱う。
    /// </summary>
    public string Expand(string data, MacroContext ctx, string? macroName = null)
    {
        if (string.Equals(macroName, "no", StringComparison.OrdinalIgnoreCase))
        {
            return data;
        }
        var sel = ctx.Selection;
        var clip = ctx.Clipboard;
        if (data.Contains("$SEL"))
        {
            sel = sel.Replace(MacroStart, Esc1).Replace(MacroEnd, Esc2).Replace(PlugStart, Esc3)
                     .Replace(PlugEnd, Esc4).Replace("$CLIP", Esc5);
        }

        if (data.Contains("$CLIP"))
        {
            clip = clip.Replace(MacroStart, Esc1).Replace(MacroEnd, Esc2).Replace(PlugStart, Esc3).Replace(PlugEnd, Esc4);
        }

        var src = data.Replace("<charu2MACRO>", MacroStart).Replace("</charu2MACRO>", MacroEnd);
        int end = 0;
        while (true)
        {
            int start = src.IndexOf(MacroStart, end, StringComparison.Ordinal);
            if (start < 0)
            {
                break;
            }

            end = src.IndexOf(MacroEnd, start, StringComparison.Ordinal);
            if (end < 0)
            {
                end = src.Length;
            }
            else
            {
                end += MacroEnd.Length;
            }

            var tag = src[start..end];
            var body = tag.Replace(MacroStart, "").Replace(MacroEnd, "");
            body = ExpandBody(body, sel, clip, ctx);
            src = src[..start] + body + src[end..];
            end = start + body.Length;
        }
        if (src.Contains("@c3m"))
        {
            src = src.Replace("@c3mO@", "O").Replace("@c3m$@", "$");
        }

        if (src.Contains(CsStart, StringComparison.Ordinal))
        {
            src = ExpandCSharp(src, ctx);
        }

        return src;
    }

    private string ExpandBody(string b, string sel, string clip, MacroContext ctx)
    {
        var t = ctx.Now;
        static string R(string s, string token, Func<string> value) => s.Contains(token, StringComparison.Ordinal) ? s.Replace(token, value()) : s;

        b = R(b, "$Y", () => $"{t.Year:0000}");
        b = R(b, "$y", () => $"{t.Year % 100:00}");
        b = R(b, "$WG", () => JapaneseEra.Name(t));      // 現在の元号 (改元に追従)
        b = R(b, "$WY", () => $"{JapaneseEra.Year(t):00}");
        b = R(b, "$WH", () => $"{t.Year - 1988:00}");   // 平成 (互換)
        b = R(b, "$WR", () => $"{t.Year - 2018:00}");   // 令和
        b = R(b, "$MM", () => new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" }[t.Month - 1]);
        b = R(b, "$M", () => $"{t.Month:00}");
        b = R(b, "$D", () => $"{t.Day:00}");
        b = R(b, "$ddd", () => t.DayOfWeek.ToString());
        b = R(b, "$dd", () => t.DayOfWeek.ToString()[..3]);
        b = R(b, "$d", () => "日月火水木金土"[(int)t.DayOfWeek].ToString());
        b = R(b, "$H", () => $"{t.Hour:00}");
        b = R(b, "$h", () => $"{(t.Hour > 11 ? t.Hour - 12 : t.Hour):00}");
        b = R(b, "$m", () => $"{t.Minute:00}");
        b = R(b, "$s", () => $"{t.Second:00}");
        b = R(b, "$ampm", () => t.Hour > 11 ? "午後" : "午前");
        b = R(b, "$AMPM", () => t.Hour > 11 ? "PM" : "AM");
        b = R(b, "$SEL", () => sel);
        b = R(b, "$CLIP", () => clip);

        if (b.Contains(PlugStart))
        {
            b = ExpandPlugins(b, ctx);
        }
        if (b.Contains(RelateStart))
        {
            b = RemoveTagged(b, RelateStart, RelateEnd, _host.ShellOpen);
        }

        if (b.Contains(ShellStart))
        {
            b = RemoveTagged(b, ShellStart, ShellEnd, _host.RunCommand);
        }

        return b;
    }

    /// <summary>
    /// $PLUG-IN&lt;DLL,引数&gt;$PLUG-IN をプラグインの結果で置き換える (旧 convertMacro のプラグイン部分)。
    /// 結果に含まれるマクロタグは再解釈されないよう退避する。
    /// </summary>
    private string ExpandPlugins(string b, MacroContext ctx)
    {
        int ts = b.IndexOf(PlugStart, StringComparison.Ordinal);
        int te = b.IndexOf(PlugEnd, StringComparison.Ordinal);
        if (te < ts)
        {
            return b.Remove(ts, PlugStart.Length);
        }
        var sb = new System.Text.StringBuilder();
        int pos = 0;
        while (true)
        {
            int ms = b.IndexOf(PlugStart, pos, StringComparison.Ordinal);
            if (ms < 0)
            {
                sb.Append(b, pos, b.Length - pos);
                break;
            }
            sb.Append(b, pos, ms - pos);
            int cs = ms + PlugStart.Length;
            int ce = b.IndexOf(PlugEnd, cs, StringComparison.Ordinal);
            var content = ce < 0 ? b[cs..] : b[cs..ce];
            int comma = content.IndexOf(',');
            var dll = comma >= 0 ? content[..comma] : "";
            var arg = comma >= 0 ? content[(comma + 1)..] : content;
            if (arg.Contains("@c3m"))
            {
                arg = arg.Replace("@c3mO@", "O").Replace("@c3m$@", "$");
            }
            string? result = null;
            try
            {
                result = Plugins?.Invoke(dll, arg, ctx);
            }
            catch (MacroScriptException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _host.Warn($"プラグイン {dll} の実行中にエラー: {ex.Message}");
                result = "";
            }
            if (result is null)
            {
                _host.Warn($"プラグイン「{dll}」が見つかりません。");
                result = "";
            }
            sb.Append(result.Replace(MacroStart, Esc1).Replace(MacroEnd, Esc2).Replace(PlugStart, Esc3).Replace(PlugEnd, Esc4));
            pos = ce < 0 ? b.Length : ce + PlugEnd.Length;
        }
        return sb.ToString();
    }

    /// <summary>
    /// start...end で囲まれた部分を切り出して action を実行し、タグごと削除する。
    /// 終了タグが開始タグより前にある (または無い) 場合は開始タグのみ削除 (旧実装準拠)。
    /// </summary>
    private static string RemoveTagged(string s, string start, string end, Action<string> action)
    {
        int ts = s.IndexOf(start, StringComparison.Ordinal);
        int te = s.IndexOf(end, StringComparison.Ordinal);
        if (te < ts)
        {
            return s.Remove(ts, start.Length);
        }

        while (true)
        {
            int ms = s.IndexOf(start, StringComparison.Ordinal);
            if (ms < 0)
            {
                break;
            }

            int cs = ms + start.Length;
            int ce = s.IndexOf(end, cs, StringComparison.Ordinal);
            var content = ce < 0 ? s[cs..] : s[cs..ce];
            action(content);
            int removeEnd = ce < 0 ? s.Length : ce + end.Length;
            s = s.Remove(ms, removeEnd - ms);
        }
        return s;
    }

    private string ExpandCSharp(string s, MacroContext ctx)
    {
        var sb = new System.Text.StringBuilder();
        int pos = 0;
        while (true)
        {
            int st = s.IndexOf(CsStart, pos, StringComparison.Ordinal);
            if (st < 0) { sb.Append(s, pos, s.Length - pos); break; }
            sb.Append(s, pos, st - pos);
            int cs = st + CsStart.Length;
            int en = s.IndexOf(CsEnd, cs, StringComparison.Ordinal);
            var code = en < 0 ? s[cs..] : s[cs..en];
            if (CSharpRunner is null)
            {
                _host.Warn("C# マクロ実行環境が初期化されていません。");
            }
            else
            {
                sb.Append(CSharpRunner.Run(code, ctx));
            }

            pos = en < 0 ? s.Length : en + CsEnd.Length;
        }
        return sb.ToString();
    }

    /// <summary>
    /// 貼り付け文字列をキーマクロ (&lt;charuMACRO_KEY&gt;) で分割 (旧 execData)。
    /// </summary>
    public static List<PasteSegment> SplitKeyMacros(string text)
    {
        text = text.Replace("<charu2MACRO_KEY>", KeyStart).Replace("</charu2MACRO_KEY>", KeyEnd);
        var list = new List<PasteSegment>();
        int pos = 0;
        while (true)
        {
            int st = text.IndexOf(KeyStart, pos, StringComparison.Ordinal);
            if (st < 0)
            {
                if (pos < text.Length)
                {
                    list.Add(new PasteSegment(text[pos..], null));
                }

                break;
            }
            var cut = text[pos..st];
            int en = text.IndexOf(KeyEnd, st, StringComparison.Ordinal);
            string? key = null;
            if (en > st)
            {
                key = text[(st + KeyStart.Length)..en];
                pos = en + KeyEnd.Length;
            }
            else
            {
                pos = st + KeyStart.Length;
            }

            if (cut.Length > 0 || !string.IsNullOrEmpty(key))
            {
                list.Add(new PasteSegment(cut, string.IsNullOrEmpty(key) ? null : key));
            }
        }
        return list;
    }
}
