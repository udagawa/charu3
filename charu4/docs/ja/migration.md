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

### コマンドライン

```
charu4-migrate <Charu3.c3d> [出力.duckdb] [--merge] [--force]
```

| オプション | 説明 |
|---|---|
| 出力.duckdb | 省略時は入力と同じフォルダの `Charu4.duckdb` |
| `--merge` | 既存の DB を残してルートに追加 |
| `--force`, `-y` | 既存の DB を確認なしで上書き |

## 対応状況

| Charu3 | Charu4 |
|---|---|
| `Charu3Data1.0` (Shift_JIS 版) / `Charu3Data1.1` (Unicode 版) | 対応 |
| ワンタイム項目 | 移行しない (Charu3 でも保存されない) |
| 拡張マクロ (`Count=` `HotKey=` など) | そのまま動作 |
| `<charuMACRO>` `<charuMACRO_KEY>` | そのまま動作 (令和 `$WR` を追加) |
| `$PLUG-IN<...>` (DLL プラグイン) | 未対応。実行時に通知して無視。[C# マクロ](csharp-macros.md) で置き換えてください |
| データ互換プラグイン (CLCL, QTClip など) | 未対応 |
| アイコンスキン (BMP) / 半透明 | 未対応 |
