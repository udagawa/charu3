# プラグインの作り方

Charu4 のプラグインは C# のスクリプトファイル (`.csx`) です。DLL のビルドは不要で、ファイルを置くだけで
`$PLUG-IN<名前,引数>$PLUG-IN` から呼び出せます。

!!! note
    `$PLUG-IN<...>$PLUG-IN` は `<charuMACRO>` 〜 `</charuMACRO>` の中に書きます。外に書くと文字のまま貼り付けられます。
    このページの呼び出し例は、`<charuMACRO>` を省略して書いているものがあります。

## 最小のプラグイン

1. 設定フォルダ (トレイメニュー **設定フォルダを開く**) に `plugins` フォルダを作る
2. `plugins\hello.csx` を UTF-8 で作成する

    ```csharp
    "こんにちは、" + Arg + " さん"
    ```

3. 項目の本文に次のように書いて貼り付ける

    ```
    <charuMACRO>$PLUG-IN<hello,山田>$PLUG-IN</charuMACRO>
    ```

    → `こんにちは、山田 さん`

最後の式 (または `return` した値) がそのまま貼り付けられます。ファイルは実行のたびに読み直すので、
編集してすぐ試せます (内容が同じならコンパイル結果を再利用します)。

## 呼び出しの仕組み

```
$PLUG-IN<名前,引数>$PLUG-IN
         ~~~~ ~~~~
          │    └─ Arg に入る (最初のカンマより後ろ全部)
          └─ plugins\名前.csx を探す
```

- `<charuMACRO>` の中で、日付マクロ・`$SEL`・`$CLIP` を置き換えた **後** に呼ばれます。
  なので `<charuMACRO>$PLUG-IN<hello,$SEL>$PLUG-IN</charuMACRO>` のように選択文字列を引数に渡せます
- 結果に含まれる `<charuMACRO>` `<charuCS>` `<charuMACRO_KEY>` `$SHELL<...>` などはマクロとして扱わず、そのまま文字として貼り付けます
- 名前の大文字小文字は区別しません。`$PLUG-IN<.\plugin\hello.dll,...>` のようにパスや `.dll` が付いていても `hello` として扱います
  (Charu3 の自作 DLL プラグインを置き換えるときに便利です)
