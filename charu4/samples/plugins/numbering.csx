// 行番号付け: $PLUG-IN<numbering,書式>$PLUG-IN
//   選択文字列の各行に番号を付ける。書式の {0} が番号 (省略時 "{0}. ")。
//   例: $PLUG-IN<numbering,({0}) >$PLUG-IN
//   文字列の配列を返すと改行 (CRLF) で連結される。
var format = Arg.Length > 0 ? Arg : "{0}. ";
var lines = Sel.Replace("\r\n", "\n").Split('\n');
if (lines.Length > 0 && lines[^1] == "")
{
    lines = lines[..^1];
}
return lines.Select((l, i) => string.Format(format, i + 1) + l).ToArray();
