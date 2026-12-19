# Charu3 からの移行

Charu3 のデータ (`.c3d`) と設定 (`Charu3.ini`) は、移行ツール **`charu4-migrate.exe`** で Charu4 の形式に変換します。
Charu4 本体は Charu3 のファイルを読みません (起動時の取り込みや `.c3d` の取り込みメニューはありません)。元のファイルは変更しません。

## 移行ツール (charu4-migrate.exe)

移行ツールは本体 (`Charu4.exe`) とは別の exe です。普段は使わないので本体には同梱していません。
`dotnet build src/Charu4.Migrate -c Release` でビルドすると `src/Charu4.Migrate/bin/<OS>/Release/net10.0/charu4-migrate.exe` ができます
(`dotnet run --project src/Charu4.Migrate -- <引数>` でも実行できます)。

手順:

1. `charu4-migrate --ini Charu3.ini` で設定を変換する
2. `charu4-migrate Charu3.c3d` でデータを変換する
3. できた `Charu4.toml` と `Charu4.duckdb` を、`Charu4.exe` と同じフォルダ (ポータブル運用) か `%APPDATA%\Charu4\` に置く

## 設定

```
charu4-migrate --ini <Charu3.ini> [Charu4.toml] [--force]
```

- Shift_JIS (cp932) の `Charu3.ini` を UTF-8 の `Charu4.toml` に変換します。出力を省略すると入力と同じフォルダの `Charu4.toml`
- `Charu4.toml` は TOML です ([設定ファイルを直接編集する](settings.md#設定ファイルを直接編集する))。Charu4 が読むのは `Charu4.toml` だけで、`Charu3.ini` は読みません
- `DataFile` (Charu3.ini の項目) が `.duckdb` 以外 (`.c3d` など) を指していれば、`Charu4.toml` と同じフォルダの `Charu4.duckdb` に書き換え、データの変換方法を表示します
- ログファイル名 (`LogfileName`) が Charu3 の既定の `charu3.log` なら、Charu4 の既定の `charu4.log` にします
- 入力と出力が同じファイルのときはエラーになります
- `--force` (`-y`) で既存の `Charu4.toml` を確認なしで上書き
- 項目ごとの対応と既定値の違いは [設定値の一覧](settings-list.md)

## データ

```
charu4-migrate <Charu3.c3d> [出力.duckdb] [--merge] [--force] [--format 形式名]
```

| オプション | 説明 |
|---|---|
| 出力.duckdb | 省略時は入力と同じフォルダの `Charu4.duckdb` |
| `--merge` | 既存の DB を残してルートに追加 |
| `--force`, `-y` | 既存の DB を確認なしで上書き |
| `--format 形式名` | 他ソフトの形式を指定 (`Charu2` `CLCL` `hotclip` `QTClip` `Quui` `ToClip`)。省略時は拡張子で判別 |

入力には `.duckdb` も指定できます。入力と出力が同じファイルのときはエラーになります (出力ファイル名を指定してください)。変換のとき、和暦 `$WR` を `$WY` に、`令和$WR` を `$WG$WY` に置き換えます。

Charu4 で取り込めるのは `.duckdb` だけです。既存のデータに Charu3 のデータを追加したいときは、`--merge` を使うか、
変換した `.duckdb` をポップアップの右クリック **項目処理 → インポート** で取り込みます。

## 削った機能の警告

設定・データのどちらも、Charu4 で削った機能を使っていると最後に一覧を表示します。

```
警告 (2 件): Charu4 で削った機能を使っています
  - [PouupSetting] PopupKeyDC=1: 修飾キー 2 度押しでのポップアップは廃止しました。ホットキーを設定してください
  - 「日付」: 和暦 $WH (平成の年) は廃止しました。$WG$WY (現在の元号と年) などに書き換えてください
