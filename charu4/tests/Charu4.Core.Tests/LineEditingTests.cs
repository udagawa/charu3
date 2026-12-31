using Charu4.Core;

namespace Charu4.Core.Tests;

/// <summary>行の削除・移動 (EDIT-19 / EDIT-20)。選択は [ ]、カーソルは | で書く。</summary>
public class LineEditingTests
{
    [Theory]
    // カーソル行だけ。桁は次の行に引き継ぐ (短ければ行末)
    [InlineData("aaa\r\nb|bb\r\nccc", "aaa\r\nc|cc")]
    [InlineData("aaa|\r\nb\r\nc", "b|\r\nc")]
    [InlineData("|aaa\r\nbbb", "|bbb")]
    // 最終行 (末尾に改行なし) は前の改行ごと消え、前の行へ
    [InlineData("aaa\r\nbb|b", "aa|a")]
    [InlineData("a\r\nbbb|", "a|")]
    // 末尾の改行のあとの空行
    [InlineData("aaa\r\n|", "|aaa")]
    [InlineData("aaa\r\nb|bb\r\n", "aaa\r\n|")]
    // 1 行だけ・空行
    [InlineData("a|bc", "|")]
    [InlineData("abc|\r\n", "|")]
    [InlineData("a\r\n|\r\nb", "a\r\n|b")]
    // 選択: かかる全行
    [InlineData("a\r\nb[bb\r\ncc]c\r\nddd", "a\r\ndd|d")]
    [InlineData("a[a\r\nb]b", "|")]
    [InlineData("a\r\nb[b\r\nc]c", "a|")]
    // 選択の終わりが行頭なら、その行は残す
    [InlineData("a\r\n[bb\r\n]cc", "a\r\n|cc")]
    [InlineData("a\r\n[bb\r\n]", "a\r\n|")]
    // 1 行の中の選択
    [InlineData("aaa\r\nb[b]b\r\nccc", "aaa\r\ncc|c")]
    // ほかの改行コード
    [InlineData("a\nb|\nc", "a\nc|")]
    [InlineData("a\rb|\rc", "a\rc|")]
    [InlineData("a\nb|", "a|")]
    public void Delete(string before, string after)
    {
        Check(LineEditing.Delete, before, after);
    }

    [Theory]
    [InlineData("aaa\r\nb|bb\r\nccc", "b|bb\r\naaa\r\nccc")]
    // 最終行 (末尾に改行なし) を上げても、末尾の改行は増えない
    [InlineData("aaa\r\nbb|b", "bb|b\r\naaa")]
    [InlineData("aaa\r\nbbb|\r\n", "bbb|\r\naaa\r\n")]
    [InlineData("aaa\r\n|", "|\r\naaa")]
    [InlineData("a\r\nb[b\r\nc]c\r\nd", "b[b\r\nc]c\r\na\r\nd")]
    [InlineData("a\r\nb[b\r\nc]c", "b[b\r\nc]c\r\na")]
    [InlineData("a\r\n[bb\r\n]cc", "[bb\r\n]a\r\ncc")]
    [InlineData("a\nb|", "b|\na")]
    [InlineData("a\rb|\rc", "b|\ra\rc")]
    public void MoveUp(string before, string after)
    {
        Check(LineEditing.MoveUp, before, after);
    }

    [Theory]
    [InlineData("a|aa\r\nbbb\r\nccc", "bbb\r\na|aa\r\nccc")]
    // 最終行 (末尾に改行なし) と入れ替えても、末尾の改行は増えない
    [InlineData("aaa\r\nb|bb\r\nccc", "aaa\r\nccc\r\nb|bb")]
    [InlineData("a|\r\nb\r\n", "b\r\na|\r\n")]
    [InlineData("a|\r\n", "\r\na|")]
    [InlineData("a[a\r\nb]b\r\nc\r\nd", "c\r\na[a\r\nb]b\r\nd")]
    [InlineData("a[a\r\nb]b\r\nc", "c\r\na[a\r\nb]b")]
    [InlineData("[aa\r\n]bb\r\ncc", "bb\r\n[aa\r\n]cc")]
    // 選択に含めた改行は最終行ではなくなるので、行末までの選択になる
    [InlineData("[aa\r\n]bb", "bb\r\n[aa]")]
    [InlineData("a|\nb", "b\na|")]
    [InlineData("a|\rb\rc", "b\ra|\rc")]
    public void MoveDown(string before, string after)
    {
        Check(LineEditing.MoveDown, before, after);
    }

    [Theory]
    [InlineData("|")]
    [InlineData("a|")]
    [InlineData("a|a\r\nbb")]
    [InlineData("a[a\r\nb]b\r\nc")]
    public void MoveUp_FirstLine_DoesNothing(string text)
    {
        var (t, start, length) = Parse(text);
        Assert.Null(LineEditing.MoveUp(t, start, length));
    }

    [Theory]
    [InlineData("|")]
    [InlineData("a|")]
    [InlineData("aa\r\nb|b")]
    [InlineData("aa\r\n|")]
    [InlineData("a\r\nb[b\r\nc]c")]
    public void MoveDown_LastLine_DoesNothing(string text)
    {
        var (t, start, length) = Parse(text);
        Assert.Null(LineEditing.MoveDown(t, start, length));
    }

    [Fact]
    public void Delete_Empty_DoesNothing()
    {
        Assert.Null(LineEditing.Delete("", 0, 0));
    }

    private static void Check(Func<string, int, int, LineEdit?> edit, string before, string after)
    {
        var (text, start, length) = Parse(before);
        var r = Assert.NotNull(edit(text, start, length));
        var result = text.Remove(r.Start, r.Length).Insert(r.Start, r.Replacement);
        Assert.Equal(Parse(after), (result, r.SelectionStart, r.SelectionLength));
    }

    private static (string Text, int Start, int Length) Parse(string s)
    {
        int caret = s.IndexOf('|');
        if (caret >= 0)
        {
            return (s.Remove(caret, 1), caret, 0);
        }
        int start = s.IndexOf('['), end = s.IndexOf(']') - 1;
        return (s.Replace("[", "").Replace("]", ""), start, end - start);
    }
}
