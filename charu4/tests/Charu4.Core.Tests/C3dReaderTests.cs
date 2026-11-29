using Charu4.Core.Data;
using Charu4.Core.Storage;
using Charu4.Migrate;

namespace Charu4.Core.Tests;

public class C3dReaderTests
{
    private static readonly DateTime T = new(2008, 5, 6, 7, 8, 9);
    private static FlatRecord[] Sample() => new[]
    {
        new FlatRecord(100, -1, DataKind.Folder | DataKind.FolderOpen, IconKind.Default, "定型文", "", "move=yes", T, T),
        new FlatRecord(101, 100, DataKind.Lock, IconKind.Date, "日付", "<charuMACRO>$Y/$M/$D</charuMACRO>", "", T, T.AddDays(1)),
        new FlatRecord(102, -1, DataKind.History, IconKind.Default, "履歴", "", "count=20", T, T),
    };

    [Theory]
    [InlineData(true, 4)]
    [InlineData(true, 8)]
    [InlineData(false, 4)]
    [InlineData(false, 8)]
    public void Read_AllVariants(bool unicode, int timeSize)
    {
        var bytes = C3dReader.Write(Sample(), unicode, timeSize);
        var recs = C3dReader.Read(bytes);
        Assert.Equal(Sample(), recs);
    }

    [Fact]
    public void Read_RejectsUnknownHeader()
    {
        Assert.Throws<C3dReader.C3dFormatException>(() => C3dReader.Read("NotCharuData!!"u8.ToArray()));
    }

    [Fact]
    public void Read_EmptyBody()
    {
        Assert.Empty(C3dReader.Read("Charu3Data1.1"u8.ToArray()));
    }
}
