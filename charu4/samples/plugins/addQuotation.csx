// 各行の先頭に引用符を付ける (Charu3 の addQuotation.dll と同じ): $PLUG-IN<addQuotation,> ,$SEL>$PLUG-IN
//   「引用符,テキスト」で指定する。カンマが無ければ空にする。
var comma = Arg.IndexOf(',');
if (comma < 0)
{
    return "";
}
var quote = Arg[..comma];
return (quote + Arg[(comma + 1)..]).Replace("\n", "\n" + quote);
