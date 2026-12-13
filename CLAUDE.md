# CLAUDE.md

## commit

commit メッセージの末尾には必ず次のトレーラーを付ける (モデル名は実行中のモデルに合わせる)。

```
Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

## charu4: ブランチと CI

`charu4` への push ごとに CI (`.github/workflows/charu4-test.yml`) が走るので、`charu4` に直接 commit しない。

- 作業は `charu4` から切ったブランチ (`charu4-<内容>`、例: `charu4-format-version`) で commit する。作業ブランチへの push では CI は走らない
- ある程度まとまったら `gh pr create --base charu4` で PR を作る (PR で CI が走る)。CI が通ったら `gh pr merge --merge --delete-branch` で取り込んでよい (利用者の確認は不要。CI が失敗したら直してから)。CI が走らない変更 (charu4/ の外だけ) もそのまま取り込んでよい
- `charu4` はルールセットで保護している: PR 必須 (直接 push 不可)、charu4-test の `core` と `windows` の成功が必須。charu4/ を変えない PR (charu4/docs と `*.md` だけの変更を含む) では両ジョブがスキップされ、合格扱いになる (`changes` ジョブで判定)。charu4-security も `*.md` だけの変更では走らない
- 途中で CI を確かめたいときは `gh workflow run charu4-test.yml --ref <ブランチ>`

## charu4: 設定ファイル (Charu4.toml) の版

`Charu4.toml` の先頭に `format_version` (整数) を持つ。無いファイルは 0 (format_version を入れる前)。定義は `charu4/src/Charu4.Core/Settings/Charu4Settings.cs` の `Upgrades` と `FormatVersion` (= `Upgrades` の段数)。

- キーの名前・型・意味の変更、削除、テーブルの組み替えをするときは、`Upgrades` の末尾に「1 つ前の版 → 新しい版」の変換を 1 段足す (= 版が 1 上がる)。既存の段は書き換えない
  - 読み込み時、ファイルの版から今の版まで 1 段ずつ順にかける (例: 版 1 のファイルを版 4 のアプリで開くと 1→2→3→4)。そのあとで項目を読む
  - 各段は `TomlDoc` を直接書き換える (古いキーを読んで新しいキーに移し、古いキーは `Remove`)。利用者のコメントは残す
  - 古い版のファイルは、起動時に元を `Charu4.toml.v<旧版>.bak` に残して今の版で書き直す (足りない項目は既定値で埋める)
- キーを足すだけなら版は上げない (起動時の保存で既定値が書き込まれる)
- 既定値を変えても、既存のファイルには反映されない (全項目がファイルに書かれているため)。既存の利用者にも新しい既定値にしたいときは、古い既定値のままの値を書き換える段を足す
- 版を上げたら、その段のテスト `VersionUp_<旧版>_to_<新版>` を `charu4/tests/Charu4.Core.Tests/SettingsFormatVersionTests.cs` に足し (旧版の TOML に 1 段だけかけて結果を確かめる。無いと `EveryUpgradeStep_HasVersionUpTest` が失敗する)、`docs/{ja,en}/settings.md` の例の `format_version` も更新する
- 新しい版のファイルは読めるだけ読み、上書きしない (`IsNewerFormat`)

## charu4: 動作の確認

- 動作の確認はテストを書いて行う。画面に関係しない処理は Core に置いて単体テスト (`tests/Charu4.Core.Tests`) で確かめる
- 利用者が運用中の Charu4 (配置したフォルダ・そのデータや設定) を確認に使わない。運用中の配置を差し替えるのは頼まれたときだけ
