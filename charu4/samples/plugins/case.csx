// 大文字小文字・命名規則の変換: $PLUG-IN<case,モード,テキスト>$PLUG-IN
//   モード: upper / lower / title / snake / camel / pascal
//   テキストを省略 (「モード」だけ) すると選択文字列 (Sel) を使う。
var a = Arg.Split(',', 2);
var mode = a[0].Trim().ToLowerInvariant();
var text = a.Length > 1 ? a[1] : Sel;

// 単語に分解 (空白・_・- の区切りと、小文字→大文字の境目)
string[] Words(string s) => Regex.Split(Regex.Replace(s, "([a-z0-9])([A-Z])", "$1 $2"), @"[\s_\-]+")
    .Where(w => w.Length > 0).ToArray();
string Cap(string w) => char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant();

return mode switch
{
    "upper" => text.ToUpperInvariant(),
    "lower" => text.ToLowerInvariant(),
    "title" => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(text.ToLowerInvariant()),
    "snake" => string.Join("_", Words(text).Select(w => w.ToLowerInvariant())),
    "pascal" => string.Concat(Words(text).Select(Cap)),
    "camel" => Words(text) is { Length: > 0 } w ? w[0].ToLowerInvariant() + string.Concat(w.Skip(1).Select(Cap)) : "",
    _ => throw new ArgumentException($"case: 未知のモード「{mode}」"),
};
