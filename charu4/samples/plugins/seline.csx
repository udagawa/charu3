// 指定した行を取り出す (Charu3 の seline.dll / sline.dll と同じ): $PLUG-IN<seline,2,$SEL>$PLUG-IN
//   「行番号,テキスト」で指定する (1 始まり。1 以下なら 1 行目、行数を超えたら空)。
//   sline として呼んでいるデータでは、このファイルを sline.csx という名前でコピーする。
var a = Arg.Split(',', 2);
if (a.Length < 2 || !int.TryParse(a[0].Trim(), out var n))
{
    return "";
}
var lines = a[1].Split('\n');
var i = Math.Max(n, 1) - 1;
return i < lines.Length ? lines[i].Replace("\r", "") : "";
