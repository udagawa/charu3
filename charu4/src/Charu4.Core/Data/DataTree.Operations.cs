using System.Text.RegularExpressions;

namespace Charu4.Core.Data;

/// <summary>検索対象 (旧 SERCH_KIND_*)。</summary>
public enum SearchKind { Title = 0, Text = 1, All = 2 }

/// <summary>検索方法 (旧 SERCH_LOGIC_*)。</summary>
public enum SearchLogic { And = 0, Or = 1 }

/// <summary>ツリー操作 (旧 CCharu3Tree のデータ処理部分)。</summary>
public sealed partial class DataTree
{
    public const int DefaultTitleLength = 32;
    public const string ClassHistoryFolderName = "階層履歴";
    public const string ImportFolderName = "インポート";

    // ================= 追加・削除・編集 =================

    /// <summary>
    /// データを追加 (旧 addData)。
    /// anchor=null: ルートの先頭 / asChild: anchor フォルダの先頭 / それ以外: anchor の直後。
    /// </summary>
    public DataItem Add(DataItem data, DataItem? anchor = null, bool asChild = false, bool newId = true)
    {
        if (newId || data.Id == 0)
        {
            data.Id = NewId();
        }

        if (string.IsNullOrEmpty(data.Title))
        {
            data.Title = MakeTitle(data.Data);
        }

        var now = Clock();
        data.Created = now;
        data.Updated = now;
        if (anchor is null)
        {
            Insert(data, null, 0);
        }
        else if (asChild)
        {
            Insert(data, anchor, 0);
        }
        else
        {
            Insert(data, anchor.Parent, SiblingsOf(anchor).IndexOf(anchor) + 1);
        }

        RaiseChanged();
        return data;
    }

    public DataItem AddFolder(DataItem? anchor, string name, bool asChild = false) =>
        Add(new DataItem { Kind = DataKind.Folder, Title = name }, anchor, asChild);

    /// <summary>項目を削除 (フォルダは子ごと)。</summary>
    public void Delete(DataItem item)
    {
        Detach(item);
        RaiseChanged();
    }

    // ---- 元に戻す (I11): ユーザーが削除した項目を Ctrl+Z で戻す ----

    public const int UndoLimit = 20;
    private readonly List<List<(DataItem Item, DataItem? Parent, int Index)>> _undo = new();

    public bool CanUndo => _undo.Count > 0;

    /// <summary>削除して元に戻せるようにする (ポップアップからの削除用)。</summary>
    public void DeleteUndoable(DataItem item)
    {
        PushUndo(new() { (item, item.Parent, SiblingsOf(item).IndexOf(item)) });
        Delete(item);
    }

    /// <summary>フォルダの中身を全削除して元に戻せるようにする。</summary>
    public void ClearFolderUndoable(DataItem folder)
    {
        if (folder.Children.Count == 0)
        {
            return;
        }
        PushUndo(folder.Children.Select((c, i) => (c, (DataItem?)folder, i)).ToList());
        ClearFolder(folder);
    }

    private void PushUndo(List<(DataItem, DataItem?, int)> entry)
    {
        _undo.Add(entry);
        if (_undo.Count > UndoLimit)
        {
            _undo.RemoveAt(0);
        }
    }

    /// <summary>最後の削除を元に戻す。戻した最初の項目を返す (無ければ null)。元の親も消えていればルートの末尾に戻す。</summary>
    public DataItem? Undo()
    {
        if (_undo.Count == 0)
        {
            return null;
        }
        var entry = _undo[^1];
        _undo.RemoveAt(_undo.Count - 1);
        foreach (var (item, parent, index) in entry)
        {
            if (parent is null || IsAttached(parent))
            {
                Insert(item, parent, index);
            }
            else
            {
                Insert(item, null, Roots.Count);
            }
        }
        RaiseChanged();
        return entry[0].Item;
    }

    /// <summary>ツリーにつながっているか。</summary>
    public bool IsAttached(DataItem item)
    {
        var top = item;
        while (top.Parent is not null)
        {
            top = top.Parent;
        }
        return Roots.Contains(top);
    }

    /// <summary>フォルダの中身を全削除 (旧 clearFolder)。</summary>
    public void ClearFolder(DataItem folder)
    {
        foreach (var c in folder.Children.ToList())
        {
            c.Parent = null;
        }

        folder.Children.Clear();
        RaiseChanged();
    }

    /// <summary>内容を更新 (旧 editData)。更新日時を設定。</summary>
    public void Edit(DataItem item, Action<DataItem> update)
    {
        update(item);
        item.Updated = Clock();
        RaiseChanged();
    }

