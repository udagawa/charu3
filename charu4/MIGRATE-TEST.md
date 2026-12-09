# Charu4 移行ツール 手動テスト仕様書

Charu3 のデータ・設定や他ソフトのデータを Charu4 の形式に変換する移行ツール (`charu4-migrate`) のテストです。
本体のテストは [MANUAL-TEST.md](MANUAL-TEST.md) を参照してください (本体が Charu3 のファイルを読まないことは ST-14 で確認します)。
移行ツールは本体と別の exe で、マニュアルは `docs/ja/migration.md` です。

## 1. 準備

- 環境は MANUAL-TEST.md の 1.2 と同じ (.NET 10 SDK が必要)。`<EXE>` は MANUAL-TEST.md の 1.3 で準備した Charu4.exe のフォルダ
- **バックアップ**: Charu3 を使っているなら Charu3 のフォルダ (`Charu3.ini`・`*.c3d`) をコピーし、テストにはコピーを使う
- 優先度・備考・結果 (`🟢 OK` / `🟡 要確認` / `🔴 NG` / `⬜ 未実施`) の書き方、不具合報告のしかたは MANUAL-TEST.md の 1.1・4 章と同じ

## 2. テストケース

ビルド: `dotnet build src/Charu4.Migrate -c Release` (または `dotnet run --project src/Charu4.Migrate -- <引数>`)。以下 `charu4-migrate` と書きます。
Charu3 の実データがあれば **コピー** を使います。無い場合は MIG-05 (Charu4 のデータを入力にする) と MIG-07 (手で作った Charu3.ini) を行ってください。

| ID | 優先 | 項目 | 手順 | 期待結果 | 結果 | 備考 |
|---|---|---|---|---|---|---|
| MIG-01 | 高 | .c3d の変換 | 1. `charu4-migrate <コピーした>.c3d out\Charu4.duckdb`<br>2. `out\Charu4.duckdb` を `<EXE>` に置いて Charu4 を起動 (または データファイル切り替え) | 「移行完了」と件数 (フォルダ・履歴フォルダ・データ・除外したワンタイム) が出る。Charu3 のツリー・本文・拡張マクロが再現される | ⬜ 未実施 | Charu3 データ無しならスキップ |
| MIG-02 | 中 | 上書き確認 / --force | 1. MIG-01 をもう一度 → `n`<br>2. `--force` を付けて実行 | 1: 「既に存在します。上書きしますか? [y/N]」→「中止しました。」。2: 確認なしで上書き | ⬜ 未実施 | |
| MIG-03 | 中 | --merge | 1. 既存の `Charu4.duckdb` に `--merge` で追加 | 既存の項目が残り、ルートに追加される | ⬜ 未実施 | |
| MIG-04 | 中 | 出力先省略・ヘルプ | 1. `charu4-migrate x.c3d` (出力省略)<br>2. `charu4-migrate --help` | 1: 入力と同じフォルダに `Charu4.duckdb`。2: 使い方 (`--format` の形式名一覧を含む) | ⬜ 未実施 | |
| MIG-05 | 高 | $WR 置き換えと警告 | 1. Charu4 で本文 `<charuMACRO>令和$WR年</charuMACRO>`、`<charuMACRO>$WR</charuMACRO>`、`<charuMACRO>平成$WH年</charuMACRO>`、`<charuMACRO>$PLUG-IN<countText,abc>$PLUG-IN</charuMACRO>`、`<charuMACRO>$PLUG-IN<convText,311,abc>$PLUG-IN</charuMACRO>`、拡張マクロ `Number=1` の項目を作る<br>2. トレイ → データを別名で保存 → `legacy.duckdb`<br>3. `charu4-migrate legacy.duckdb out2.duckdb` | 「警告 (n 件): Charu4 で削った機能を使っています」に `$WH`・`countText` (plugins に .csx を置く案内)・convText 311・`Number` の警告。出力を開くと `$WG$WY年` と `$WY` に置き換わっている | ⬜ 未実施 | |
| MIG-06 | 中 | Charu3.ini の変換 | 1. `charu4-migrate --ini <コピーした>Charu3.ini out\Charu4.ini` | 「設定を変換しました」。UTF-8 の Charu4 書式。ポップアップキー・位置・キー設定・テンプレートが引き継がれる | ⬜ 未実施 | Charu3 の ini 無しなら MIG-07 のみ |
| MIG-07 | 中 | 削った設定の警告 | 1. 次の `Charu3.ini` (ASCII) を作る:<br>`[Environment]`<br>`DataFile=C:\charu3\Charu3.c3d`<br>`[PouupSetting]`<br>`PopupKey=88`<br>`PopupKeyM=1`<br>`PopupPos=4`<br>`PopupKeyDC=1`<br>`CornerPopup=1`<br>`[FifoSetting]`<br>`CopySound=1`<br>`[KeySetting]`<br>`isMessage=1`<br>2. `charu4-migrate --ini Charu3.ini out3\Charu4.ini` | 警告: データファイルを charu4-migrate で変換する案内、`PopupKeyDC=1`、`CornerPopup=1`、`CopySound=1`、「Charu2Pro 互換」(標準)。ini は `HotKey=Alt+X`、`Position=4`、`DataFile=Charu4.duckdb`、`Method=Key` | ⬜ 未実施 | |
| MIG-08 | 低 | 他ソフトの形式 | 1. CLCL / QTClip などのデータがあれば `charu4-migrate <ファイル> out.duckdb --format CLCL` | 変換される。未知の形式名は「未知の形式です」 | ⬜ 未実施 | データがあれば |
| MIG-09 | 低 | 入力が無い | 1. `charu4-migrate nofile.c3d` | 「入力ファイルがありません」。終了コード 2 | ⬜ 未実施 | |
| MIG-10 | 低 | 入力と出力が同じ | 1. `Charu4.duckdb` のあるフォルダで `charu4-migrate Charu4.duckdb` | 「入力と出力が同じファイルです」。終了コード 2。`Charu4.duckdb` は消えない | ⬜ 未実施 | |

## 3. 結果

| 項目 | 記入 |
|---|---|
| 実施日 | |
| 実施者 | |
| Charu4 のコミット (`git log -1 --oneline`) | |
| Charu3 の実データ (有 / 無) | |

| 区分 | 件数 | OK | NG | 未実施 |
|---|---|---|---|---|
| MIG 移行ツール | 10 | | | |

### NG・気づいたこと一覧

| ID | 内容 | ログ・添付 |
|---|---|---|
| | | |
