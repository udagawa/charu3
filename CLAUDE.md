# CLAUDE.md

## commit

commit メッセージの末尾には必ず次のトレーラーを付ける (モデル名は実行中のモデルに合わせる)。

```
Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
```

## charu4: 設定ファイル (Charu4.toml) の版

`Charu4.toml` の先頭に `format_version` (整数, 1 から) を持つ。定義は `charu4/src/Charu4.Core/Settings/Charu4Settings.cs` の `FormatVersion` と `Upgrades`。

- キーの名前・型・意味の変更、削除、テーブルの組み替えをするときは `FormatVersion` を 1 増やし、`Upgrades` の末尾に「1 つ前の版 → 新しい版」の変換を 1 段足す
  - 起動時に古い版のファイルは 1 段ずつ順に変換される (例: 版 1 のファイルを版 4 のアプリで開くと 1→2→3→4)。既存の段は書き換えない
  - 各段は `TomlDoc` を直接書き換える (古いキーを読んで新しいキーに移し、古いキーは `Remove`)。利用者のコメントは残す
- キーを足すだけなら版は上げない (起動時の保存で既定値が書き込まれる)
- 版を上げたら、その段を通すテスト (古い版のファイル → 今の版) を `SettingsTests` に足し、`docs/{ja,en}/settings.md` の例の `format_version` も更新する
- 新しい版のファイルは読めるだけ読み、上書きしない (`IsNewerFormat`)