    /// <summary>ワンタイム項目を削除、または lockInstead ならロック項目に変換 (旧 clearOneTime)。</summary>
    public void ClearOneTime(bool lockInstead = false)
    {
        foreach (var it in All().Where(i => i.IsOneTime).ToList())
        {
            if (lockInstead) { it.Kind = (it.Kind & ~DataKind.OneTime) | DataKind.Lock; it.Updated = Clock(); }
            else
            {
                Detach(it);
            }
        }
        RaiseChanged();
    }

    public void SetKind(DataItem item, DataKind dataKind)
    {
        if (!item.IsData)
        {
            return;
        }

        item.Kind = (item.Kind & ~DataKind.DataAll) | dataKind;
        item.Updated = Clock();
        RaiseChanged();
    }

    /// <summary>フォルダ以下を全て閉じる (旧 closeFolder)。</summary>
    public static void CloseAll(IEnumerable<DataItem> items)
    {
        foreach (var it in Walk(items))
        {
            if (it.IsFolder)
            {
                it.IsOpen = false;
            }
        }
    }

    // ================= 移動・コピー =================

    /// <summary>
    /// ドラッグ＆ドロップ移動 (旧 OnLButtonUp)。
    /// target が空フォルダなら中の先頭へ、それ以外は target の直後へ。自分の子孫には移動不可。
    /// </summary>
    public bool MoveByDrop(DataItem item, DataItem target)
    {
        if (item == target || IsAncestorOrSelf(item, target))
        {
            return false;
        }

        if (target.IsFolder && target.Children.Count == 0)
        {
            Insert(item, target, 0);
        }
        else
        {
            Detach(item);
            Insert(item, target.Parent, SiblingsOf(target).IndexOf(target) + 1);
        }
        item.Updated = Clock();
        RaiseChanged();
        return true;
    }

    /// <summary>parent の index 位置へ移動 (UI からの汎用移動)。</summary>
    public bool MoveTo(DataItem item, DataItem? parent, int index)
    {
        if (parent is not null && (IsAncestorOrSelf(item, parent) || !parent.IsFolder))
        {
            return false;
        }

        var list = ChildrenOf(parent);
        int cur = list.IndexOf(item);
        if (cur >= 0 && cur < index)
        {
            index--;
        }

        Insert(item, parent, index);
        RaiseChanged();
        return true;
    }

    /// <summary>項目 (フォルダは子孫ごと) を新しい ID で複製して anchor の直後 (asChild なら先頭) に追加。</summary>
    public DataItem PasteCopy(DataItem source, DataItem? anchor, bool asChild = false)
    {
        var copy = DeepClone(source);
        foreach (var it in Walk(new[] { copy }))
        {
            it.Id = NewId();
        }

        var now = Clock();
        foreach (var it in Walk(new[] { copy })) { it.Created = now; it.Updated = now; }
        if (anchor is null)
        {
            Insert(copy, null, 0);
        }
        else if (asChild)
        {
            Insert(copy, anchor, 0);
        }
        else
        {
            Insert(copy, anchor.Parent, SiblingsOf(anchor).IndexOf(anchor) + 1);
        }

        RaiseChanged();
        return copy;
    }

    public static DataItem DeepClone(DataItem src)
    {
        var c = src.CloneShallow();
        foreach (var ch in src.Children)
        {
            var cc = DeepClone(ch);
            cc.Parent = c;
            c.Children.Add(cc);
        }
        return c;
    }

    /// <summary>所属フォルダの先頭へ移動 (旧 moveFolderTop)。</summary>
    public void MoveToFolderTop(DataItem item)
    {
        Insert(item, item.Parent, 0);
        RaiseChanged();
    }

    // ================= 拡張マクロ (データ補助設定) =================

    /// <summary>自分または一番近い祖先で、指定キーを持つ項目を返す (旧 serchParentOption)。</summary>
    public static DataItem? FindOptionOwner(DataItem? item, string key)
    {
        for (var p = item; p is not null; p = p.Parent)
        {
            if (DataOptions.GetString(p.Macro, key) is not null)
            {
                return p;
            }
        }

        return null;
    }

    public static string? GetInheritedOption(DataItem? item, string key) =>
        FindOptionOwner(item, key) is { } owner ? DataOptions.GetString(owner.Macro, key) : null;

    // ================= ワンタイム / ストックモード =================

