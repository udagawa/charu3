# アーキテクチャ

Charu4 は Charu3 (MFC) の動作仕様を保ったまま、ロジックを UI から分離して C# で再実装しています。

## プロジェクト構成

```mermaid
graph LR
    App["Charu4.App<br/>(WPF, net10.0-windows)"] --> Core["Charu4.Core<br/>(net10.0)"]
    App --> Scripting["Charu4.Scripting<br/>(Roslyn)"]
    Scripting --> Core
    Migrate["Charu4.Migrate<br/>(charu4-migrate.exe)"] --> Core
    Tests["Charu4.Core.Tests<br/>(xUnit)"] --> Core
    Tests --> Scripting
    Tests --> Migrate
    Core --> DuckDB[("DuckDB.NET")]
```

| プロジェクト | 役割 | 依存 |
|---|---|---|
| `Charu4.Core` | データモデル・ツリー操作・DuckDB 保存・設定・マクロ展開。**Windows API に依存しない** | DuckDB.NET, Tomlyn |
| `Charu4.Scripting` | C# マクロ (`<charuCS>`) の実行 | Microsoft.CodeAnalysis.CSharp.Scripting |
| `Charu4.App` | 常駐・トレイ・ホットキー・クリップボード監視・キー送信・ポップアップ・ダイアログ | WPF (Fluent テーマ) |
| `Charu4.Migrate` | `.c3d` / 他ソフト形式 → DuckDB、`Charu3.ini` → `Charu4.toml` の移行 CLI (`charu4-migrate.exe`)。`.c3d` の読み込み (`C3dReader`)・他ソフト形式 (`Formats/`、旧 `RW_*.dll` の移植)・削った機能の置き換えと警告 (`Legacy`) は **本体に入れずここだけ** に置く | Core |
| `Charu4.Core.Tests` | Core / Scripting / Migrate の単体テスト (Linux でも実行可能) | xUnit |
| `Charu4.App.Tests` | App の Win32 Interop (クリップボード・キー送信・ホットキー) のテスト (Windows のみ) | xUnit |

Core が OS に依存しないため、ロジックのテストは WSL/Linux 上の `dotnet test` だけで回せます。

## レイヤー構成 (App 内部)

```mermaid
graph TB
    subgraph UI["Views (WPF)"]
        Popup[PopupWindow]
        Edit[DataEditWindow]
        Settings[SettingsWindow]
    end
    Controller["AppController<br/>(旧 CCharu3App)"]
    subgraph Interop["Interop (Win32 P/Invoke)"]
        Msg[MessageWindow]
        Hot[HotKeyManager]
        Clip[ClipboardService]
        Input[InputSender]
        Focus[FocusInfo]
        Tray[TrayIcon / NativeMenu]
    end
    subgraph CoreL["Charu4.Core"]
        Tree[DataTree]
        Store[DuckDbDataStore]
        Macro[MacroEngine]
        Conf[Charu4Settings]
    end
    UI --> Controller
    Controller --> Interop
    Controller --> CoreL
    UI --> CoreL
    Macro --> Runner["CSharpMacroRunner<br/>(Charu4.Scripting)"]
```

