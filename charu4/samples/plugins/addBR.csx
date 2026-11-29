// 改行の前に <br> を付ける (Charu3 の addBR.dll と同じ): $PLUG-IN<addBR,$SEL>$PLUG-IN
//   CR があれば CR の前、なければ LF の前に付ける。
var text = Arg.Replace("\r", "<br>\r");
if (!text.Contains('\r'))
{
    text = text.Replace("\n", "<br>\n");
}
return text;
