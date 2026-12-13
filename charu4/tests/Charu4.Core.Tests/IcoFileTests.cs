using Charu4.Core.Imaging;

namespace Charu4.Core.Tests;

public class IcoFileTests
{
    /// <summary>(幅, ビット数) の画像を並べた .ico。各画像の中身は 4 バイトで、先頭 1 バイトにエントリの番号を入れる。</summary>
    private static byte[] Ico(params (int Width, int Bits)[] images)
    {
        var data = new List<byte> { 0, 0, 1, 0, (byte)images.Length, 0 };
        int offset = 6 + 16 * images.Length;
        foreach (var (w, bits) in images)
        {
            data.AddRange(new byte[] { (byte)(w == 256 ? 0 : w), (byte)(w == 256 ? 0 : w), 0, 0, 1, 0, (byte)bits, 0 });
            data.AddRange(BitConverter.GetBytes(4));
            data.AddRange(BitConverter.GetBytes(offset));
            offset += 4;
        }
        for (int i = 0; i < images.Length; i++)
        {
            data.AddRange(new byte[] { (byte)i, 0, 0, 0 });
        }
        return data.ToArray();
    }

    private static int Selected(byte[] ico, int size)
    {
        var r = IcoFile.SelectImage(ico, size);
        Assert.NotNull(r);
        Assert.Equal(4, r.Value.Length);
        return ico[r.Value.Offset];
    }

    [Fact]
    public void SelectsSmallestThatFits_ElseLargest()
    {
        var ico = Ico((32, 4), (16, 4), (32, 8), (16, 8), (48, 32));
        Assert.Equal(3, Selected(ico, 16));   // 16x16 の 8 ビット (4 ビットより色数が多い)
        Assert.Equal(2, Selected(ico, 20));   // 20 以上で最小の 32
        Assert.Equal(4, Selected(ico, 40));
        Assert.Equal(4, Selected(ico, 64));   // 足りなければ最大
        Assert.Equal(1, Selected(Ico((256, 32), (16, 4)), 8));
        Assert.Equal(0, Selected(Ico((256, 32), (16, 4)), 100)); // 幅 0 は 256
    }

    [Fact]
    public void BundledIcons_AreReadable()
    {
        var assets = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "src", "Charu4.App", "Assets"));
        foreach (var f in Directory.GetFiles(assets, "*.ico"))
        {
            Assert.NotNull(IcoFile.SelectImage(File.ReadAllBytes(f), 16));
        }
    }

    [Fact]
    public void Invalid_ReturnsNull()
    {
        Assert.Null(IcoFile.SelectImage(Array.Empty<byte>(), 16));
        Assert.Null(IcoFile.SelectImage(new byte[] { 0, 0, 2, 0, 0, 0 }, 16)); // .cur
        var broken = Ico((16, 8));
        Array.Resize(ref broken, broken.Length - 1); // 画像がファイルの外まで続く
        Assert.Null(IcoFile.SelectImage(broken, 16));
    }
}