- **AppController** がアプリ全体の状態 (フェーズ・ストックモード・貼り付け先) を持つ唯一の司令塔です
- **MessageWindow** は非表示の Win32 ウィンドウで、`WM_HOTKEY` `WM_CLIPBOARDUPDATE` `WM_TIMER` とトレイ通知を受けて AppController のイベントに変換します。WPF のメッセージループ上 (UI スレッド) で動きます
- 処理は基本的に **UI スレッド** で同期的に行います (Charu3 と同じ)。キー送信後の待ちも `Thread.Sleep` で行うので、貼り付け処理中は UI が止まりますが、ポップアップは閉じた後なので問題になりません。
  時間がかかりうるマクロ (C#・`$SHELL`・`$PLUG-IN`) を含む項目だけは展開を `Task.Run` で別スレッドに出し (`RunMacroAsync`)、結果を UI スレッドに戻して貼り付けます

## 起動シーケンス

```mermaid
sequenceDiagram
    participant P as Program.Main
    participant A as App
    participant C as AppController
    P->>P: Mutex で多重起動チェック
    P->>A: Application.Start
    A->>A: DispatcherShutdownMode = OnExplicitShutdown<br/>(ウィンドウ無しで常駐)
    A->>C: Start()
    C->>C: Charu4Settings.LoadOrCreate (設定ファイルの場所決定)
    C->>C: MessageWindow / Clipboard / HotKey / Tray 作成
    C->>C: LoadData (DuckDB、無ければ初期データを作成)
    C->>C: PopupWindow 作成 (非表示)
    C->>C: クリップボード監視開始・タイマー・ホットキー登録
    C->>C: Phase = Idle
```

## フェーズ (状態遷移)

Charu3 の `PHASE_*` をそのまま `Phase` 列挙型にしています。フェーズによってイベントを受け付けるかを決め、
自分の操作によるクリップボード変更やホットキーの再入を防ぎます。

```mermaid
stateDiagram-v2
    [*] --> Start
    Start --> Idle: Start() 完了
    Idle --> Popup: ポップアップキー / トレイ / フォルダのホットキー
    Popup --> Lock: 決定 or キャンセル (OnPopupClosed)
    Lock --> Idle: 貼り付け・保存完了
    Idle --> Lock: 履歴記録 / ストック貼り付け / 項目ホットキー
    Idle --> Option: 設定
    Popup --> Option: 設定 (ポップアップから)
    Option --> Idle
    Option --> Popup
```

| フェーズ | 受け付けるもの |
|---|---|
| `Idle` | すべてのホットキー、クリップボード記録、タイマー |
| `Popup` | ポップアップキー (= 閉じる) のみ。項目ホットキーは解除 |
| `Lock` | なし (処理中) |
| `Option` | なし (ホットキーを全解除して設定画面を表示) |

## データモデル

```mermaid
classDiagram
    class DataTree {
        List~DataItem~ Roots
        int MaxId
        Add() Delete() Edit() MoveByDrop() PasteCopy()
        AddToHistoryFolders() GetOneTimeItem() AddStock()
        Filter()
        FromRecords() ToRecords()
    }
    class DataItem {
        int Id
        DataKind Kind
        IconKind Icon
        string Title
        string Data
        string Macro
        DateTime Created / Updated
        DataItem Parent
        List~DataItem~ Children
    }
    class FlatRecord {
        Id, ParentId, Kind, Icon, Title, Data, Macro, Created, Updated
    }
    DataTree "1" o-- "*" DataItem
    DataItem "1" o-- "*" DataItem : Children
    DataTree ..> FlatRecord : 保存/読み込み
```

- Charu3 では `list<STRING_DATA>` (親 ID でつながるフラットなリスト) と Win32 TreeView の `HTREEITEM` を二重管理していましたが、Charu4 では **`DataItem` のツリー構造そのものが正** で、並び順は `Children` の順序です
- 保存・移行のときだけ親 ID 方式の `FlatRecord` に変換します
- `DataKind` は Charu3 と同じビット値 (`OneTime=1 Lock=2 Folder=4 History=8 FolderOpen=0x10`)、`IconKind` も同じ値に `CSharp=8` `Image=9` を追加

### DuckDB スキーマ

```sql
CREATE TABLE items (
  id          INTEGER PRIMARY KEY,
  parent_id   INTEGER NOT NULL,   -- ルートは -1
  sort_order  INTEGER NOT NULL,   -- 表示順 (深さ優先の通し番号)
  type        VARCHAR NOT NULL CHECK (type IN ('data', 'onetime', 'folder', 'history')),
  expanded    BOOLEAN NOT NULL DEFAULT false,   -- フォルダが開いているか
  icon        VARCHAR NOT NULL DEFAULT 'default',  -- default / date / exe / relate / select / clip / plugin / key / csharp / image
  title       VARCHAR NOT NULL,
  data        VARCHAR NOT NULL,
  options     VARCHAR NOT NULL DEFAULT '',  -- 拡張マクロ (key=value の行、編集画面と同じテキスト)
  created_at  TIMESTAMP,
  updated_at  TIMESTAMP,
  image       BLOB                -- 画像の項目の PNG
);
CREATE TABLE meta (key VARCHAR PRIMARY KEY, value VARCHAR);  -- schema_version (3), saved_at
```

- schema_version 3 (I14) で Charu3 由来のビットフラグ (`kind`)・数値 (`icon`) をやめ、DuckDB の CLI などで見ても分かる列にしました。メモリ上の `DataKind` / `IconKind` とは `DuckDbDataStore.TypeName/KindOf/IconName/IconOf` で変換します
- v1/v2 のファイルは開いたときに自動で v3 に移行します (`MigrateFromV2`: 新テーブルに変換コピー → 旧テーブル削除 → 名前変更、1 トランザクション)
- 拡張マクロ (`options`) は分解せずテキストのまま保存します (コメントや未知のキーも含めて、編集画面に書いたとおりに戻すため)

- 保存は **前回読み込み/保存した内容との差分だけ** をトランザクション内で書きます (削除は `DELETE`、追加・変更は `INSERT OR REPLACE`、並び順だけの変化は `sort_order` の `UPDATE`)。変化が無ければ DB を開きません。読み込んでいない DB への最初の保存 (エクスポートなど) だけ全件 DELETE → Appender で一括 INSERT
- 読み込みは `ORDER BY sort_order` → `DataTree.FromRecords` で親子を組み立てます。重複 ID は採番し直し、親が見つからない項目はルートに置きます
- ワンタイム項目と `ClearRec=yes` フォルダの子は `ToRecords(forSave: true)` で除外されます

### 旧形式 `.c3d`

移行ツールの `Charu4.Migrate/C3dReader` が読み込みます (本体は `.c3d` を読みません)。

```
"Charu3Data1.0" (Shift_JIS) | "Charu3Data1.1" (UTF-16LE)
繰り返し: kind(1) icon(1) id(4) parentId(4) created(time_t) edited(time_t)
          titleLen(4) title  dataLen(4) data  macroLen(4) macro   ※Len はバイト数
```

`time_t` は VC6 ビルドなら 4 バイト、VS2005 以降なら 8 バイトなので、**4 バイトで最後までぴったり読めるか** を試し、だめなら 8 バイトで読み直します。

## 設定

`Charu4Settings` が `Charu4.toml` (TOML。`[general]` `[popup]` `[keys]` `[[app]]` `[[template.macro]]` など。ホットキーは `"Ctrl+Shift+F1"`、色は `"#RRGGBB"`) を読み書きします。`Charu3.ini` (`[PouupSetting]` などの元の綴り) は移行ツールの `Charu3Ini` だけが読みます。

- `TomlDoc` が Tomlyn の構文木 (コメント・空白を含む) を直接書き換えます。保存は「設定ファイルを読み直す → 値が変わったキーだけ差し替える → 変わっていれば書き込む」なので、利用者が書いたコメント・並び・知らないキーは残ります。新しいキーはテーブルの末尾、新しいテーブルは決まった位置 (`[[app]]` は `[keys]` の後など) に足します
- 構文エラーがあると `LoadError` に入れて既定値で動き、`Save` / `SaveEnv` は書き込まずに false を返します (本体はトレイ通知)
- 値の型が違うキーは既定値。UTF-8 (BOM なし)・改行 LF で保存。複数行の文字列 (テンプレート) は `'''…'''` で書き、読むときに CRLF に戻します
- `IniFile` (cp932 も読める INI) は Charu3.ini を読むために移行ツールだけにあります
- 設定画面は `Clone()` したコピーを編集し、OK で差し替え (キャンセル時に影響しない)
- 保存場所は `LoadOrCreate` で決定 (exe フォルダに `Charu4.toml` があればポータブル、無ければ `%APPDATA%\Charu4`)
- Charu4 で削った設定のキーは読み書きしない。`Charu3.ini` からの変換と警告は `Charu4.Migrate/Legacy.ConvertIni`

## マクロエンジン

```mermaid
flowchart LR
    D[項目の本文] --> E{macro=no?}
    E -- yes --> R[そのまま]
    E -- no --> M["&lt;charuMACRO&gt; 展開<br/>日付 / $SEL / $CLIP /<br/>$RELATE / $SHELL"]
    M --> CS["&lt;charuCS&gt; 実行<br/>(CSharpMacroRunner)"]
    CS --> S["SplitKeyMacros<br/>&lt;charuMACRO_KEY&gt; で分割"]
    S --> P[テキスト貼り付け + キー送信を交互に]
```

- `MacroEngine.Expand` は Charu3 の `convertMacro` を忠実に移植しています。`$SEL` `$CLIP` に含まれるタグを誤って展開しないよう、Charu3 と同じ `@c3m` エスケープを使います
- 外部操作 (`$SHELL` `$RELATE` 警告通知) は `IMacroHost` インターフェース経由で App に委譲し、Core はテスト可能なまま
- `<charuCS>` は通常マクロ展開の後に `ICSharpMacroRunner` で実行します。結果は再展開しません

### プラグイン (`$PLUG-IN<>`)

```mermaid
flowchart LR
    T["$PLUG-IN&lt;dll,引数&gt;"] --> E["MacroEngine.ExpandPlugins"]
    E --> R["IMacroPluginResolver<br/>(CSharpPluginResolver)"]
    R -- "plugins\名前.csx がある" --> CSX["CSharpMacroRunner.RunFile<br/>(Arg = 引数)"]
    R -- 無い --> B["PluginRegistry.FindMacro<br/>(IMacroPlugin 組み込み)"]
```

- Charu3 の DLL プラグインのうち input / repDic / convText / URLencode / postMsg は `Charu4.Core/Plugins/Macro/*Plugin.cs` に C# で移植 (`IMacroPlugin`)。`PluginRegistry` がリフレクションで列挙。countText / addBR / addQuotation / seline は組み込まず `samples/plugins/*.csx` にした (DLL 名 → `<名前>.csx` で解決されるので旧データのまま動く)
- DLL 指定はパスと拡張子を除いた名前で照合 (`PluginRegistry.DllNameOf`) するので、Charu3 のデータがそのまま動く
- 外部操作 (入力ダイアログ・SendMessage・警告) は `IPluginHost` (AppController が実装) 経由。ファイルは `PluginContext.FindFile` が検索フォルダから探す
- `ExpandPlugins` は引数の `@c3m` エスケープを戻してから呼び、結果はエスケープして再展開されないようにする。見つからないプラグインは警告してタグを削除
- `CSharpPluginResolver` は Scripting 側にあり、ユーザーの `.csx` を組み込みより優先する

### C# マクロ (`CSharpMacroRunner`)

- `CSharpScript.Create<object>(code, options, typeof(ScriptGlobals))` でコンパイルし、`CreateDelegate()` したものを **コードの SHA-256 をキーにキャッシュ**
- グローバル `ScriptGlobals` が `Sel` `Clip` `Title` `Data` `WindowTitle` `Now` `Cancel` `Keys.Send` `Shell` `Open` を提供。外部操作は `IScriptActions` (App が実装) 経由
- `Task.Run` + `Wait(Timeout)` で 5 秒のタイムアウト (`// charu4: timeout=秒` で延長)。エラーは `MacroScriptException` にして AppController が通知し、貼り付けを中止

## Win32 Interop

| クラス | API | 用途 |
|---|---|---|
| `MessageWindow` | `CreateWindowEx` + 独自 `WndProc` | メッセージ受信用の非表示ウィンドウ。`TaskbarCreated` 受信のためトップレベル (message-only ではない) |
| `HotKeyManager` | `RegisterHotKey` (`MOD_NOREPEAT`) | ポップアップ・ストック・貼り付け・項目ホットキー (ID 100〜) |
| `ClipboardService` | `AddClipboardFormatListener`, `OpenClipboard` 他 | 変更監視と `CF_UNICODETEXT` の読み書き (リトライ付き) |
| `InputSender` | `SendInput` | 修飾キー付きキー送信、キーマクロ、`WM_KEYDOWN` 送信 |
| `FocusInfo` | `GetGUIThreadInfo`, `AttachThreadInput`, `SetForegroundWindow` | 貼り付け先ウィンドウ・フォーカス・キャレット位置の取得と復帰 |
| `TrayIcon` / `NativeMenu` | `Shell_NotifyIcon`, `TrackPopupMenuEx` | トレイアイコン・バルーン通知・トレイメニュー |
| `ScreenHelper` | `MonitorFromPoint`, `GetMonitorInfo` | マルチモニター対応の位置補正 |
| `Win32Dialogs` | `MessageBox`, `GetOpenFileName` | 確認・ファイル選択 |
| `InputBox` | `DialogBoxIndirectParam` (メモリ上のテンプレート) | 入力プラグイン用の同期モーダル入力ダイアログ |

### 自分のクリップボード操作を履歴に記録しない仕組み

`WM_CLIPBOARDUPDATE` は **ポストされる** ため、Charu3 (クリップボードビューアチェーンの同期 `WM_DRAWCLIPBOARD`) と違い、
処理中フェーズのチェックだけでは自分の変更を除外できません。そこで:

1. 貼り付けや選択文字列取得の処理の最後に `GetClipboardSequenceNumber()` を記録 (`MarkOwnClipboardChanges`)
2. `OnClipboardUpdate` では、現在のシーケンス番号が記録値以下なら無視

これで Charu4 自身や、Charu4 が送った `Ctrl+C` による変更は記録されません。

## ポップアップ (WPF)

- `PopupWindow` は起動時に 1 つだけ作り、`Show/Hide` で使い回します。`WindowStyle=None` + `WindowChrome` で枠のみ・タイトルバー無し (枠でサイズ変更可)、`Topmost`、`WS_EX_TOOLWINDOW` でタスクバー・Alt+Tab に出さない
- 位置・サイズは物理ピクセルで `SetWindowPos` します。DPI の違うモニターへ移るときに WPF がサイズを換算し直すので、移動してからサイズを決めます
- 表示のたびに `DataTree` から `NodeViewModel` のツリーを作り直します (`TreeView.ItemsSource`)。展開状態は `NodeViewModel.IsExpanded` ⇔ `DataItem.IsOpen` (`FolderOpen` ビット) で双方向に同期し、保存されます。
  WPF の `TreeView` は `SelectedItem` を設定できないので、選択は `NodeViewModel.IsSelected` (⇔ `TreeViewItem.IsSelected`) で行います
- キー操作は `PreviewKeyDown` で横取り (Enter/Space/Tab/F1/F2 など)、絞り込みの開始は `PreviewTextInput` (IME・キーボード配列を考慮した文字が得られる)
- ドラッグ＆ドロップは WPF の `TreeView` に並び替えの機能がないので自前で行います。項目の上 1/4・下 1/4 で前後、フォルダの中央でフォルダの先頭に入れ、`DataTree.MoveTo` に反映します。ドロップ位置は `NodeViewModel.DropHint` で線・枠を表示します
- フォーカスを失ったら閉じる (`Deactivated`)。ダイアログ・メニュー表示中は `_modal` / `_menuOpen` で抑止
- 閉じるときは `Hide()` の後に `Dispatcher.BeginInvoke` で `AppController.OnPopupClosed` を呼び、ウィンドウが消えてから貼り付け先へフォーカスを戻します
- ダイアログは Fluent テーマ (`Application.ThemeMode="System"`) で表示します。WinUI にあって WPF にない部品は、プレースホルダー (`Placeholder`、Adorner で描画)・数値入力 (TextBox + 範囲の丸め)・色の選択 (Win32 の `ChooseColor`) で代用しています