```

| 対象 | 警告する内容 |
|---|---|
| 設定 | 削った設定 (修飾キー 2 度押し・画面の隅・キャレット位置の補正・画面外の補正・フォルダの開閉・IME オフ・クイックアクセス・ストックモードの順番など・効果音・Word 対応 (クリップボードの所有者の応答を待ってから読む方法に置き換えたので不要)・ツールチップ・半透明・アイコンスキン) が Charu4 の動作と違う値のもの、キー送信方法「Charu2Pro 互換」(通常のキー送信にします) |
| データ | `$WH`、組み込みでないプラグイン (組み込みの `input` `repDic` `convText` `URLencode` `postMsg` 以外のすべての `$PLUG-IN`。`countText` `addBR` `addQuotation` `seline` / `sline` は [サンプルの `.csx`](plugins.md#サンプル)、それ以外は自作の `.csx` を `plugins` フォルダに置く)、廃止した `convText` の変換タイプ、廃止した拡張マクロ (`Number=` `TitleLen=` `ClassHistory=` `DuplicationCheck=`、`HotKey=alt*2` などの 2 度押し) |

## 他ソフトのデータ

Charu3 のデータ互換プラグイン (`RW_*.dll`) が扱っていた形式は、`charu4-migrate` で DuckDB に変換できます
(本体には組み込んでいません)。文字コードは Shift_JIS (cp932) として読みます。

```
charu4-migrate <ファイル> [出力.duckdb] --format <形式名>
```

| `--format` | ファイル | 備考 |
|---|---|---|
| `Charu2` | `*.dat` / `*.cdt` | |
| `CLCL` | `history.dat` / `regist.dat` | どちらか 1 つを指定すると、同じフォルダの両方を読む。`history.dat` は履歴フォルダ (`Count=200`) にする |
| `hotclip` | 定型文の `*.txt` | 同じフォルダの `HotClip.hch` を履歴フォルダとして読む |
| `QTClip` | `*.txt` | |
| `Quui` | `*.qui` | 20 件ごとにフォルダ分け |
| `ToClip` | `*.dat` | 同じフォルダの `clphistry.dat` / `tctitle.dat` / `tctext.dat` を読む |

`--format` を省略すると拡張子から判別します (`.cdt` は Charu2、`.dat` `.txt` は読めた形式を採用)。
HotClip / QTClip 独自の日付マクロ (`\Y` など) は変換されないので、必要なら Charu の `$Y` などに書き換えてください。

## 対応状況

| Charu3 | Charu4 |
|---|---|
| `Charu3Data1.0` (Shift_JIS 版) / `Charu3Data1.1` (Unicode 版) | 対応 |
| ワンタイム項目 | 移行しない (Charu3 でも保存されない) |
| 拡張マクロ (`Count=` `HotKey=` など) | そのまま動作 (`Number=` `TitleLen=` `ClassHistory=` `DuplicationCheck=` と `HotKey=alt*2` などの 2 度押しは廃止) |
| `<charuMACRO>` `<charuMACRO_KEY>` | そのまま動作 (`$WR` は移行ツールで `$WY` に置き換え、`$WH` は廃止) |
| `$PLUG-IN<...>` (DLL プラグイン) | `input` `repDic` `convText` `URLencode` `postMsg` は C# 移植版がそのまま動作 ([一覧](macros.md#プラグイン))。`countText` `addBR` `addQuotation` `seline` / `sline` は [サンプルの `.csx`](plugins.md#サンプル) を置く。独自 DLL は `plugins\<名前>.csx` で置き換え ([C# マクロ](csharp-macros.md#c-プラグイン-csx)) |
| `URLencode` プラグイン | 既定の文字コードが UTF-8 に変わりました。Shift_JIS が必要なら `charset=shift_jis,` を付けてください |
| データ互換プラグイン (CLCL, QTClip など) | [移行ツールで変換](#他ソフトのデータ) |
| アイコンスキン (BMP) / 半透明 | 未対応 |
| 削った設定 | [設定](settings.md) にないもの (修飾キー 2 度押し・画面の隅・検索ダイアログ・クイックアクセス・効果音など) は廃止 |
