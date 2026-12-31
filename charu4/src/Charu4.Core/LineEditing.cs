namespace Charu4.Core;

/// <summary>本文の [Start, Start+Length) を Replacement に置き換え、そのあと選択を [SelectionStart, +SelectionLength) にする。</summary>
public readonly record struct LineEdit(int Start, int Length, string Replacement, int SelectionStart, int SelectionLength);

/// <summary>
/// テキスト欄の行操作 (行の削除・上下への移動)。対象は選択にかかる全行 (選択なしならカーソル行)。
/// 複数行を選択していて終わりが行頭にあるときは、その行を含めない (VS Code と同じ)。
/// 改行は \r\n・\n・\r のどれでもよく、元のまま残す。何もすることがなければ null を返す。
/// </summary>
public static class LineEditing
{
    /// <summary>行を削除する。カーソルは次の行 (なければ前の行) の同じ桁に置く。</summary>
    public static LineEdit? Delete(string text, int selectionStart, int selectionLength)
    {
        if (text.Length == 0)
        {
            return null;
        }
        var (start, end) = Block(text, selectionStart, selectionLength);
        int caret = selectionStart + selectionLength;
        int column = caret - LineStart(text, caret);
        int from = start;
        int caretLine = start;
        if (end == text.Length && BreakLength(text, start, end) == 0 && start > 0)
        {
            // 改行で終わらない最終行は、前の行の改行ごと消す
            from = ContentEnd(text, LineStart(text, start - 1));
            caretLine = LineStart(text, from);
        }
        var rest = string.Concat(text.AsSpan(0, from), text.AsSpan(end));
        int newCaret = Math.Min(caretLine + column, ContentEnd(rest, caretLine));
        return new LineEdit(from, end - from, "", newCaret, 0);
    }

    /// <summary>行を 1 行上へ移動する。先頭の行なら null。</summary>
    public static LineEdit? MoveUp(string text, int selectionStart, int selectionLength)
    {
        var (start, end) = Block(text, selectionStart, selectionLength);
        if (start == 0)
        {
            return null;
        }
        int prev = LineStart(text, start - 1);
        return Swap(text, prev, start, end, selectionStart, selectionLength, blockIsSecond: true);
    }

    /// <summary>行を 1 行下へ移動する。最終行なら null。</summary>
    public static LineEdit? MoveDown(string text, int selectionStart, int selectionLength)
    {
        var (start, end) = Block(text, selectionStart, selectionLength);
        if (BreakLength(text, start, end) == 0)
        {
            return null;
        }
        return Swap(text, start, end, LineEnd(text, end), selectionStart, selectionLength, blockIsSecond: false);
    }

    /// <summary>隣り合う [a, b) と [b, c) を入れ替える。後ろが改行で終わらないときは、間の改行を付け替える。</summary>
    private static LineEdit Swap(string text, int a, int b, int c, int selectionStart, int selectionLength, bool blockIsSecond)
    {
        var first = text[a..b];
        var second = text[b..c];
        if (BreakLength(text, b, c) == 0)
        {
            int breakLength = BreakLength(text, a, b);
            second += first[^breakLength..];
            first = first[..^breakLength];
        }
        int newStart = selectionStart + (blockIsSecond ? a - b : second.Length);
        // 選択の終わりが次の行の行頭にあると、最終行へ移ったときに本文の長さを超える
        int newEnd = Math.Min(newStart + selectionLength, text.Length);
        return new LineEdit(a, c - a, second + first, newStart, newEnd - newStart);
    }

    /// <summary>選択にかかる行の範囲 (最後の行の改行を含む)。</summary>
    private static (int Start, int End) Block(string text, int selectionStart, int selectionLength)
    {
        int start = LineStart(text, selectionStart);
        int selectionEnd = selectionStart + selectionLength;
        int end = selectionLength > 0 && LineStart(text, selectionEnd) == selectionEnd
            ? selectionEnd
            : LineEnd(text, selectionEnd);
        return (start, end);
    }

    private static int LineStart(string text, int pos)
    {
        // \r\n の間は行の区切りではない
        while (pos > 0 && !(text[pos - 1] == '\n' || (text[pos - 1] == '\r' && (pos == text.Length || text[pos] != '\n'))))
        {
            pos--;
        }
        return pos;
    }

    /// <summary>行の中身の終わり (改行の前)。</summary>
    private static int ContentEnd(string text, int pos)
    {
        int i = text.AsSpan(pos).IndexOfAny('\r', '\n');
        return i < 0 ? text.Length : pos + i;
    }

    /// <summary>行の終わり (改行の後)。</summary>
    private static int LineEnd(string text, int pos)
    {
        int i = ContentEnd(text, pos);
        if (i == text.Length)
        {
            return i;
        }
        return text[i] == '\r' && i + 1 < text.Length && text[i + 1] == '\n' ? i + 2 : i + 1;
    }

    /// <summary>[start, end) の末尾の改行の長さ (なければ 0)。</summary>
    private static int BreakLength(string text, int start, int end)
    {
        if (end == start || text[end - 1] is not ('\r' or '\n'))
        {
            return 0;
        }
        return text[end - 1] == '\n' && end - 2 >= start && text[end - 2] == '\r' ? 2 : 1;
    }
}
