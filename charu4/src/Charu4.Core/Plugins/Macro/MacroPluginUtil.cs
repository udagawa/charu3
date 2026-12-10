using System.Text;
using Charu4.Core.Settings;

namespace Charu4.Core.Plugins.Macro;

/// <summary>旧ネイティブプラグイン移植用の共通処理。</summary>
internal static class MacroPluginUtil
{
    static MacroPluginUtil() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    /// <summary>旧 Charu3 の ANSI コードページ (CP_ACP = 932)。変換できない文字は '?'。</summary>
    public static Encoding Ansi { get; } = GetEncoding(932);

    public static Encoding GetEncoding(int codePage)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    public static Encoding GetEncoding(string name)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(name, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    /// <summary>
    /// バイト列を文字列にする (UTF-8 として正しければ UTF-8、そうでなければ cp932)。
    /// </summary>
    public static string DecodeAuto(byte[] bytes) => TextDecoder.DecodeAuto(bytes);

    /// <summary>
    /// テキストをバイト列にする。cp932 で表せる文字だけなら cp932 (旧版と同じ)、表せない文字を含むなら UTF-8。
    /// </summary>
    public static byte[] EncodeLegacy(string text)
    {
        var bytes = Ansi.GetBytes(text);
        return Ansi.GetString(bytes) == text ? bytes : Encoding.UTF8.GetBytes(text);
    }

    /// <summary>旧版 (cp932) での 1 文字のバイト幅。ASCII と半角カナは 1、それ以外は 2。</summary>
    public static int AnsiWidth(char c) => c < 0x80 || (c >= '｡' && c <= 'ﾟ') ? 1 : 2;

    /// <summary>
    /// プラグインが参照するファイルを探す。<c>.\plugin\rep.dic</c> のような旧形式のパスも受け付ける。
    /// </summary>
    public static string? FindDataFile(PluginContext context, string path)
    {
        var p = path.Trim().Trim('"');
        if (p.Length == 0)
        {
            return null;
        }

        var normalized = p.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        var dotPrefix = "." + Path.DirectorySeparatorChar;
        while (normalized.StartsWith(dotPrefix, StringComparison.Ordinal))
        {
            normalized = normalized[dotPrefix.Length..];
        }

        // Windows のドライブ指定パスは Linux では絶対パスとみなされないので、元の文字列でも試す
        foreach (var cand in new[] { p, normalized, Path.GetFileName(normalized) })
        {
            if (cand.Length == 0)
            {
                continue;
            }

            var found = context.FindFile(cand);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }

    /// <summary>テキストファイルを読み込む (UTF-8 優先、不正なら cp932)。</summary>
    public static string ReadText(string path) => DecodeAuto(File.ReadAllBytes(path));

    /// <summary>
    /// C の <c>sscanf("%d", ...)</c> と同じく先頭の整数を読む (先頭空白・符号可)。読めなければ false。
    /// </summary>
    public static bool TryParseLeadingInt(string s, out int value)
    {
        value = 0;
        var i = 0;
        while (i < s.Length && char.IsWhiteSpace(s[i]))
        {
            i++;
        }

        var neg = false;
        if (i < s.Length && (s[i] == '+' || s[i] == '-'))
        {
            neg = s[i] == '-';
            i++;
        }

        var start = i;
        long v = 0;
        while (i < s.Length && s[i] >= '0' && s[i] <= '9')
        {
            v = Math.Min(v * 10 + (s[i] - '0'), (long)int.MaxValue + 1);
            i++;
        }

        if (i == start)
        {
            return false;
        }

        v = neg ? -v : v;
        value = (int)Math.Clamp(v, int.MinValue, int.MaxValue);
        return true;
    }

    /// <summary>fgets 相当: 行末の '\n' を含めて行に分割する (最終行は '\n' なしの場合あり)。</summary>
    public static List<string> SplitLinesKeepLf(string text)
    {
        var lines = new List<string>();
        var start = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                lines.Add(text.Substring(start, i - start + 1));
                start = i + 1;
            }
        }
        if (start < text.Length)
        {
            lines.Add(text[start..]);
        }
        return lines;
    }
}