- 同じ名前の [組み込みプラグイン](macros.md#プラグイン) より `.csx` が優先されます

### `.csx` を探す場所

1. 設定フォルダ (`Charu4.toml` のあるフォルダ) の `plugins\`
2. `%APPDATA%\Charu4\plugins\`
3. `Charu4.exe` のフォルダの `plugins\`

## 使える変数・関数

| 名前 | 型 | 内容 |
|---|---|---|
| `Arg` | string | 引数 (`$PLUG-IN<名前,引数>` の「引数」) |
| `ScriptDir` | string | この `.csx` があるフォルダ。辞書などのファイルを置く場所 |
| `Sel` | string | 貼り付け先で選択されていた文字列 (本文に `$SEL` があるときだけ取得) |
| `Clip` | string | 実行前のクリップボード |
| `Title` / `Data` | string | 実行中の項目のタイトル / 本文 (展開前) |
| `WindowTitle` | string | 貼り付け先ウィンドウのタイトル |
| `Now` | DateTime | 実行時刻 (`DateTime.Now` より `Now` を使うとテストで固定できます) |
| `Cancel` | CancellationToken | 中止 (Esc) やタイムアウトで取り消される。外部プロセスや通信を待つときに渡す |
| `Keys.Send("キー")` | | キーを送る ([キーマクロ](macros.md#キーマクロ) の書式) |
| `Shell("コマンド")` / `Open("URL")` | | プログラム起動 / 関連付けで開く |

`System` `System.IO` `System.Linq` `System.Text` `System.Text.RegularExpressions` `System.Collections.Generic`
`System.Net.Http` `System.Globalization` `System.Threading.Tasks` は `using` なしで使えます。

!!! note "Sel について"
    `Sel` は本文に `$SEL` が含まれる項目でだけ取得されます (選択文字列の取得にはコピーキーの送信が必要な場合があるため)。
    プラグインで選択文字列を使うときは `<charuMACRO>$PLUG-IN<名前,$SEL>$PLUG-IN</charuMACRO>` のように引数で渡すのが確実です。

## よくある書き方

### 複数の引数

`Arg` は最初のカンマより後ろ全部なので、自分で分割します。最後の引数 (テキスト) にカンマが含まれてもいいように、
`Split` の個数を制限します。

```csharp
var a = Arg.Split(',', 3);       // 前,後,テキスト
return a[0] + a[2] + a[1];
```

### ファイルを読む

`ScriptDir` を基準にします。ファイルは UTF-8 で保存してください。

```csharp
var dic = File.ReadLines(Path.Combine(ScriptDir, "abbrev.tsv"))
    .Select(l => l.Split('\t', 2))
    .Where(p => p.Length == 2)
    .ToDictionary(p => p[0], p => p[1]);
```

### 複数行を返す

文字列の配列 (`IEnumerable<string>`) を返すと CRLF で連結されます。

```csharp
return Sel.Split('\n').Select((l, i) => $"{i + 1}. {l.TrimEnd('\r')}").ToArray();
```

### エラーにする

例外を投げると、トレイにメッセージを通知して **貼り付けを中止** します。

```csharp
if (a.Length < 3)
{
    throw new ArgumentException("surround: 引数は「前,後,テキスト」です");
}
```

何も貼り付けたくないだけなら `return "";` を返します。

### 制限

- 5 秒以内に終わらないとタイムアウトして貼り付けを中止します。実行中は **Esc** で中止できます。
  時間のかかる処理 (AI・ネットワークなど) は、ファイルの先頭に `// charu4: timeout=秒` と書くと最長 10 分まで延ばせます。
  そのときは `Cancel` を使って、中止されたら処理をやめるようにしてください
- UI スレッドとは別のスレッドで実行されます。ウィンドウを出す処理は書けません
- Charu4 と同じ権限で動きます。他人から受け取った `.csx` は中身を確認してから置いてください

## サンプル

リポジトリの [`samples/plugins/`](https://github.com/udagawa/charu3/tree/charu4/charu4/samples/plugins) にサンプルがあります。
`plugins` フォルダにコピーすればそのまま使えます。呼び出し例は `<charuMACRO>` 〜 `</charuMACRO>` の中に書いてください。

| ファイル | 呼び出し例 | 内容 |
|---|---|---|
| `surround.csx` | `$PLUG-IN<surround,【,】,$SEL>$PLUG-IN` | 前後を囲む (複数の引数) |
| `case.csx` | `$PLUG-IN<case,snake,$SEL>$PLUG-IN` | upper / lower / title / snake / camel / pascal 変換 |
| `abbrev.csx` + `abbrev.tsv` | `$PLUG-IN<abbrev,$SEL>$PLUG-IN` | 辞書ファイルで略語を展開 (`ScriptDir`) |
| `dateadd.csx` | `$PLUG-IN<dateadd,7,M月d日(ddd)>$PLUG-IN` | n 日後の日付 (`Now`) |
| `numbering.csx` | `$PLUG-IN<numbering,({0}) ,$SEL>$PLUG-IN` | 選択文字列の各行に番号 (配列を返す) |
| `claude.csx` | `$PLUG-IN<claude,丁寧な敬語に直して: $SEL>$PLUG-IN` | Claude Code に頼んで結果を貼り付ける (下記) |
| `countText.csx` | `$PLUG-IN<countText,$SEL>$PLUG-IN` | 文字数 (Charu3 の `countText.dll` と同じ) |
| `addBR.csx` | `$PLUG-IN<addBR,$SEL>$PLUG-IN` | 各行末に `<br>` (Charu3 の `addBR.dll` と同じ) |
| `addQuotation.csx` | `$PLUG-IN<addQuotation,> ,$SEL>$PLUG-IN` | 各行の先頭に引用符 (Charu3 の `addQuotation.dll` と同じ) |
| `seline.csx` | `$PLUG-IN<seline,2,$SEL>$PLUG-IN` | 指定した行 (Charu3 の `seline.dll` / `sline.dll` と同じ。`sline` で呼ぶデータでは `sline.csx` という名前でコピー) |

`countText` `addBR` `addQuotation` `seline` は Charu3 では同梱の DLL プラグインでしたが、Charu4 では組み込みにせずサンプルにしました。
`plugins` フォルダにコピーすれば、`$PLUG-IN<.\plugin\countText.dll,$SEL>$PLUG-IN` のような Charu3 のデータもそのまま動きます。

### Claude Code を呼び出す (claude.csx)

[Claude Code](https://docs.anthropic.com/claude-code) の `claude` コマンドに指示を渡し、返ってきた結果を貼り付けます。
選択文字列の翻訳・書き直し・要約などに使えます。

1. Claude Code をインストールし、一度 `claude` を起動してログインしておく
2. `claude.csx` を `plugins` フォルダにコピーする
3. 項目を作る (指示の中に `$SEL` を書くと選択文字列が入ります)

    ```
    <charuMACRO>$PLUG-IN<claude,次の文章を丁寧な敬語に書き直して:
    $SEL>$PLUG-IN</charuMACRO>
    ```

- `claude -p` (非対話モード) で実行します。指示は標準入力で渡し、結果だけを出力するよう指示を追加します
- ファイルの読み書きやコマンド実行などのツールは使わせません (`--tools ""`)。空の一時フォルダで実行し、セッションは保存しません
- 最長 5 分待ちます (`// charu4: timeout=300`)。実行中は **Esc** で中止でき、`claude` も終了します
- モデルを変えるときは `claude.csx` の `Model` を `"sonnet"` などにします
- 指示と選択文字列は Anthropic に送信されます。送ってよい内容かに注意してください

## アプリなしで試す (charu4-plugin-run)

`samples/Charu4.PluginRunner` は `.csx` をアプリなしで実行・検証するツールです (Windows 以外でも動きます)。
`Keys.Send` などは実行せず、内容を表示するだけです。

```bash
dotnet run --project samples/Charu4.PluginRunner -- samples/plugins/surround.csx "【,】,abc"
# → 【abc】

dotnet run --project samples/Charu4.PluginRunner -- samples/plugins/case.csx camel --sel "hello_big world"
# → helloBigWorld

dotnet run --project samples/Charu4.PluginRunner -- samples/plugins/dateadd.csx "-1,M月d日(ddd)" --now 2026/01/02
# → 1月1日(木)

dotnet run --project samples/Charu4.PluginRunner -- myplugin.csx --check
# コンパイルだけ行いエラーを表示
```

| オプション | 内容 |
|---|---|
| `--sel 文字列` | `Sel` |
| `--clip 文字列` | `Clip` |
| `--now 日時` | `Now` を固定 |
| `--check` | コンパイルのみ |

### エディタの補完

Visual Studio Code に C# 拡張を入れると `.csx` も色分けされます。`Arg` などの Charu4 の変数は補完されないので、
コンパイルエラーは `--check` か、編集ダイアログの **C# 検証** (`<charuCS>` に同じコードを貼る) で確認してください。

## 組み込みプラグインにするには

Charu4 本体に同梱するプラグインは C# のクラス (`IMacroPlugin`) として書きます。
手順は開発者ガイドの [組み込みプラグインを追加するには](dev/build.md#組み込みプラグインを追加するには) を参照してください。
