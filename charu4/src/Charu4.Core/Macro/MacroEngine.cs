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

    /// <summary>
    /// 選択文字列・クリップボード・プラグインや C# の結果に含まれるタグ ($SHELL&lt; &lt;charuCS&gt; &lt;charuMACRO_KEY&gt; など) を
    /// 実行しないよう、"$" と "&lt;charu" の後ろに挟む印。貼り付け直前に取り除く。
    /// 文字として使われないコード (Unicode の非文字) にする。私用領域は外字 (U+E000 から) やアイコンのフォントが使うので使わない。
    /// </summary>
    const char Mark = '\uFDD0';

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
        return Unmark(ExpandMarked(data, ctx, macroName));
    }

    /// <summary>
    /// 貼り付け用の展開。結果は <see cref="SplitKeyMacros"/> で分割する (印はそこで取り除く)。
    /// 選択文字列などから来たキーマクロは分割されない。macroName が "no" ならキーマクロも分割しない。
    /// </summary>
    public string ExpandMarked(string data, MacroContext ctx, string? macroName = null)
    {
        if (string.Equals(macroName, "no", StringComparison.OrdinalIgnoreCase))
        {
            return Protect(data);
        }
        var sel = Protect(ctx.Selection);
        var clip = Protect(ctx.Clipboard);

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
        b = R(b, "$MM", () => new[] { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" }[t.Month - 1]);
        b = R(b, "$M", () => $"{t.Month:00}");
        b = R(b, "$D", () => $"{t.Day:00}");
        b = R(b, "$ddd", () => t.DayOfWeek.ToString());
        b = R(b, "$dd", () => t.DayOfWeek.ToString()[..3]);
        b = R(b, "$d", () => "日月火水木金土"[(int)t.DayOfWeek].ToString());
        b = R(b, "$H", () => $"{t.Hour:00}");
        b = R(b, "$h", () => $"{(t.Hour % 12 == 0 ? 12 : t.Hour % 12):00}");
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
            arg = Unmark(arg);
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
                _host.Warn($"プラグイン {dll} の実行中にエラーが発生しました。\n{ex.Message}");
                result = "";
            }
            if (result is null)
            {
                _host.Warn($"プラグイン「{dll}」が見つかりません。");
                result = "";
            }
            sb.Append(Protect(result));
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
            action(Unmark(content));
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
                sb.Append(Protect(CSharpRunner.Run(Unmark(code), ctx)));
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
        return SplitMarked(text).Select(g => new PasteSegment(Unmark(g.Text), g.KeyMacro is null ? null : Unmark(g.KeyMacro))).ToList();
    }

    /// <summary>
    /// 展開した結果に、貼り付ける文字か送るキー (キーマクロ・BeforKey・AfterKey) があるか。
    /// $SHELL や $RELATE だけの項目は false。
    /// </summary>
    public static bool HasOutput(string text, DataItem? item)
    {
        return SplitKeyMacros(text).Count > 0
            || DataTree.GetInheritedOption(item, DataOptions.BeforeKey) is { Length: > 0 }
            || DataTree.GetInheritedOption(item, DataOptions.AfterKey) is { Length: > 0 };
    }

    /// <summary>マクロとして解釈されないよう印を挟む。</summary>
    public static string Protect(string s)
    {
        if (s.Length == 0)
        {
            return s;
        }
        return s.Replace("$", "$" + Mark).Replace("<charu", "<charu" + Mark).Replace("</charu", "</charu" + Mark);
    }

    /// <summary>印を取り除く。</summary>
    public static string Unmark(string s)
    {
        return s.IndexOf(Mark) < 0 ? s : s.Replace(Mark.ToString(), "");
    }

    private static List<PasteSegment> SplitMarked(string text)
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
