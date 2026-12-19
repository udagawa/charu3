# Charu4

キー 1 発で呼び出して定型文を貼り付ける Windows 用の入力支援ソフト **Charu3** (MFC/C++) を、
**C# + WPF** に移植したものです。元の Charu3 のソースは [`charu3/`](charu3/) にあります ([経緯](#経緯))。

**機能・ビルド・使い方・Charu3 からの移行は [`charu4/README.md`](charu4/README.md) を参照してください。**

> [!NOTE]
> **Charu4 の移植・開発は AI (Claude Code) のみで行っています。** コード・テスト・ドキュメントはすべて AI が書いたもので、
> 人の手によるコードレビューはしていません。

> [!WARNING]
> **Charu4 は開発中です。** 人の手による動作確認はまだ済んでいません。大事なデータで使う前にバックアップを取ってください。

## リポジトリの構成

| フォルダ | 内容 | 状態 |
|---|---|---|
| [`charu4/`](charu4/) | **Charu4**: .NET 10 / C# / WPF への移植版 ([README](charu4/README.md)) | 開発中 (`charu4` ブランチ) |
| [`charu3/`](charu3/) | **Charu3**: 元のソース (MFC / C++、Visual C++ 6.0 のプロジェクト `Charu3.dsw`) | 参照用。変更しない |
| [`.github/`](.github/) | GitHub Actions (Charu4 のテスト・マニュアル公開・セキュリティチェック) | |

## 経緯

- **Charu3** は C+ Factory のケイジ氏が 2002〜2003 年に開発したソフトです。このリポジトリには 2021 年にソース一式
  (本体・プラグイン・ドキュメント `Doc/` `e_doc/`・簡易版 `C3Simple`・言語 DLL `c3langu` など) を取り込みました
- Charu3 は Visual C++ 6.0 + MFC で書かれており、Shift_JIS・Windows 98 向けのフック DLL・32bit の DLL プラグインなど、
  今の環境ではビルドや保守が難しくなっています
- そこで機能と操作感を引き継ぎつつ、**C# + WPF で書き直したのが Charu4** です。主な違いは次のとおりです
    - データは独自形式 (`.c3d`) から **DuckDB** (`Charu4.duckdb`) に、文字コードはデータ・設定・ソースとも **UTF-8** に
    - DLL プラグインは同梱分を C# に移植し、自作プラグインは C# スクリプト (`.csx`) で書く方式に
    - C# マクロ (`<charuCS>`)、画像の履歴、入力しながらの絞り込みなどを追加
- 移植にあたり、元のソースはリポジトリ直下から **`charu3/` フォルダに移動** しました (内容は変更していません)。
  新旧のコードを混ぜずに置くためです。`git mv` で移動しているので、`git log --follow charu3/<ファイル>` で移動前の履歴も追えます

## ライセンス

- [MIT License](LICENSE)
- ただし `charu3/` の元のソースは原作者 (ケイジ氏 / C+ Factory) の著作物です。原作の配布条件は
  [`charu3/Doc/etc_info.html`](charu3/Doc/etc_info.html) (「免責、配布条件」) を参照してください
