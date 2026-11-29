using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Charu4.Interop;

/// <summary>
/// 画像の履歴 (I7) 用の変換。クリップボードの DIB と、保存形式の PNG を相互に変換する (WIC / Windows.Graphics.Imaging)。
/// </summary>
internal static class ImageCodec
{
    private const int BI_BITFIELDS = 3;

    /// <summary>CF_DIB / CF_DIBV5 のバイト列を PNG にする。失敗したら null。</summary>
    public static async Task<(byte[] Png, int Width, int Height)?> DibToPngAsync(byte[] dib)
    {
        if (dib.Length < 40)
        {
            return null;
        }
        // DIB の前に BITMAPFILEHEADER を付けて BMP ファイルとしてデコードする
        int headerSize = BitConverter.ToInt32(dib, 0);
        int bitCount = BitConverter.ToUInt16(dib, 14);
        int compression = BitConverter.ToInt32(dib, 16);
        int clrUsed = dib.Length >= 36 ? BitConverter.ToInt32(dib, 32) : 0;
        int masks = compression == BI_BITFIELDS && headerSize == 40 ? 12 : 0;
        int colors = clrUsed > 0 ? clrUsed : bitCount <= 8 ? 1 << bitCount : 0;
        int offBits = 14 + headerSize + masks + colors * 4;
        var bmp = new byte[14 + dib.Length];
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BitConverter.GetBytes(bmp.Length).CopyTo(bmp, 2);
        BitConverter.GetBytes(offBits).CopyTo(bmp, 10);
        dib.CopyTo(bmp, 14);
        try
        {
            using var input = new InMemoryRandomAccessStream();
            await input.WriteAsync(bmp.AsBuffer());
            input.Seek(0);
            var decoder = await BitmapDecoder.CreateAsync(input);
            using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);
            // 32bpp の DIB はアルファが全部 0 のことが多い (透明扱いになる) ので、その場合は不透明にする
            using var fixedBitmap = bitCount == 32 && compression != BI_BITFIELDS
                ? SoftwareBitmap.Convert(bitmap, BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore)
                : SoftwareBitmap.Copy(bitmap);
            using var output = new InMemoryRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
            encoder.SetSoftwareBitmap(fixedBitmap);
            await encoder.FlushAsync();
            return (await ReadAll(output), (int)decoder.PixelWidth, (int)decoder.PixelHeight);
        }
        catch (Exception ex)
        {
            Log.Error("DibToPng", ex);
            return null;
        }
    }

    /// <summary>PNG の大きさを取得。PNG として読めなければ null。</summary>
    public static async Task<(int Width, int Height)?> PngSizeAsync(byte[] png)
    {
        try
        {
            using var input = new InMemoryRandomAccessStream();
            await input.WriteAsync(png.AsBuffer());
            input.Seek(0);
            var decoder = await BitmapDecoder.CreateAsync(BitmapDecoder.PngDecoderId, input);
            return ((int)decoder.PixelWidth, (int)decoder.PixelHeight);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>PNG を CF_DIB (BITMAPINFOHEADER + 32bpp ボトムアップ) にする。</summary>
    public static async Task<byte[]?> PngToDibAsync(byte[] png)
    {
        try
        {
            using var input = new InMemoryRandomAccessStream();
            await input.WriteAsync(png.AsBuffer());
            input.Seek(0);
            var decoder = await BitmapDecoder.CreateAsync(input);
            var pixels = await decoder.GetPixelDataAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Straight,
                new BitmapTransform(), ExifOrientationMode.IgnoreExifOrientation, ColorManagementMode.DoNotColorManage);
            var src = pixels.DetachPixelData();
            int w = (int)decoder.PixelWidth, h = (int)decoder.PixelHeight, stride = w * 4;
            var dib = new byte[40 + src.Length];
            BitConverter.GetBytes(40).CopyTo(dib, 0);
            BitConverter.GetBytes(w).CopyTo(dib, 4);
            BitConverter.GetBytes(h).CopyTo(dib, 8);           // 正 = ボトムアップ (互換性が高い)
            BitConverter.GetBytes((ushort)1).CopyTo(dib, 12);
            BitConverter.GetBytes((ushort)32).CopyTo(dib, 14);
            BitConverter.GetBytes(src.Length).CopyTo(dib, 20);
            for (int y = 0; y < h; y++)
            {
                System.Buffer.BlockCopy(src, y * stride, dib, 40 + (h - 1 - y) * stride, stride);
            }
            return dib;
        }
        catch (Exception ex)
        {
            Log.Error("PngToDib", ex);
            return null;
        }
    }

    private static async Task<byte[]> ReadAll(IRandomAccessStream stream)
    {
        stream.Seek(0);
        var buf = new Windows.Storage.Streams.Buffer((uint)stream.Size);
        await stream.ReadAsync(buf, buf.Capacity, InputStreamOptions.None);
        return buf.ToArray();
    }
}
