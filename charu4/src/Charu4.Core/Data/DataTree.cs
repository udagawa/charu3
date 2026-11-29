namespace Charu4.Core.Data;

/// <summary>
/// データツリー本体。ルート直下の項目は <see cref="Roots"/>、子は <see cref="DataItem.Children"/>。
/// 並び順はリストの順序そのもの。
/// </summary>
public sealed partial class DataTree
{
    public List<DataItem> Roots { get; } = new();

    /// <summary>ID 採番の基準値 (旧 TreeID)。</summary>
    public int MaxId { get; set; }

    public Func<DateTime> Clock { get; set; } = () => DateTime.Now;

    /// <summary>ツリーの内容が変わったとき (UI 再描画用)。</summary>
    public event EventHandler? Changed;
    public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

    public IList<DataItem> SiblingsOf(DataItem item) => item.Parent?.Children ?? Roots;
    public IList<DataItem> ChildrenOf(DataItem? parent) => parent?.Children ?? Roots;

    /// <summary>深さ優先 (表示順) で全項目を列挙。</summary>
    public IEnumerable<DataItem> All() => Walk(Roots);

    public static IEnumerable<DataItem> Walk(IEnumerable<DataItem> items)
    {
        foreach (var it in items)
        {
            yield return it;
            foreach (var c in Walk(it.Children))
            {
                yield return c;
            }
        }
    }

    public int Count => All().Count();

    public DataItem? FindById(int id) => All().FirstOrDefault(i => i.Id == id);

    public bool ContainsId(int id) => All().Any(i => i.Id == id);

    public int NewId()
    {
        var ids = All().Select(i => i.Id).ToHashSet();
        MaxId++;
        while (ids.Contains(MaxId))
        {
            MaxId += 10;
        }

        return MaxId;
    }

    /// <summary>item を parent の index 位置に挿入 (parent=null でルート)。</summary>
    public void Insert(DataItem item, DataItem? parent, int index)
    {
        Detach(item);
        var list = ChildrenOf(parent);
        index = Math.Clamp(index, 0, list.Count);
        list.Insert(index, item);
        item.Parent = parent;
    }

    /// <summary>ツリーから切り離す (子はそのまま保持)。</summary>
    public void Detach(DataItem item)
    {
        if (item.Parent is not null)
        {
            item.Parent.Children.Remove(item);
        }
        else
        {
            Roots.Remove(item);
        }

        item.Parent = null;
    }

    /// <summary>a が b の祖先 (または同一) か。</summary>
    public static bool IsAncestorOrSelf(DataItem a, DataItem b)
    {
        for (var p = b; p is not null; p = p.Parent)
        {
            if (p == a)
            {
                return true;
            }
        }

        return false;
    }

    // ---------------- フラット形式との変換 ----------------

    /// <summary>
    /// フラットレコード (親 ID 方式) からツリーを構築。
    /// 重複 ID は採番し直し、親が見つからない項目はルートに置く。
    /// </summary>
    public static DataTree FromRecords(IEnumerable<FlatRecord> records, int maxIdSeed = 0)
    {
        var tree = new DataTree { MaxId = maxIdSeed };
        var list = records.ToList();
        tree.MaxId = Math.Max(tree.MaxId, list.Count == 0 ? 0 : list.Max(r => r.Id));
        tree.AppendRecords(list, null);
        return tree;
    }

    /// <summary>
    /// レコード群を parent 配下 (null ならルート) の末尾に追加する。インポート/マージ用。
    /// 既存 ID と衝突するものは新 ID を振る。追加されたトップレベル項目を返す。
    /// </summary>
    public List<DataItem> AppendRecords(IReadOnlyList<FlatRecord> records, DataItem? parent)
    {
        var used = All().Select(i => i.Id).ToHashSet();
        var map = new Dictionary<int, DataItem>();   // 旧ID -> 新Item (最初に出たもの)
        var items = new List<(FlatRecord rec, DataItem item)>();
        foreach (var r in records)
        {
            var item = new DataItem
            {
                Kind = r.Kind, Icon = r.Icon < IconKind.Default ? IconKind.Default : r.Icon,
                Title = r.Title, Data = r.Data, Macro = r.Macro, Image = r.Image is { Length: > 0 } ? r.Image : null,
                Created = r.Created, Updated = r.Updated < r.Created ? r.Created : r.Updated,
            };
            int id = r.Id;
            if (id == 0 || used.Contains(id))
            {
                MaxId = Math.Max(MaxId, used.Count == 0 ? 0 : used.Max());
                id = NewIdExcluding(used);
            }
            item.Id = id;
            used.Add(id);
            map.TryAdd(r.Id, item);
            items.Add((r, item));
        }
        var tops = new List<DataItem>();
        foreach (var (rec, item) in items)
        {
            DataItem? p = null;
            if (rec.ParentId != DataItem.RootId && map.TryGetValue(rec.ParentId, out var cand)
                && cand != item && cand.IsFolder && !IsAncestorOrSelf(item, cand))
            {
                p = cand;
            }

            if (p is null)
            {
                ChildrenOf(parent).Add(item);
                item.Parent = parent;
                tops.Add(item);
            }
            else
            {
                p.Children.Add(item);
                item.Parent = p;
            }
        }
        return tops;
    }

    private int NewIdExcluding(HashSet<int> used)
    {
        MaxId++;
        while (used.Contains(MaxId))
        {
            MaxId += 10;
        }

        return MaxId;
    }

    /// <summary>
    /// 保存用のフラットレコードに変換 (表示順)。
    /// <paramref name="forSave"/> が true ならワンタイム項目と ClearRec=yes フォルダの子は除外。
    /// </summary>
    public IEnumerable<FlatRecord> ToRecords(bool forSave = true) => ToRecords(Roots, forSave, null);

    public static IEnumerable<FlatRecord> ToRecords(IEnumerable<DataItem> items, bool forSave, int? overrideTopParent)
    {
        foreach (var it in items)
        {
            if (forSave && it.IsOneTime)
            {
                continue;
            }

            yield return new FlatRecord(it.Id, overrideTopParent ?? it.ParentId, it.Kind, it.Icon,
                it.Title, it.Data, it.Macro, it.Created, it.Updated, it.Image);
            if (forSave && DataOptions.GetInt(it.Macro, DataOptions.ClearRec) == 1)
            {
                continue;
            }

            foreach (var r in ToRecords(it.Children, forSave, null))
            {
                yield return r;
            }
        }
    }
}