    /// <summary>
    /// ルート直下のワンタイム項目を取得 (旧 getOneTimeText)。
    /// fifoMode=2 (LIFO) なら最初 (= 最新)、それ以外は最後 (= 最古)。
    /// </summary>
    public DataItem? GetOneTimeItem(int fifoMode)
    {
        DataItem? ret = null;
        foreach (var it in Roots)
        {
            if (!it.IsOneTime)
            {
                continue;
            }

            ret = it;
            if (fifoMode == 2)
            {
                break;
            }
        }
        return ret;
    }

    /// <summary>ストックモードでコピーされたテキストをルート先頭にワンタイム項目として追加。</summary>
    public DataItem AddStock(string text) =>
        Add(new DataItem { Kind = DataKind.OneTime, Data = text, Icon = IconKind.Default });

    // ================= 履歴フォルダ =================

    /// <summary>
    /// クリップボードの内容を全履歴フォルダへ記録 (旧 addDataToRecordFolder)。
    /// </summary>
    /// <param name="text">新しいクリップボード文字列</param>
    /// <param name="previousClip">直前のクリップボード文字列 (重複チェック用)</param>
    /// <param name="recNumber">付番カウンタ (旧 RecNumber)。呼び出し後に更新される。</param>
    /// <summary>画像を履歴フォルダに追加 (I7)。png は PNG のバイト列、title は表示名 (例 "[画像] 800×600")。</summary>
    public void AddImageToHistoryFolders(byte[] png, string title, ref int recNumber)
    {
        AddToHistoryFolders("", "", ref recNumber, png, title);
    }

    public void AddToHistoryFolders(string text, string previousClip, ref int recNumber, byte[]? image = null, string? imageTitle = null)
    {
        int number = recNumber;
        int start = recNumber;
        foreach (var folder in All().Where(i => i.IsHistoryFolder).ToList())
        {
            var m = folder.Macro;
            bool dupCheck = DataOptions.GetInt(m, DataOptions.DuplicationCheck) > 0;
            if (dupCheck && image is null && previousClip == text)
            {
                continue;
            }

            if (start == number)
            {
                number++;
            }

            var data = new DataItem
            {
                Kind = DataOptions.GetInt(m, DataOptions.Lock) > 0 ? DataKind.Lock : DataKind.OneTime,
                Data = text,
                Image = image,
                Icon = image is null ? IconKind.Default : IconKind.Image,
            };

            // 同じ内容が既にあれば、それを消して先頭に追加し直す (ロック状態は引き継ぐ)
            if (DataOptions.GetInt(m, DataOptions.DuplicationMove) != 0)
            {
                var dups = image is null
                    ? Walk(folder.Children).Where(c => c.IsData && !c.IsImage && c.Data == text)
                    : Walk(folder.Children).Where(c => c.IsImage && c.Image.AsSpan().SequenceEqual(image));
                foreach (var dup in dups.ToList())
                {
                    if (!dup.IsOneTime)
                    {
                        data.Kind = DataKind.Lock;
                    }
                    var parent = dup.Parent;
                    Delete(dup);
                    if (parent is not null && parent != folder && parent.Title == ClassHistoryFolderName && parent.Children.Count == 0)
                    {
                        Delete(parent);
                    }
                }
            }
            int count = DataOptions.GetInt(m, DataOptions.Count);
            if (count <= 0)
            {
                count = 2;
            }

            int remain = count;
            DeleteExcessChildren(folder.Children, ref remain);

            int titleLen = DataOptions.GetInt(m, DataOptions.TitleLen);
            var title = imageTitle ?? (titleLen > 0 && titleLen < 256 ? MakeTitle(text, titleLen) : MakeTitle(text));
            data.Title = title;
            if (DataOptions.GetInt(m, DataOptions.Number) > 0)
            {
                data.Title = $"{start:00} : {title}";
                if (number > count)
                {
                    number = 0;
                }
            }
            int classCount = DataOptions.GetInt(m, DataOptions.ClassHistory);
            if (classCount > 0)
            {
                ClassHistory(folder, classCount);
            }

            Add(data, folder, asChild: true);
        }
        recNumber = number;
    }

    /// <summary>
    /// 上限を超えた古い履歴を削除 (旧 deleteExcessChildren)。
    /// 子孫を上から数え、残数が 1 以下になった以降の (子を持たない) 項目を削除する。
    /// </summary>
    private void DeleteExcessChildren(List<DataItem> siblings, ref int remain)
    {
        foreach (var it in siblings.ToList())
        {
            if (it.Children.Count > 0)
            {
                DeleteExcessChildren(it.Children, ref remain);
            }

            if (remain <= 1 && it.Children.Count == 0)
            {
                Detach(it);
            }
            else if (it.IsData)
            {
                remain--;
            }
        }
    }

