using System.Globalization;

namespace Charu4.Core.Plugins.Macro;

/// <summary>旧 postMsg.dll: 貼り付け先ウィンドウにウィンドウメッセージを送る。</summary>
public sealed class PostMsgPlugin : IMacroPlugin
{
    public string Name => "メッセージ送信";

    public IReadOnlyList<string> DllNames { get; } = new[] { "postMsg" };

    public string Description =>
        "「方式,送信先,メッセージ,wParam,lParam」の形式で指定し、貼り付け先ウィンドウにメッセージを送ります。結果は空文字列です。\n" +
        "方式: s=SendMessage, p=PostMessage。送信先: c=フォーカスのあるコントロール, それ以外=アクティブウィンドウ。" +
        "メッセージ・wParam・lParam は 16 進数で指定します。\n" +
        "例: $PLUG-IN<.\\plugin\\postMsg.dll,p,a,10,0,0>$PLUG-IN → アクティブウィンドウに WM_CLOSE(0x10) を PostMessage";

    public string Invoke(string argument, PluginContext context)
    {
        if (TryParse(argument, out var post, out var toFocus, out var msg, out var wParam, out var lParam))
        {
            if (post.HasValue)
            {
                context.Host.SendMessageToTarget(post.Value, toFocus, msg, (nuint)wParam, (nint)(int)lParam);
            }
        }
        return "";
    }

    /// <summary>
    /// <c>sscanf("%c,%c,%x,%x,%x")</c> 相当の解析。post は 's' なら false、'p' なら true、それ以外は null (送らない)。
    /// </summary>
    internal static bool TryParse(string s, out bool? post, out bool toFocus, out uint msg, out uint wParam, out uint lParam)
    {
        post = null;
        toFocus = false;
        msg = wParam = lParam = 0;
        if (s.Length < 4 || s[1] != ',' || s[3] != ',')
        {
            return false;
        }

        var pos = 4;
        if (!TryHex(s, ref pos, out msg) || !Expect(s, ref pos) ||
            !TryHex(s, ref pos, out wParam) || !Expect(s, ref pos) ||
            !TryHex(s, ref pos, out lParam))
        {
            return false;
        }

        post = s[0] switch
        {
            's' => false,
            'p' => true,
            _ => null,
        };
        toFocus = s[2] == 'c';
        return true;
    }

    private static bool Expect(string s, ref int pos)
    {
        if (pos < s.Length && s[pos] == ',')
        {
            pos++;
            return true;
        }
        return false;
    }

    private static bool TryHex(string s, ref int pos, out uint value)
    {
        value = 0;
        while (pos < s.Length && char.IsWhiteSpace(s[pos]))
        {
            pos++;
        }

        var neg = false;
        if (pos < s.Length && (s[pos] == '+' || s[pos] == '-'))
        {
            neg = s[pos] == '-';
            pos++;
        }

        if (pos + 1 < s.Length && s[pos] == '0' && (s[pos + 1] == 'x' || s[pos + 1] == 'X') &&
            pos + 2 < s.Length && Uri.IsHexDigit(s[pos + 2]))
        {
            pos += 2;
        }

        var start = pos;
        ulong v = 0;
        while (pos < s.Length && Uri.IsHexDigit(s[pos]))
        {
            v = (v << 4) | (uint)int.Parse(s.AsSpan(pos, 1), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            v &= 0xFFFFFFFFUL;
            pos++;
        }

        if (pos == start)
        {
            return false;
        }

        value = neg ? (uint)(-(long)v) : (uint)v;
        return true;
    }
}
