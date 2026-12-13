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
        "rep.dic は本体に内蔵 (同じ名前のファイルを置けばそちらを使います)。\n" +
        "例: $PLUG-IN<.\\plugin\\repDic.dll,rep.dic,$SEL>$PLUG-IN → 全角英数記号を半角に (付属の rep.dic)";

    /// <summary>内蔵の辞書のファイル名。</summary>
    public const string BundledName = "rep.dic";

    /// <summary>内蔵の rep.dic (全角英数記号 → 半角) の内容。</summary>
    public static string BundledDictionary()
    {
        using var s = typeof(RepDicPlugin).Assembly.GetManifestResourceStream(BundledName)
            ?? throw new InvalidOperationException("内蔵の rep.dic がありません");
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return MacroPluginUtil.DecodeAuto(ms.ToArray());
    }

    public string Invoke(string argument, PluginContext context)
    {
        var comma = argument.IndexOf(',');
        if (comma < 0 || comma >= 256)
        {
            return "";
        }

        var fileName = argument[..comma];
        var text = argument[(comma + 1)..];
        string content;
        var path = MacroPluginUtil.FindDataFile(context, fileName);
        if (path != null)
        {
            content = MacroPluginUtil.ReadText(path);
        }
        else if (IsBundledName(fileName))
        {
            content = BundledDictionary();
        }
        else
        {
            context.Host.Warn($"repDic: 辞書ファイルが見つかりません: {fileName}");
            return "";
        }

        foreach (var (src, dst) in ParseDictionary(content))
        {
            text = text.Replace(src, dst, StringComparison.Ordinal);
        }
        return text;
    }

    /// <summary>内蔵の辞書を指す名前か (<c>rep.dic</c>、旧形式の <c>.\plugin\rep.dic</c> など。絶対パスは除く)。</summary>
    private static bool IsBundledName(string fileName)
    {
        var p = fileName.Trim().Trim('"');
        return PluginContext.IsSafeRelativePath(p)
            && string.Equals(p.Replace('\\', '/').Split('/')[^1], BundledName, StringComparison.OrdinalIgnoreCase);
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