    /// <summary>
    /// 階層履歴 (旧 classHistoryFolder)。履歴フォルダ直下のデータが n 件以上になったら、
    /// 最後のデータを「階層履歴」フォルダ (先頭のサブフォルダ、満杯なら新規作成) の先頭へ移す。
    /// </summary>
    private void ClassHistory(DataItem folder, int n)
    {
        int direct = folder.Children.Count(c => c.IsData);
        if (direct < n)
        {
            return;
        }

        var firstFolder = folder.Children.FirstOrDefault(c => c.IsFolder);
        if (firstFolder is null || CountData(firstFolder) >= n)
        {
            int idx = firstFolder is null ? folder.Children.Count : folder.Children.IndexOf(firstFolder);
            var nf = new DataItem { Id = NewId(), Kind = DataKind.Folder, Title = ClassHistoryFolderName, Created = Clock(), Updated = Clock() };
            Insert(nf, folder, idx);
            firstFolder = nf;
        }
        var last = folder.Children.LastOrDefault(c => c.IsData);
        if (last is not null)
        {
            Insert(last, firstFolder, 0);
        }
    }

    /// <summary>子孫のデータ数 (旧 getChildCount)。</summary>
    public static int CountData(DataItem folder, bool directOnly = false) =>
        directOnly ? folder.Children.Count(c => c.IsData) : Walk(folder.Children).Count(c => c.IsData);

    // ================= タイトル・アイコン =================

    private static readonly Regex Spaces = new(" {2,}", RegexOptions.Compiled);

    /// <summary>本文からタイトルを作る (旧 makeTitle)。</summary>
    public static string MakeTitle(string data, int length = DefaultTitleLength)
    {
        var s = data.Length > 256 ? data[..256] : data;
        s = s.Replace("　", "").Replace("\r\n", "").Replace("\r", "").Replace("\n", "").Replace("\t", " ");
        s = Spaces.Replace(s, " ").Trim();
        return s.Length > length ? s[..length] : s;
    }

    private static readonly string[] DateTokens =
        { "$Y", "$y", "$WG", "$WY", "$WH", "$WR", "$MM", "$M", "$D", "$ddd", "$dd", "$d", "$H", "$h", "$m", "$s", "$ampm", "$AMPM" };

    /// <summary>本文の内容からアイコン種別を判定 (旧 decideIcon)。該当なしは Default。</summary>
    public static IconKind DecideIcon(string data)
    {
        if (data.Contains("<charuCS>", StringComparison.Ordinal))
        {
            return IconKind.CSharp;
        }

        if (data.Contains("<charu2MACRO_KEY>") || data.Contains("<charuMACRO_KEY>"))
        {
            return IconKind.Key;
        }

        if (!(data.Contains("<charu2MACRO>") || data.Contains("<charuMACRO>")))
        {
            return IconKind.Default;
        }

        if (data.Contains("$PLUG-IN<"))
        {
            return IconKind.Plugin;
        }

        if (data.Contains("$SHELL<"))
        {
            return IconKind.Exe;
        }

        if (data.Contains("$RELATE<"))
        {
            return IconKind.Relate;
        }

        if (data.Contains("$SEL"))
        {
            return IconKind.Select;
        }

        if (data.Contains("$CLIP"))
        {
            return IconKind.Clip;
        }

        if (DateTokens.Any(t => data.Contains(t, StringComparison.Ordinal)))
        {
            return IconKind.Date;
        }

        return IconKind.Default;
    }

    /// <summary>全項目のアイコンを自動判定し直す (旧 allIconCheck)。</summary>
    public void DecideAllIcons()
    {
        foreach (var it in All().Where(i => i.IsData && !i.IsImage))
        {
            var icon = DecideIcon(it.Data);
            if (icon != it.Icon) { it.Icon = icon; it.Updated = Clock(); }
        }
        RaiseChanged();
    }

    // ================= 走査・検索 =================

    /// <summary>
    /// 開閉状態に関係なく深さ優先で次の項目 (末尾の次は最初の項目) (旧 getTrueNextItem)。
    /// item=null なら最初の項目。
    /// </summary>
    public DataItem? TrueNext(DataItem? item)
    {
        if (item is null)
        {
            return Roots.FirstOrDefault();
        }

        if (item.Children.Count > 0)
        {
            return item.Children[0];
        }

        for (var p = item; p is not null; p = p.Parent)
        {
            var sib = SiblingsOf(p);
            int i = sib.IndexOf(p);
            if (i >= 0 && i + 1 < sib.Count)
            {
                return sib[i + 1];
            }
        }
        return Roots.FirstOrDefault();
    }

