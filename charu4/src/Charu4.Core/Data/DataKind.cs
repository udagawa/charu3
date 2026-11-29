namespace Charu4.Core.Data;

/// <summary>データ種別 (旧 KIND_*)。ファイル/DB 上の値は互換。</summary>
[Flags]
public enum DataKind : byte
{
    None = 0,
    OneTime = 0x01,   // ワンタイム項目
    Lock = 0x02,      // ロック (通常) 項目
    Folder = 0x04,    // フォルダ
    History = 0x08,   // 履歴フォルダ (旧 RIREKI)
    FolderOpen = 0x10,// フォルダが開いている

    DataAll = OneTime | Lock,
    FolderAll = Folder | History,
}

/// <summary>アイコン種別 (旧 KIND_DEFAULT..KIND_KEY)。</summary>
public enum IconKind : sbyte
{
    Default = 0,
    Date = 1,
    Exe = 2,
    Relate = 3,
    Select = 4,
    Clip = 5,
    Plugin = 6,
    Key = 7,
    CSharp = 8,
    /// <summary>画像の履歴 (I7)。</summary>
    Image = 9,
}
