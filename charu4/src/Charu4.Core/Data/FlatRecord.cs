namespace Charu4.Core.Data;

/// <summary>保存/読み込み用のフラットなレコード (親 ID で親子を表す)。</summary>
public sealed record FlatRecord(
    int Id, int ParentId, DataKind Kind, IconKind Icon,
    string Title, string Data, string Macro, DateTime Created, DateTime Updated,
    byte[]? Image = null);
