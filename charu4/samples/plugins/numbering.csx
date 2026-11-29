// 行番号付け: $PLUG-IN<numbering,書式,$SEL>$PLUG-IN
//   「書式,テキスト」で指定し、テキストの各行に番号を付ける。書式の {0} が番号 (空なら "{0}. ")。書式にカンマは使えない。
//   例: $PLUG-IN<numbering,({0}) ,$SEL>$PLUG-IN → 選択文字列の各行に (1) (2) …
//   文字列の配列を返すと改行 (CRLF) で連結される。
var comma = Arg.IndexOf(',');
var format = comma > 0 ? Arg[..comma] : "{0}. ";
var text = comma >= 0 ? Arg[(comma + 1)..] : Arg;
var lines = text.Replace("\r\n", "\n").Split('\n');
if (lines.Length > 0 && lines[^1] == "")
{
    lines = lines[..^1];
}
return lines.Select((l, i) => string.Format(format, i + 1) + l).ToArray();
