# Charu3 からの移行

Charu3 のデータ (`.c3d`) と設定 (`Charu3.ini`) はそのまま取り込めます。元のファイルは変更しません。

## 設定

Charu4 の設定 (`Charu4.ini`) が無い状態で起動したとき、`Charu4.exe` と同じフォルダに `Charu3.ini` があれば、
その内容を初期値として読み込みます (Shift_JIS の ini も自動で判別し、UTF-8 で保存し直します)。

`Charu3.ini` のあるフォルダに `Charu4.exe` を置いて起動するのが簡単です。

## データ

### 自動 (初回起動時)

データファイル (`Charu4.duckdb`) が無い状態で起動したとき、次の場所に `.c3d` があれば移行を提案します。

1. `Charu3.ini` の `DataFile` に書かれているファイル
2. `Charu4.exe` のフォルダ `\<ユーザー名>\Charu3.c3d`
3. `Charu4.exe` のフォルダ `\Charu3.c3d`

### 手動

- トレイメニュー **Charu3 データ (.c3d) を取り込む** — 現在のデータのルートに追加
- ポップアップの右クリック **項目処理 → インポート** — 選択位置に「インポート」フォルダを作って追加
- トレイメニュー **データファイル切り替え** で `.c3d` を選ぶ — 同じ名前の `.duckdb` に変換して切り替え

### コマンドライン (charu4-migrate.exe)

移行ツールは本体 (`Charu4.exe`) とは別の exe です。普段は使わないので本体には同梱していません。
`dotnet build src/Charu4.Migrate -c Release` でビルドすると `src/Charu4.Migrate/bin/<OS>/Release/net10.0/charu4-migrate.exe` ができます
(`dotnet run --project src/Charu4.Migrate -- <引数>` でも実行できます)。

```
charu4-migrate <Charu3.c3d> [出力.duckdb] [--merge] [--force] [--format 形式名]
```

| オプション | 説明 |
|---|---|
| 出力.duckdb | 省略時は入力と同じフォルダの `Charu4.duckdb` |
| `--merge` | 既存の DB を残してルートに追加 |
| `--force`, `-y` | 既存の DB を確認なしで上書き |
| `--format 形式名` | 他ソフトの形式を指定 (`Charu2` `CLCL` `hotclip` `QTClip` `Quui` `ToClip`)。省略時は拡張子で判別 |

### 他ソフトのデータ (移行ツールのみ)

Charu3 のデータ互換プラグイン (`RW_*.dll`) が扱っていた形式は、`charu4-migrate` で DuckDB に変換できます
(本体には組み込んでいません)。文字コードは Shift_JIS (cp932) として読みます。

```
charu4-migrate <ファイル> [出力.duckdb] --format <形式名>
```

| `--format` | ファイル | 備考 |
|---|---|---|
| `Charu2` | `*.dat` / `*.cdt` | |
| `CLCL` | `history.dat` / `regist.dat` | どちらか 1 つを指定すると、同じフォルダの両方を読む |
| `hotclip` | 定型文の `*.txt` | 同じフォルダの `HotClip.hch` を履歴フォルダとして読む |
| `QTClip` | `*.txt` | |
| `Quui` | `*.qui` | 20 件ごとにフォルダ分け |
| `ToClip` | `*.dat` | 同じフォルダの `clphistry.dat` / `tctitle.dat` / `tctext.dat` を読む |

`--format` を省略すると拡張子から判別します (`.dat` `.txt` は読めた形式を採用)。
HotClip / QTClip 独自の日付マクロ (`\Y` など) は変換されないので、必要なら Charu の `$Y` などに書き換えてください。

## 対応状況

| Charu3 | Charu4 |
|---|---|
| `Charu3Data1.0` (Shift_JIS 版) / `Charu3Data1.1` (Unicode 版) | 対応 |
| ワンタイム項目 | 移行しない (Charu3 でも保存されない) |
| 拡張マクロ (`Count=` `HotKey=` など) | そのまま動作 |
| `<charuMACRO>` `<charuMACRO_KEY>` | そのまま動作 (令和 `$WR` を追加) |
| `$PLUG-IN<...>` (DLL プラグイン) | 同梱プラグインは C# 移植版がそのまま動作 ([一覧](macros.md#プラグイン))。独自 DLL は `plugins\<名前>.csx` で置き換え ([C# マクロ](csharp-macros.md#c-プラグイン-csx)) |
| `URLencode` プラグイン | 既定の文字コードが UTF-8 に変わりました。Shift_JIS が必要なら `charset=shift_jis,` を付けてください |
| データ互換プラグイン (CLCL, QTClip など) | [移行ツールで変換](#他ソフトのデータ-移行ツールのみ) |
| アイコンスキン (BMP) / 半透明 | 未対応 |
