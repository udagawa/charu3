namespace Charu4.App.Tests;

/// <summary>テスト用の CF_DIB (BITMAPINFOHEADER + 32bpp BI_RGB ボトムアップ)。</summary>
internal static class TestImages
{
    /// <summary>画素ごとに違う色の DIB。アルファは 0 (アプリが CF_DIB で置く画像によくある形)。</summary>
    public static byte[] Dib(int w, int h)
    {
        var dib = new byte[40 + w * h * 4];
        BitConverter.GetBytes(40).CopyTo(dib, 0);
        BitConverter.GetBytes(w).CopyTo(dib, 4);
        BitConverter.GetBytes(h).CopyTo(dib, 8);
        BitConverter.GetBytes((ushort)1).CopyTo(dib, 12);
        BitConverter.GetBytes((ushort)32).CopyTo(dib, 14);
        for (int i = 0; i < w * h; i++)
        {
            dib[40 + i * 4 + 0] = (byte)(i * 40);       // B
            dib[40 + i * 4 + 1] = (byte)(255 - i * 30); // G
            dib[40 + i * 4 + 2] = (byte)(i * 17 + 5);   // R
            dib[40 + i * 4 + 3] = 0;                    // A
        }
        return dib;
    }

    /// <summary>BGR だけを取り出す (アルファは変換で不透明になるので比較しない)。</summary>
    public static byte[] Pixels(byte[] dib)
    {
        int headerSize = BitConverter.ToInt32(dib, 0);
        var list = new List<byte>();
        for (int i = headerSize; i + 3 < dib.Length; i += 4)
        {
            list.Add(dib[i]);
            list.Add(dib[i + 1]);
            list.Add(dib[i + 2]);
        }
        return list.ToArray();
    }
}
