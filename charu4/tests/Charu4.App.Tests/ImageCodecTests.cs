using Charu4.Interop;

namespace Charu4.App.Tests;

/// <summary>画像の履歴 (I7) の変換: CF_DIB ⇔ PNG。</summary>
public class ImageCodecTests
{
    [Fact]
    public async Task Dib_Png_Dib_RoundTrip()
    {
        var dib = TestImages.Dib(4, 3);
        var conv = await ImageCodec.DibToPngAsync(dib);
        Assert.NotNull(conv);
        Assert.Equal((4, 3), (conv.Value.Width, conv.Value.Height));
        Assert.Equal(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G' }, conv.Value.Png.Take(4).ToArray());

        Assert.Equal((4, 3), await ImageCodec.PngSizeAsync(conv.Value.Png));

        var back = await ImageCodec.PngToDibAsync(conv.Value.Png);
        Assert.NotNull(back);
        Assert.Equal(4, BitConverter.ToInt32(back, 4));
        Assert.Equal(3, BitConverter.ToInt32(back, 8)); // ボトムアップ
        Assert.Equal(TestImages.Pixels(dib), TestImages.Pixels(back));
        // アルファ 0 の 32bpp は不透明として扱う (透明な画像にならない)
        for (int i = 40 + 3; i < back.Length; i += 4)
        {
            Assert.Equal(255, back[i]);
        }
    }

    [Fact]
    public async Task Broken_ReturnsNull()
    {
        Assert.Null(await ImageCodec.DibToPngAsync(new byte[] { 1, 2, 3 }));
        Assert.Null(await ImageCodec.PngToDibAsync(new byte[] { 1, 2, 3 }));
        Assert.Null(await ImageCodec.PngSizeAsync(new byte[] { 1, 2, 3 }));
    }
}
