// 日付の計算: $PLUG-IN<dateadd,日数[,書式]>$PLUG-IN
//   例: $PLUG-IN<dateadd,7>$PLUG-IN            → 1 週間後 (yyyy/MM/dd)
//       $PLUG-IN<dateadd,-1,M月d日(ddd)>$PLUG-IN → 昨日
//   Now はマクロの実行時刻 (テストで固定できるよう DateTime.Now ではなく Now を使う)。
var a = Arg.Split(',', 2);
if (!int.TryParse(a[0].Trim(), out var days))
{
    throw new ArgumentException("dateadd: 1 つ目の引数は日数です");
}
var format = a.Length > 1 && a[1].Length > 0 ? a[1] : "yyyy/MM/dd";
return Now.AddDays(days).ToString(format, CultureInfo.GetCultureInfo("ja-JP"));
