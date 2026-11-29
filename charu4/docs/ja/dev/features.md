# 機能と実装の対応

マニュアルに書かれた各機能が、どのクラス・メソッドでどう実現されているかの対応表と、主要な処理の流れです。
パスは `charu4/src/` からの相対パスです。

## 対応表

| 機能 (マニュアル) | 実装 | 仕組み |
|---|---|---|
| 常駐・トレイアイコン | `Charu4.App/AppController.cs` `Start`, `Interop/TrayIcon.cs` | `DispatcherShutdownMode.OnExplicitShutdown` でウィンドウ無し常駐。`Shell_NotifyIcon` |
| 多重起動防止 | `Charu4.App/Program.cs` | ユーザー名入りの名前付き `Mutex` |
| ポップアップキー (`Alt+X`) | `AppController.RegisterHotKeys` → `OnHotKey(Popup)` | `RegisterHotKey`。表示中に押されたら `CancelPopup` |
| 修飾キー 2 度押し | `Interop/KeyboardHook.cs`, `AppController.OnModifierTapped` | 低レベルフックで「修飾キーだけ押して離した」を検出し、間隔が設定値以内なら 2 回目でホットキー扱い。`LLKHF_INJECTED` の自己入力は無視 |
| 表示位置 (キャレット/マウス/四隅/中央) | `AppController.GetPopupPos`, `Interop/FocusInfo.Capture` | `GetGUIThreadInfo` の `rcCaret` をスクリーン座標化。取れなければマウス位置。作業領域は `GetMonitorInfo` |
| 画面外補正・サイズの DPI 換算 | `Interop/ScreenHelper.Revise`, `PopupWindow.ScaleAt` | `GetDpiForMonitor` で 96dpi 基準のサイズを物理ピクセルへ |
| 画面の隅でポップアップ | `AppController.CornerPopup` (タイマー 607) | 一定間隔でカーソル位置を調べ、2 回連続で隅にいたら表示 |
| ツリー表示・展開状態の保持 | `Views/PopupWindow.xaml(.cs)`, `Views/NodeViewModel.cs` | `TreeView` + ViewModel。`IsExpanded` を `DataItem.IsOpen` に同期 |
| 選択位置の保持 | `PopupWindow.ShowPopup/Close`, `Charu4Settings.SelectId` | 閉じたときの選択 ID を ini に保存し、次回その項目を選択 |
| Enter/ダブルクリックで貼り付け | `PopupWindow.Enter` → `AppController.OnPopupClosed` → `PlayData` | 下の「貼り付けの流れ」 |
| `Shift+Enter` でコピーのみ | `AppController.OnPopupClosed` (`isPaste`) → `PlayData` | `Shift` 押下ならマクロ展開結果をクリップボードに入れるだけ |
| Space/Shift+↑↓/Shift+← の移動 | `PopupWindow.Tree_PreviewKeyDown` | 展開状態に従った表示順リスト (`Visible`) 上で移動 |
| クイックアクセス | `PopupWindow.Tree_CharacterReceived`, `DataTree.SearchTitlePrefix` | 入力間隔が `QuickTime` 以内なら文字列を連結して前方一致検索。`QuickEnter` ならタイマーで決定 |
| 複数貼り付け (チェック) | `PopupWindow.ToggleCheck`, `AppController.OnPopupClosed` | チェックモードで `CheckBox` を表示。決定時にチェック済みデータ項目を表示順で順次 `PlayData` |
| ドラッグ＆ドロップ | `PopupWindow.Tree_DragItemsCompleted`, `DataTree.Insert` | TreeView 標準の並び替え結果をモデルへ反映 |
| 右クリック/Alt メニュー | `PopupWindow.ShowMenu` | `MenuFlyout` を動的生成。Alt は自ウィンドウで KeyDown→KeyUp した場合のみ |
| 名前の変更 (F2) | `PopupWindow.Rename` | `Flyout` + `TextBox` |
| 検索 (F3 / Shift+F3) | `Views/SearchWindow`, `DataTree.Search` | 空白区切り AND/OR。開閉状態に関係ない深さ優先順 (`TrueNext`) で一周 |
| データ追加・編集 | `Views/DataEditWindow`, `DataTree.Add/Edit` | テンプレートは `Charu4Settings.MacroTemplates/DataMacroTemplates` |
| アイコン自動判定 | `DataTree.DecideIcon/DecideAllIcons` | 本文に含まれるマクロの種類で判定 (Charu3 `decideIcon` 互換 + C#) |
| ワンタイム項目 | `DataKind.OneTime`, `AppController.PlayData` | 貼り付け後に `Tree.Delete`。保存時は `ToRecords` で除外 |
| 履歴フォルダ | `AppController.OnClipboardUpdate` → `DataTree.AddToHistoryFolders` | 下の「クリップボード記録の流れ」 |
| 階層履歴 (`ClassHistory=`) | `DataTree.ClassHistory` | 直下のデータが n 件以上になったら最後の項目を「階層履歴」サブフォルダの先頭へ |
| 履歴の件数 (`Count=`) | `DataTree.DeleteExcessChildren` | 子孫を上から数え、残数が 1 以下になった以降の項目を削除 (Charu3 と同じアルゴリズム) |
| 履歴の最大サイズ | `AppController.OnClipboardUpdate` | `KeySettings.HistoryLimit` (アプリ別設定優先) × 1024 文字を超えたら記録しない |
| ストックモード | `AppController.ToggleStockMode/FifoPaste`, `DataTree.AddStock/GetOneTimeItem` | 下の「ストックモードの流れ」 |
| マクロ展開 | `Charu4.Core/Macro/MacroEngine.cs` | [アーキテクチャ](architecture.md#マクロエンジン) |
| キーマクロ | `MacroEngine.SplitKeyMacros`, `KeyMacro.Parse`, `InputSender.ExecKeyMacro` | テキストとキー操作に分割し、交互に貼り付け・`SendInput` |
| `$SEL` | `AppController.GetSelection`, `Interop/UiaSelection` | UI Automation の TextPattern (MTA スレッド、1 秒で打ち切り) で取得。取れなければクリップボードを空にしてコピーキーを送り、シーケンス番号が変わるまで待って取得。**`$SEL` を含む項目のときだけ** 実行 |
| `$SHELL` / `$RELATE` | `AppController.RunCommand/ShellOpen` (`IMacroHost`) | `Process.Start` (`WaitForInputIdle`) / `UseShellExecute` |
| C# マクロ | `Charu4.Scripting/CSharpMacroRunner.cs`, `ScriptGlobals.cs` | Roslyn Scripting。ハッシュでキャッシュ、5 秒タイムアウト (`// charu4: timeout=秒` で最長 10 分)、Esc は `Cancel` トークンで伝える |
| マクロの非同期実行 | `AppController.RunMacroAsync/FinishMacro/SetBusy/CancelMacro`, `PlayDataAsync` | C#・`$SHELL`・プラグインを含む項目は `Task.Run` で展開し、完了を `DispatcherQueue` で UI に戻す。0.5 秒でトレイを実行中アイコンに、Esc (一時ホットキー) で中止。フォーカスが他アプリに移ったら貼り付け中止 |
| `$PLUG-IN<>` (プラグイン) | `MacroEngine.ExpandPlugins`, `Scripting/CSharpPluginResolver`, `Core/Plugins/Macro/*Plugin.cs` | [アーキテクチャ](architecture.md#プラグイン-plug-in) |
| 入力プラグイン | `InputPlugin` → `IPluginHost.InputBox` → `Interop/InputBox` | Win32 ダイアログ。貼り付け前にフォーカスを戻す (`PlayData`) |
| C# プラグイン (`.csx`) | `CSharpPluginResolver.FindScript`, `CSharpMacroRunner.RunFile` | 引数は `ScriptGlobals.Arg` |
| C# 検証ボタン | `DataEditWindow.ValidateButton_Click` → `CSharpMacroRunner.Validate` | コンパイルのみ行い診断を表示 |
| 拡張マクロの継承 | `DataTree.FindOptionOwner/GetInheritedOption`, `DataOptions` | 自分→親→…と最初にキーを持つ項目の値を採用 |
| `Move=yes` | `AppController.PlayData` → `DataTree.MoveToFolderTop` | |
| `BeforKey=` / `AfterKey=` | `AppController.ExecData` | 貼り付けの前後に `InputSender.ExecKeyMacro` |
| 項目ホットキー `HotKey=` | `AppController.SetAppendHotKeys/PlayHotItem` | ID 100 + n で `RegisterHotKey`。フォルダならそのフォルダを開いてポップアップ |
| ダイレクトコピー `DirectCopyKey=` | `AppController.PlayHotItem` | 選択文字列を取得し、項目の本文を置換 / フォルダに追加 |
| `Macro=no` | `AppController.PlayData` → `MacroEngine.Expand(macroName)` | |
| アプリごとのキー設定 | `KeySettings.Resolve/ResolveAll`, `AppController.UpdateKeySet` | 前面ウィンドウのタイトルで一致判定。ストックモード中はタイマー 606 で追従 |
| 送信方法 (キー/Charu2Pro/メッセージ) | `AppController.PasteText/GetSelection`, `InputSender` | `SendInput` (拡張キーフラグ有/無) / `PostMessage(WM_PASTE 等)` |
| クリップボードを元に戻す | `ClipboardService.Snapshot/Restore`, `Interop/ClipboardSnapshot`, `AppController.PlayData` (`ToClipboard=false`) | 全形式 (HGLOBAL と EMF) を退避して戻す。GDI ハンドル形式と自動生成の CF_TEXT は除外。合計 64 MB 超はテキストのみ |
| 画像の履歴 | `AppController.RecordImageAsync/ExecImage`, `Interop/ImageCodec`, `ClipboardService.TryGetImage/SetImage`, `DataTree.AddImageToHistoryFolders` | テキストが無いときだけ PNG / CF_DIBV5 / CF_DIB を読み PNG で保存。貼り付けは CF_DIB + PNG |
| クリップボード監視の再設定 | タイマー 605 → `ClipboardService.Reset` | リスナーを外して付け直す |
| IME オフ | `AppController.PopupTree/OnPopupClosed`, `Interop/Ime` | ポップアップの IME を閉じ、閉じるときに戻す |
| 自動保存 | `AppController.ScheduleSave` (タイマー 608), `SaveData` | 変更の 3 秒後にまとめて DuckDB へ保存 |
| データ切り替え・バックアップ・インポート/エクスポート | `AppController.SwitchDataFile/ExportAll/ExportItem/ImportFile`, `DataImporter`, `DataTree.Import` | `.c3d` は `C3dReader` で読み込み |
| Charu3 からの移行 | `AppController.LoadData/FindLegacyData`, `Storage/DataImporter.Migrate`, `Charu4.Migrate` | |
| 他ソフト形式の移行 | `Charu4.Migrate/Formats/*Format.cs`, `FormatRegistry` | 本体には入れない。本体で未対応形式を開くと `DataImporter.MigrateToolName` を案内 |
| 履歴除外 (パスワードマネージャー) | `ClipboardService.TryGetText(out, out sensitive)` → `AppController.OnClipboardUpdate` | `ExcludeClipboardContentFromMonitorProcessing` 等があれば記録しない |
| 取り込み時の確認 | `Macro/ActiveContentScanner`, `AppController.ConfirmActiveContent` | `<charuCS>` `$SHELL` `$RELATE` `$PLUG-IN` を数えて確認 |
| プラグインのファイル制限 | `PluginContext.FindFile/IsSafeRelativePath`, `CSharpPluginResolver.FindScript` | 絶対パス・UNC・`..` を拒否。`.csx` は名前だけで探す |
| DuckDB の制限 | `DuckDbDataStore.Open` | 拡張機能の自動ロードと外部アクセスを無効化 |
| ポップアップの絞り込み | `PopupWindow.StartFilter/FilterBox_*`, `DataTree.Filter`, `Data/FuzzyMatch` | NFKC + 小文字 + ひらがな→カタカナで正規化し、部分一致 > 順序一致でスコア。タイトルは 2 倍 |
| 拡張マクロの検査 | `Data/DataOptionValidator`, `DataEditWindow.UpdateMacroWarnings` | 既知キー表 (値の種類・履歴フォルダ専用) で検査、編集距離 2 以内で候補を提案 |
| 設定画面 | `Views/SettingsWindow.cs` | `Charu4Settings.Clone()` を編集し OK で差し替え、ホットキー・タイマーを再登録 |
| Windows 起動時に起動 | `SettingsWindow.SetStartup` | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` |
| デバッグログ | `Charu4.App/Log.cs` | UTF-8 で設定フォルダに追記 |

## 貼り付けの流れ

```mermaid
sequenceDiagram
    actor U as ユーザー
    participant T as 貼り付け先アプリ
    participant C as AppController
    participant P as PopupWindow
    participant M as MacroEngine
    U->>C: Alt+X (WM_HOTKEY)
    C->>C: FocusInfo.Capture (前面ウィンドウ・フォーカス・キャレット)
    C->>C: Phase=Popup、項目ホットキー解除
    C->>P: ShowPopup(位置, サイズ)
    U->>P: 項目を選んで Enter
    P->>P: Hide
    P-->>C: OnPopupClosed(Ok, 選択項目) [DispatcherQueue 経由]
    C->>C: Phase=Lock、修飾キーが離されるまで待つ
    C->>C: クリップボード退避、キー設定をタイトルで解決
    C->>T: FocusInfo.Restore (前面化・フォーカス復帰)
    opt 本文に $SEL がある
        C->>T: コピーキー送信 → 選択文字列取得
    end
    C->>M: Expand(本文, Sel, Clip, …)
    M-->>C: 展開後テキスト
    loop SplitKeyMacros の各部分
        C->>C: クリップボードにテキストをセット
        C->>T: 貼り付けキー送信 (SendInput) + 待ち
        C->>T: キーマクロ送信
    end
    C->>C: クリップボードを戻す (設定による)、Move/ワンタイム削除
    C->>C: 自分のクリップボード変更をマーク、DuckDB 保存
    C->>C: 項目ホットキー再登録、Phase=Idle
```

## クリップボード記録の流れ

```mermaid
flowchart TD
    A[WM_CLIPBOARDUPDATE] --> B{シーケンス番号 <= 自分の変更?<br/>または Phase != Idle}
    B -- yes --> X[無視]
    B -- no --> C[CF_UNICODETEXT を取得]
    C --> D{空 or 最大サイズ超過?}
    D -- yes --> X
    D -- no --> E{ストックモード?}
    E -- yes --> F{重複チェック}
    F -- 新規 --> G[ルート先頭にワンタイム項目を追加<br/>効果音]
    F -- 重複 --> H
    E -- no --> H[全履歴フォルダについて<br/>AddToHistoryFolders]
    G --> H
    H --> I[件数超過分の削除 / 階層履歴 / 付番 / タイトル生成]
    I --> J[3 秒後に保存を予約<br/>ポップアップ表示中なら再描画]
```

## ストックモードの流れ

```mermaid
sequenceDiagram
    actor U as ユーザー
    participant C as AppController
    participant T as 貼り付け先
    U->>C: Ctrl+無変換 → ToggleStockMode
    C->>C: 貼り付けキー (Ctrl+V) を RegisterHotKey、監視タイマー開始、トレイアイコン変更
    U->>T: Ctrl+C を繰り返す
    T-->>C: WM_CLIPBOARDUPDATE → ワンタイム項目として蓄積
    U->>C: Ctrl+V (Charu4 が横取り)
    C->>C: 貼り付けキーのホットキーを一時解除 (自己ループ防止)
    C->>C: FIFO なら最古 / LIFO なら最新のワンタイム項目を取り出して削除
    C->>C: クリップボードにセット
    C->>T: 貼り付けキーを送信
    C->>C: ホットキー再登録、項目が無くなればストックモード終了
```
