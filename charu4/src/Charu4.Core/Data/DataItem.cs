namespace Charu4.Core.Data;

/// <summary>ツリーの 1 項目 (旧 STRING_DATA)。</summary>
public sealed class DataItem
{
    public const int RootId = -1;

    public int Id { get; set; }
    public DataKind Kind { get; set; }
    public IconKind Icon { get; set; }
    public string Title { get; set; } = "";
    public string Data { get; set; } = "";
    /// <summary>拡張マクロ (Count=10 などの key=value 行)。</summary>
    public string Macro { get; set; } = "";
    /// <summary>画像の項目 (I7) なら PNG のバイト列。テキストの項目は null。</summary>
    public byte[]? Image { get; set; }
    public bool IsImage => Image is { Length: > 0 };
    public DateTime Created { get; set; }
    public DateTime Updated { get; set; }

    public DataItem? Parent { get; internal set; }
    public List<DataItem> Children { get; } = new();

    public bool IsFolder => (Kind & DataKind.FolderAll) != 0;
    public bool IsHistoryFolder => (Kind & DataKind.History) != 0;
    public bool IsData => (Kind & DataKind.DataAll) != 0;
    public bool IsOneTime => (Kind & DataKind.OneTime) != 0;
    public bool IsLock => (Kind & DataKind.Lock) != 0;

    public bool IsOpen
    {
        get => (Kind & DataKind.FolderOpen) != 0;
        set => Kind = value ? Kind | DataKind.FolderOpen : Kind & ~DataKind.FolderOpen;
    }

    public int ParentId => Parent?.Id ?? RootId;

    /// <summary>種別のうち Open フラグ以外の基本種別。</summary>
    public DataKind BaseKind => Kind & ~DataKind.FolderOpen;

    public DataItem CloneShallow() => new()
    {
        Id = Id, Kind = Kind, Icon = Icon, Title = Title, Data = Data, Macro = Macro,
        Created = Created, Updated = Updated, Image = Image,
    };

    public override string ToString() => $"{Id}:{Title}";
}
