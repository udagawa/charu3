# 機能と実装の対応

マニュアルに書かれた各機能が、どのクラス・メソッドでどう実現されているかの対応表と、主要な処理の流れです。
パスは `charu4/src/` からの相対パスです。

## 対応表

| 機能 (マニュアル) | 実装 | 仕組み |
|---|---|---|
| 常駐・トレイアイコン | `Charu4.App/AppController.cs` `Start`, `Interop/TrayIcon.cs` | `DispatcherShutdownMode.OnExplicitShutdown` でウィンドウ無し常駐。`Shell_NotifyIcon` |
| 多重起動防止 | `Charu4.App/Program.cs` | ユーザー名入りの名前付き `Mutex` |
| ポップアップキー (`Alt+X`) | `AppController.RegisterHotKeys` → `OnHotKey(Popup)` | `RegisterHotKey`。表示中に押されたら `CancelPopup` |
| 表示位置 (キャレット/マウス/四隅/中央) | `AppController.GetPopupPos`, `Interop/FocusInfo.Capture` | `GetGUIThreadInfo` の `rcCaret` をスクリーン座標化。取れなければマウス位置。作業領域は `GetMonitorInfo` |
| 画面外補正・サイズの DPI 換算 | `Interop/ScreenHelper.Revise`, `PopupWindow.ScaleAt` | 常に作業領域内に補正 (キャレット位置は X -20 固定)。`GetDpiForMonitor` で 96dpi 基準のサイズを物理ピクセルへ |
| ツリー表示・展開状態の保持 | `Views/PopupWindow.xaml(.cs)`, `Views/NodeViewModel.cs` | `TreeView` + ViewModel。`IsExpanded` を `DataItem.IsOpen` に同期 (常に保持) |
| 選択位置の保持 | `PopupWindow.ShowPopup/Close`, `Charu4Settings.SelectId` | 閉じたときの選択 ID を設定ファイルに保存し、次回その項目を選択 |
| Enter/ダブルクリックで貼り付け | `PopupWindow.Enter` → `AppController.OnPopupClosed` → `PlayDataAsync` | 下の「貼り付けの流れ」 |
| `Shift+Enter` でコピーのみ | `AppController.OnPopupClosed` (`isPaste`) → `PlayDataAsync` | `Shift` 押下ならマクロ展開結果をクリップボードに入れるだけ |
| Space/Shift+↑↓/Shift+← の移動 | `PopupWindow.Tree_PreviewKeyDown` | 展開状態に従った表示順リスト (`VisibleNodes`) 上で移動 |
| 選択移動時の横スクロールの抑制 | `Views/TreeScroll` | `RequestBringIntoView` の横方向を差し替え、縦だけスクロールする。階層が深くて項目の先頭が見えないときだけ右に動かす |
| 複数貼り付け (チェック) | `PopupWindow.ToggleCheck`, `AppController.OnPopupClosed` | チェックモードで `CheckBox` を表示。決定時にチェック済みデータ項目を表示順で順次 `PlayDataAsync` |
| ドラッグ＆ドロップ | `PopupWindow.Tree_DragItemsCompleted`, `DataTree.Insert` | TreeView 標準の並び替え結果をモデルへ反映 |
| 右クリック/Alt メニュー | `PopupWindow.ShowMenu` | `MenuFlyout` を動的生成。Alt は自ウィンドウで KeyDown→KeyUp した場合のみ |
| 名前の変更 (F2) | `PopupWindow.Rename` | `Flyout` + `TextBox` |
| データ追加・編集 | `Views/DataEditWindow`, `DataTree.Add/Edit` | テンプレートは `Charu4Settings.MacroTemplates/DataMacroTemplates` |
| 編集画面の行の削除・移動 | `LineEditing` (Core), `Views/LineEditKeys` | 変わる範囲と操作後の選択を Core で計算し、1 回の「元に戻す」で戻る形で反映する |
| アイコン自動判定 | `DataTree.DecideIcon/DecideAllIcons` | 本文に含まれるマクロの種類で判定 (Charu3 `decideIcon` 互換 + C#) |
| ワンタイム項目 | `DataKind.OneTime`, `AppController.PlayDataAsync` | 貼り付け後に `Tree.Delete`。保存時は `ToRecords` で除外 |
| 履歴フォルダ | `AppController.OnClipboardUpdate` → `DataTree.AddToHistoryFolders` | 下の「クリップボード記録の流れ」 |
| 履歴の件数 (`Count=`) | `DataTree.DeleteExcessChildren` | 子孫を上から数え、残数が 1 以下になった以降の項目を削除 (Charu3 と同じアルゴリズム) |
| 履歴の最大サイズ | `AppController.OnClipboardUpdate` | `KeySettings.HistoryLimit` (アプリ別設定優先) × 1024 文字を超えたら記録しない |
| ストックモード | `AppController.ToggleStockMode/FifoPaste`, `DataTree.AddStock/GetOneTimeItem` | 下の「ストックモードの流れ」。常に FIFO、空になったら終了 |
| マクロ展開 | `Charu4.Core/Macro/MacroEngine.cs` | [アーキテクチャ](architecture.md#マクロエンジン) |
| キーマクロ | `MacroEngine.SplitKeyMacros`, `KeyMacro.Parse`, `InputSender.ExecKeyMacro` | テキストとキー操作に分割し、交互に貼り付け・`SendInput` |
| `$SEL` | `AppController.GetSelection`, `Interop/UiaSelection` | UI Automation の TextPattern (MTA スレッド、1 秒で打ち切り) で取得。取れなければクリップボードを空にしてコピーキーを送り、コピー待ちの間隔で最大 6 回、シーケンス番号が変わるまで待って取得。**`$SEL` (または `Sel` を使う `<charuCS>`) を含む項目のときだけ** 実行 (`NeedsSelection`) |
| `$SHELL` / `$RELATE` | `AppController.RunCommand/ShellOpen` (`IMacroHost`) | `Process.Start` (`WaitForInputIdle`) / `UseShellExecute` |
| C# マクロ | `Charu4.Scripting/CSharpMacroRunner.cs`, `ScriptGlobals.cs` | Roslyn Scripting。ハッシュでキャッシュ、5 秒タイムアウト (`// charu4: timeout=秒` で最長 10 分)、Esc は `Cancel` トークンで伝える |
| マクロの非同期実行 | `AppController.RunMacroAsync/FinishMacro/SetBusy/CancelMacro`, `PlayDataAsync` | C#・`$SHELL`・プラグインを含む項目は `Task.Run` で展開し、完了を `DispatcherQueue` で UI に戻す。0.5 秒でトレイを実行中アイコンに、Esc (一時ホットキー) で中止。フォーカスが他アプリに移ったら貼り付け中止 |
| `$PLUG-IN<>` (プラグイン) | `MacroEngine.ExpandPlugins`, `Scripting/CSharpPluginResolver`, `Core/Plugins/Macro/*Plugin.cs` | [アーキテクチャ](architecture.md#プラグイン-plug-in)。組み込みは input / repDic / convText / URLencode / postMsg。countText などは `samples/plugins/*.csx` |
| 入力プラグイン | `InputPlugin` → `IPluginHost.InputBox` → `Interop/InputBox` | Win32 ダイアログ。貼り付け前にフォーカスを戻す (`PlayDataAsync`) |
| C# プラグイン (`.csx`) | `CSharpPluginResolver.FindScript`, `CSharpMacroRunner.RunFile` | 引数は `ScriptGlobals.Arg` |
| C# 検証ボタン | `DataEditWindow.ValidateButton_Click` → `CSharpMacroRunner.Validate` | コンパイルのみ行い診断を表示 |
| 拡張マクロの継承 | `DataTree.FindOptionOwner/GetInheritedOption`, `DataOptions` | 自分→親→…と最初にキーを持つ項目の値を採用 |
| `Move=yes` | `AppController.PlayDataAsync` → `DataTree.MoveToFolderTop` | |
| `BeforKey=` / `AfterKey=` | `AppController.ExecData` | 貼り付けの前後に `InputSender.ExecKeyMacro` |
| 項目ホットキー `HotKey=` | `AppController.SetAppendHotKeys/PlayHotItem` | ID 100 + n で `RegisterHotKey`。フォルダならそのフォルダを開いてポップアップ |
| ダイレクトコピー `DirectCopyKey=` | `AppController.PlayHotItem` | 選択文字列を取得し、項目の本文を置換 / フォルダに追加 |
| `Macro=no` | `AppController.PlayDataAsync` → `MacroEngine.Expand(macroName)` | |
| アプリごとのキー設定 | `KeySettings.Resolve/ResolveAll`, `AppController.UpdateKeySet` | 前面ウィンドウのタイトルで一致判定。ストックモード中はタイマー 606 で追従 |
| 送信方法 (キー/メッセージ) | `AppController.PasteText/GetSelection`, `InputSender` | `SendInput` / `PostMessage(WM_PASTE 等)` |
| クリップボードを元に戻す | `ClipboardService.Snapshot/Restore`, `Interop/ClipboardSnapshot`, `AppController.PlayDataAsync` (`ToClipboard=false`) | 全形式 (HGLOBAL と EMF) を退避して戻す。GDI ハンドル形式と自動生成の CF_TEXT は除外。合計 64 MB 超はテキストのみ。履歴に残さない印は、中身なし (NULL) で退避できないものも付け直す (`MarkSensitive`) |
| 画像の履歴 | `AppController.RecordImageAsync/ExecImage`, `Interop/ImageCodec`, `ClipboardService.TryGetImage/SetImage`, `DataTree.AddImageToHistoryFolders` | テキストが無いときだけ PNG / CF_DIBV5 / CF_DIB を読み PNG で保存。貼り付けは CF_DIB + PNG |
| 自動保存 | `AppController.ScheduleSave` (タイマー 608), `SaveData` | 変更の 3 秒後にまとめて DuckDB へ保存 |
| データ切り替え・バックアップ・インポート/エクスポート | `AppController.SwitchDataFile/ExportAll/ExportItem/ImportFile`, `DataImporter`, `DataTree.Import` | `.duckdb` のみ。それ以外は `DataImporter.MigrateToolName` を案内 |
| Charu3 からの移行 | `Charu4.Migrate/Program.cs`, `C3dReader`, `Legacy`, `Core/Storage/DataImporter.Migrate` | 本体には入れない。`Legacy.ConvertIni` で Charu3.ini を Charu4.toml に変換、`Legacy.UpgradeRecords` で `$WR` の置き換えと削った機能の警告 |
| 他ソフト形式の移行 | `Charu4.Migrate/Formats/*Format.cs`, `FormatRegistry` | 本体には入れない。本体で未対応形式を開くと `DataImporter.MigrateToolName` を案内 |
| クリップボードの所有者の応答待ち | `ClipboardService.WaitOwnerReady` (`Open` の前) | 所有者 (他のスレッドのウィンドウ) に `WM_NULL` を `SendMessageTimeout` (最大 1 秒、応答なしのアプリは待たない) し、応答しなければ開かない (その回は記録しない)。開いたまま遅延レンダリングの `GetClipboardData` で所有者を待つと、WPF のアプリ (SourceTree など) のコピーとお互いを待ち合って固まるため。Charu3 の `WordBug` (150ms 待ってから読む) の代わり (決め打ちの待ち時間ではなく、所有者が応答できるまで待つ) |
| 翻訳 | `PopupWindow.TryStartTranslate`, `TranslateView`, `AppController.GetTranslation/PlayTranslation`, `Core/Translation` | `claude -p` に JSON で渡し、番号で対応させて受け取る (`ClaudeTranslator`)。行の状態は `TranslationSession`、訳は `TranslationCache` (メモリに 100 件)。貼り付けはマクロを展開せず、`Snapshot/Restore` でクリップボードを戻す |
| 履歴除外 (パスワードマネージャー) | `ClipboardService.TryGetText(out, out sensitive)` → `AppController.OnClipboardUpdate` | `ExcludeClipboardContentFromMonitorProcessing` 等があれば記録しない |
| 取り込み時の確認 | `Macro/ActiveContentScanner`, `AppController.ConfirmActiveContent` | `<charuCS>` `$SHELL` `$RELATE` `$PLUG-IN` を数えて確認 |
| プラグインのファイル制限 | `PluginContext.FindFile/IsSafeRelativePath`, `CSharpPluginResolver.FindScript` | 絶対パス・UNC・`..` を拒否。`.csx` は名前だけで探す |
| DuckDB の制限 | `DuckDbDataStore.Open` | 拡張機能の自動ロードと外部アクセスを無効化 |
| ポップアップの絞り込み | `PopupWindow.StartFilter/FilterBox_*`, `DataTree.Filter`, `Data/FuzzyMatch` | NFKC + 小文字 + ひらがな→カタカナで正規化し、部分一致 > 順序一致でスコア。タイトルは 2 倍 |
| 拡張マクロの検査 | `Data/DataOptionValidator`, `DataEditWindow.UpdateMacroWarnings` | 既知キー表 (値の種類・履歴フォルダ専用) で検査、編集距離 2 以内で候補を提案 |
| 設定画面 | `Views/SettingsWindow.cs` | `Charu4Settings.Clone()` を編集し OK で差し替え、ホットキー・タイマーを再登録 |
| Windows 起動時に起動 | `SettingsWindow.SetStartup` | `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` |
| デバッグログ | `Charu4.App/Log.cs` | UTF-8 で設定フォルダに追記 |

## Charu3 から削った機能

使う人が少なく保守の負担になる機能は移植していません。`charu4-migrate` (`Charu4.Migrate/Legacy.cs`) が、移行元で使っていれば警告します。

| 機能 | Charu4 での扱い |
|---|---|
| 修飾キー 2 度押し (`PopupKeyDC` `FifoKeyDC`、`HotKey=alt*2`) | 廃止 (`KeyboardHook` を削除)。`DataOptionValidator` が警告 |
| 画面の隅でポップアップ (`CornerPopup`) | 廃止 |
| 検索ダイアログ (F3 / Shift+F3、`SerchKind` など) | 廃止 (`SearchWindow` を削除)。絞り込みで代替 |
| クイックアクセス (`QuickEnter` `QuickTime` など) | 廃止。文字入力は常に絞り込み |
| IME オフ (`AutoImeOff`) | 廃止 |
| 効果音 (`CopySound` `PasteSound`) | 廃止 |
| キー送信「Charu2Pro 互換」 | 廃止。移行ツールがキー送信に変換して警告 |
| ストックモードの設定 (`FifoSW` `NoClear` `AllClearOff` `OffClear`) | 固定 (FIFO・クリップボードを空にしない・空になったら終了・ワンタイム項目を残す) |
| ポップアップの設定 (`SingleExpand` `HoldFolder` `ReviseOutOfDesktop` `CaretHoseiX/Y`) | 固定 (開閉状態は保持、画面外は補正、X -20 / Y 0) |
| `WordBug` (クリップボードを 150ms 待ってから読む) | 廃止。決め打ちの待ち時間では相手の処理が長いと足りないので、クリップボードを開く前に所有者の応答を待つ方法 (`ClipboardService.WaitOwnerReady`) に置き換えた。Word でもこれで問題ないはず |
| `SelfDiagnosisTime` `CopyWaitCount` `PasteWaitCount` `ToolTip` `ToolTipTime` 半透明・アイコンスキンなど | 廃止 (選択文字列の取得はコピー待ちの間隔で最大 6 回確認) |
| 拡張マクロ `Number=` `TitleLen=` `ClassHistory=` `DuplicationCheck=` | 廃止。`DataOptionValidator` が「廃止しました (無視されます)」と警告 |
| `$WR` / `$WH` | 廃止。移行ツールが `$WR` → `$WY` に置き換え |
| プラグイン `countText` `addBR` `addQuotation` `seline` | `samples/plugins/*.csx` に移動 |
| `convText` の 16 進・コメント削除・HTML・uudecode・quoted-printable・MIME など | 廃止 (`ConvTextPlugin.IsRemoved`) |
| 起動時の `Charu3.ini` / `.c3d` の取り込み | 本体から削除し、移行ツールに一本化 |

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
    B -- no --> W{クリップボードの所有者が応答する?<br/>最大 1 秒待つ}
    W -- no --> X
    W -- yes --> C[CF_UNICODETEXT を取得]
    C --> D{空 or 最大サイズ超過?}
    D -- yes --> X
    D -- no --> E{ストックモード?}
    E -- yes --> F{重複チェック}
    F -- 新規 --> G[ルート先頭にワンタイム項目を追加]
    F -- 重複 --> H
    E -- no --> H[全履歴フォルダについて<br/>AddToHistoryFolders]
    G --> H
    H --> I[件数超過分の削除 / タイトル生成]
    I --> J[3 秒後に保存を予約<br/>ポップアップ表示中なら再描画]
```

## ストックモードの流れ

```mermaid
sequenceDiagram
    actor U as ユーザー
    participant C as AppController
    participant T as 貼り付け先
    U->>C: トレイメニュー (またはストックモードキー) → ToggleStockMode
    C->>C: 貼り付けキー (Ctrl+V) を RegisterHotKey、監視タイマー開始、トレイアイコン変更
    U->>T: Ctrl+C を繰り返す
    T-->>C: WM_CLIPBOARDUPDATE → ワンタイム項目として蓄積
    U->>C: Ctrl+V (Charu4 が横取り)
    C->>C: 貼り付けキーのホットキーを一時解除 (自己ループ防止)
    C->>C: 最古のワンタイム項目を取り出して削除
    C->>C: クリップボードにセット
    C->>T: 貼り付けキーを送信
    C->>C: ホットキー再登録、項目が無くなればストックモード終了
```
