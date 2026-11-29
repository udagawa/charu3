// 囲み: $PLUG-IN<surround,前,後,テキスト>$PLUG-IN
//   例: $PLUG-IN<surround,【,】,$SEL>$PLUG-IN  → 【選択文字列】
// 引数はカンマで区切る。テキストにカンマが含まれても良いように Split の個数を制限する。
var a = Arg.Split(',', 3);
if (a.Length < 3)
{
    throw new ArgumentException("surround: 引数は「前,後,テキスト」です");
}
return a[0] + a[2] + a[1];
