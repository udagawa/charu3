// 略語展開: $PLUG-IN<abbrev,テキスト>$PLUG-IN
//   同じフォルダの abbrev.tsv (略語<TAB>展開後) で単語を置き換える。
//   ScriptDir はこの .csx があるフォルダ。辞書などのファイルはここに置く。
var dic = File.ReadLines(Path.Combine(ScriptDir, "abbrev.tsv"), Encoding.UTF8)
    .Where(l => l.Length > 0 && !l.StartsWith('#'))
    .Select(l => l.Split('\t', 2))
    .Where(p => p.Length == 2)
    .ToDictionary(p => p[0], p => p[1], StringComparer.OrdinalIgnoreCase);

var text = Arg.Length > 0 ? Arg : Sel;
return Regex.Replace(text, @"\b\w+\b", m => dic.TryGetValue(m.Value, out var v) ? v : m.Value);
