# Charu3 / Charu4

キー 1 発で呼び出して定型文を貼り付ける、Windows 用の入力支援ソフト (クリップボード拡張・定型文ツール) **Charu3** と、
それを C# + WinUI 3 に移植した **Charu4** のリポジトリです。

| フォルダ | 内容 | 状態 |
|---|---|---|
| [`charu4/`](charu4/) | **Charu4**: .NET 10 / C# / WinUI 3 への移植版 | 開発中 (`charu4` ブランチ) |
| [`charu3/`](charu3/) | **Charu3**: 元のソース (MFC / C++、Visual C++ 6.0 のプロジェクト `Charu3.dsw`) | 参照用。変更しない |
| [`.github/`](.github/) | GitHub Actions (Charu4 のマニュアル公開・セキュリティチェック) | |

> [!WARNING]
> **Charu4 は現状、未実行・未テストです。** Windows の実機で一度も起動しておらず、ホットキー・貼り付け・クリップボード監視・
> ポップアップなどアプリとしての動作は確認していません。確認できているのは、ビルドが通ることと、
> Core (データ・マクロ・保存など) の単体テストが Linux で通ることだけです。大事なデータで使う前にバックアップを取ってください。

Charu4 の使い方・ビルド方法は [`charu4/README.md`](charu4/README.md) とマニュアル (`charu4/docs/`) を参照してください。

## 経緯

- **Charu3** は C+ Factory のケイジ氏が 2002〜2003 年に開発したソフトです。このリポジトリには 2021 年にソース一式
  (本体・プラグイン・ドキュメント `Doc/` `e_doc/`・簡易版 `C3Simple`・言語 DLL `c3langu` など) を取り込みました
- Charu3 は Visual C++ 6.0 + MFC で書かれており、Shift_JIS・Windows 98 向けのフック DLL・32bit の DLL プラグインなど、
  今の環境ではビルドや保守が難しくなっています
- そこで機能と操作感を引き継ぎつつ、**C# + WinUI 3 で書き直したのが Charu4** です。主な違いは次のとおりです
    - データは独自形式 (`.c3d`) から **DuckDB** (`Charu4.duckdb`) に、文字コードはデータ・設定・ソースとも **UTF-8** に
    - DLL プラグインは同梱分を C# に移植し、自作プラグインは C# スクリプト (`.csx`) で書く方式に
    - C# マクロ (`<charuCS>`)、画像の履歴、入力しながらの絞り込みなどを追加
- 移植にあたり、元のソースはリポジトリ直下から **`charu3/` フォルダに移動** しました (内容は変更していません)。
  新旧のコードを混ぜずに置くためです。`git mv` で移動しているので、`git log --follow charu3/<ファイル>` で移動前の履歴も追えます

## Charu3 からの移行

- Charu3 のデータ (`.c3d`) と設定 (`Charu3.ini`) は Charu4 で取り込めます (初回起動時に提案されます)
- 他ソフト (Charu2・CLCL・HotClip・QTClip・Quui・ToClip) のデータ形式は、本体ではなく別の移行ツール `charu4-migrate.exe` で変換します
- Charu3 の DLL プラグインはそのままでは動きません。同梱されていたものは Charu4 に組み込み済みです

詳しくはマニュアルの「Charu3 からの移行」を参照してください。

## ライセンス

- [MIT License](LICENSE)
- ただし `charu3/` の元のソースは原作者 (ケイジ氏 / C+ Factory) の著作物です。原作の配布条件は
  [`charu3/Doc/etc_info.html`](charu3/Doc/etc_info.html) (「免責、配布条件」) を参照してください
