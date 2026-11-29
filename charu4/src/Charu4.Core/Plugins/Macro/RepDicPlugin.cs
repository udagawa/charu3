namespace Charu4.Core.Plugins.Macro;

/// <summary>旧 repDic.dll: 辞書ファイルに従って文字列を置換する。</summary>
public sealed class RepDicPlugin : IMacroPlugin
{
    public string Name => "辞書置換";

    public IReadOnlyList<string> DllNames { get; } = new[] { "repDic" };

    public string Description =>
        "「辞書ファイル,テキスト」の形式で指定し、辞書ファイルに従ってテキストを置換します。\n" +
        "辞書ファイルは 1 行に「置換前<TAB>置換後」を書きます (上の行から順に適用。\\n=改行, \\t=タブ, \\\\=\\)。" +
        "UTF-8 / Shift_JIS どちらでも読めます。ファイルは設定フォルダ・exe フォルダ (およびその plugin フォルダ) から探します。\n" +
        "例: $PLUG-IN<.\\plugin\\repDic.dll,rep.dic,$SEL>$PLUG-IN → 全角英数記号を半角に (付属の rep.dic)";

    public string Invoke(string argument, PluginContext context)
    {
        var comma = argument.IndexOf(',');
        if (comma < 0 || comma >= 256)
        {
            return "";
        }

        var fileName = argument[..comma];
        var text = argument[(comma + 1)..];
        var path = MacroPluginUtil.FindDataFile(context, fileName);
        if (path == null)
        {
            context.Host.Warn($"repDic: 辞書ファイルが見つかりません: {fileName}");
            return "";
        }

        foreach (var (src, dst) in ParseDictionary(MacroPluginUtil.ReadText(path)))
        {
            text = text.Replace(src, dst, StringComparison.Ordinal);
        }
        return text;
    }

    /// <summary>辞書の解析 (旧版と同じく、タブの左右がどちらも空でない行だけを採用)。</summary>
    public static List<(string Src, string Dst)> ParseDictionary(string content)
    {
        var list = new List<(string, string)>();
        foreach (var raw in MacroPluginUtil.SplitLinesKeepLf(content.Replace("\r\n", "\n", StringComparison.Ordinal)))
        {
            var tab = raw.IndexOf('\t');
            if (tab <= 0)
            {
                continue;
            }

            var left = raw[..tab];
            var right = raw[(tab + 1)..];
            if (right.Length == 0)
            {
                continue;
            }

            var src = Unescape(left);
            var dst = Unescape(right.Replace("\n", "", StringComparison.Ordinal));
            if (src.Length == 0)
            {
                continue;
            }
            list.Add((src, dst));
        }
        return list;
    }

    private static string Unescape(string s)
    {
        return s.Replace("\\n", "\n", StringComparison.Ordinal)
            .Replace("\\t", "\t", StringComparison.Ordinal)
            .Replace("\\\\", "\\", StringComparison.Ordinal);
    }
}