    /// <summary>
    /// キーワード検索 (旧 serchItem)。start の次から一周して最初に一致した項目。
    /// キーワードは空白 (全角含む) 区切り。本文検索には拡張マクロも含む。
    /// </summary>
    public DataItem? Search(SearchKind kind, SearchLogic logic, string key, DataItem? start)
    {
        var keys = key.Replace('　', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (keys.Length == 0)
        {
            keys = new[] { "" };
        }

        start ??= Roots.FirstOrDefault();
        if (start is null)
        {
            return null;
        }

        bool Match(string target) => logic == SearchLogic.And
            ? keys.All(k => target.Contains(k, StringComparison.Ordinal))
            : keys.Any(k => target.Contains(k, StringComparison.Ordinal));

        var it = TrueNext(start);
        int guard = Count + 1;
        while (it is not null && guard-- > 0)
        {
            if ((kind is SearchKind.Title or SearchKind.All) && Match(it.Title))
            {
                return it;
            }

            if ((kind is SearchKind.Text or SearchKind.All) && Match(it.Data + it.Macro))
            {
                return it;
            }

            if (it == start)
            {
                break;
            }

            it = TrueNext(it);
        }
        return null;
    }

    /// <summary>タイトル前方一致検索 (クイックアクセス, 旧 serchTitle)。</summary>
    public DataItem? SearchTitlePrefix(DataItem? start, string prefix, bool ignoreCase)
    {
        start ??= Roots.FirstOrDefault();
        if (start is null)
        {
            return null;
        }

        var cmp = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        var it = TrueNext(start);
        int guard = Count + 1;
        while (it is not null && guard-- > 0)
        {
            if (it.Title.StartsWith(prefix, cmp))
            {
                return it;
            }

            if (it == start)
            {
                break;
            }

            it = TrueNext(it);
        }
        return null;
    }

    /// <summary>ルート直下までたどった最上位の祖先 (旧 serchMyRoots)。</summary>
    public static DataItem TopAncestor(DataItem item)
    {
        var p = item;
        while (p.Parent is not null)
        {
            p = p.Parent;
        }

        return p;
    }

    /// <summary>ホットキー/ダイレクトコピー設定を持つ項目を列挙。</summary>
    public IEnumerable<(DataItem Item, string OptionKey, string KeyText)> HotKeyItems()
    {
        foreach (var it in All())
        {
            if (DataOptions.GetString(it.Macro, DataOptions.HotKey) is { Length: > 0 } hk)
            {
                yield return (it, DataOptions.HotKey, hk);
            }

            if (DataOptions.GetString(it.Macro, DataOptions.DirectCopyKey) is { Length: > 0 } dk)
            {
                yield return (it, DataOptions.DirectCopyKey, dk);
            }
        }
    }

    /// <summary>
    /// インポート (旧 mergeTreeData)。asRoot ならルート末尾に展開、そうでなければ anchor の後ろに
    /// 「インポート」フォルダを作ってその中へ。
    /// </summary>
    public DataItem? Import(IReadOnlyList<FlatRecord> records, DataItem? anchor, bool asRoot)
    {
        if (records.Count == 0)
        {
            return null;
        }

        DataItem? parent = null;
        if (!asRoot)
        {
            parent = AddFolder(anchor, ImportFolderName);
        }

        var tops = AppendRecords(records, parent);
        RaiseChanged();
        return parent ?? tops.FirstOrDefault();
    }

    /// <summary>
    /// ポップアップの絞り込み (I8): タイトルと本文をあいまい一致で検索し、スコア順 (同点はツリー順) に返す。
    /// 対象はデータ項目のみ。タイトルの一致を本文より優先する。
    /// </summary>
    public List<DataItem> Filter(string query, int max = 200)
    {
        var q = FuzzyMatch.Normalize(query.Trim());
        if (q.Length == 0)
        {
            return new List<DataItem>();
        }
        var hits = new List<(DataItem Item, int Score, int Order)>();
        int order = 0;
        foreach (var it in All())
        {
            order++;
            if (!it.IsData)
            {
                continue;
            }
            int? title = FuzzyMatch.Score(q, it.Title);
            int? data = FuzzyMatch.Score(q, it.Data.Length > 2000 ? it.Data[..2000] : it.Data);
            int? best = title is { } t ? t * 2 : null;
            if (data is { } d && (best is null || d > best))
            {
                best = d;
            }
            if (best is { } b)
            {
                hits.Add((it, b, order));
            }
        }
        return hits.OrderByDescending(h => h.Score).ThenBy(h => h.Order).Take(max).Select(h => h.Item).ToList();
    }
}
