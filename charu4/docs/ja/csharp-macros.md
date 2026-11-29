# C# マクロ

定型文の中に `<charuCS>` 〜 `</charuCS>` で C# のコードを書くと、貼り付けるときにその場で実行し、
**結果 (最後の式の値、または `return` した値)** で置き換えます。
ちょっとした文字列加工を自由に書けます。自作の DLL プラグインも [C# プラグイン](#c-プラグイン-csx) として書き直せます。

## 例

日付 (書式を自由に):

```
<charuCS>DateTime.Now.ToString("yyyy-MM-dd HH:mm")</charuCS>
```

選択文字列を大文字に:

```
<charuCS>Sel.ToUpper()</charuCS>
```

選択した行に番号を振る:

```
<charuCS>string.Join("\r\n", Sel.Split("\r\n").Select((l, i) => $"{i + 1}. {l}"))</charuCS>
```

複数行の処理 (`return` で結果を返す):

```
<charuCS>
var lines = Clip.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
var total = lines.Sum(l => decimal.Parse(l));
return $"合計: {total:N0}";
</charuCS>
```

キー操作と組み合わせる:

```
<charuCS>Keys.Send("ctrl,a"); return Sel.Trim();</charuCS>
```

## 使える変数・関数

| 名前 | 型 | 内容 |
|---|---|---|
| `Arg` | string | C# プラグインの引数 (`<charuCS>` では空) |
| `ScriptDir` | string | C# プラグインの `.csx` があるフォルダ (`<charuCS>` では空) |
| `Sel` | string | 貼り付け先で選択されていた文字列 |
| `Clip` | string | 実行前のクリップボードの内容 |
| `Title` | string | この項目のタイトル |
| `Data` | string | この項目の本文 (展開前) |
| `WindowTitle` | string | 貼り付け先ウィンドウのタイトル |
| `Now` | DateTime | 実行時刻 |
| `Cancel` | CancellationToken | 中止 (Esc) やタイムアウトで取り消される。外部プロセスや通信を待つときに渡す |
| `Keys.Send("キー;回数;待ち")` | | キーを送る ([キーマクロ](macros.md#キーマクロ) と同じ書式) |
| `Shell("コマンド")` | | プログラムを起動 |
| `Open("ファイルや URL")` | | 関連付けで開く |

既定で `System` `System.IO` `System.Linq` `System.Text` `System.Text.RegularExpressions`
`System.Collections.Generic` `System.Net.Http` `System.Globalization` `System.Threading.Tasks` が使えます。

## C# プラグイン (.csx)

C# のコードを `plugins\<名前>.csx` に保存すると、`$PLUG-IN<名前,引数>$PLUG-IN` で呼び出せます (引数は `Arg`)。
作り方・サンプル・アプリなしで試すツールは [プラグインの作り方](plugins.md) を参照してください。

## 動作の詳細

- `<charuMACRO>` の展開が終わった後に実行されます。C# の結果はそれ以上展開されません (結果に含まれる `<charuMACRO_KEY>` や `$SHELL<...>` なども実行せず、そのまま文字として貼り付けます)
- 戻り値が `null` なら空文字、文字列の配列なら改行で連結されます
- 同じコードは 2 回目以降コンパイル済みのものを使うので高速です (初回は 1 秒程度かかることがあります)
- 5 秒以内に終わらないとタイムアウトし、貼り付けを中止します。時間のかかる処理は、コードの中に `// charu4: timeout=秒` と書くと最長 10 分まで延ばせます
- C# マクロ・`$SHELL`・プラグインを含む項目は別スレッドで実行するので、実行中も Charu4 は操作できます。
  0.5 秒以上かかるとトレイアイコンが実行中の表示になり、**Esc** またはトレイアイコンのクリック → **実行中のマクロを中止** で中止できます
- 実行中に別のウィンドウに切り替えると、誤って貼り付けないよう貼り付けを中止します (入力プラグインのダイアログは除く)
- コンパイルエラー・実行時エラーはトレイの通知で表示し、貼り付けを中止します
- 編集ダイアログの **C# 検証** ボタンで、保存前にコンパイルエラーを確認できます

!!! warning "セキュリティ"
    C# マクロは Charu4 と同じ権限で任意のコードを実行します (`$SHELL` と同様)。
    他人から受け取ったデータを取り込むときは、中身を確認してから使ってください ([セキュリティとプライバシー](security.md))。
