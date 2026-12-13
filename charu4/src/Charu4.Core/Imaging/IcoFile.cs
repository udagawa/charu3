using System.Buffers.Binary;

namespace Charu4.Core.Imaging;

/// <summary>
/// .ico ファイルから、指定の大きさに合う 1 枚の画像を選ぶ。
/// アイコンを exe に埋め込んで (ファイルを置かずに) 使うため。選んだ画像は Win32 の CreateIconFromResourceEx に渡せる。
/// </summary>
public static class IcoFile
{
    /// <summary>
    /// <paramref name="size"/> 以上で最も小さい画像 (無ければ最も大きい画像) を選ぶ。同じ大きさなら色数の多いもの。
    /// 選んだ画像の位置と長さを返す。.ico として読めなければ null。
    /// </summary>
    public static (int Offset, int Length)? SelectImage(ReadOnlySpan<byte> ico, int size)
    {
        if (ico.Length < 6 || BinaryPrimitives.ReadUInt16LittleEndian(ico[2..]) != 1)
        {
            return null;
        }
        int count = BinaryPrimitives.ReadUInt16LittleEndian(ico[4..]);
        (int Offset, int Length, int Width, int Bits)? best = null;
        for (int i = 0; i < count; i++)
        {
            int e = 6 + 16 * i;
            if (e + 16 > ico.Length)
            {
                return null;
            }
            int width = ico[e] == 0 ? 256 : ico[e];
            int bits = BinaryPrimitives.ReadUInt16LittleEndian(ico[(e + 6)..]);
            int length = BinaryPrimitives.ReadInt32LittleEndian(ico[(e + 8)..]);
            int offset = BinaryPrimitives.ReadInt32LittleEndian(ico[(e + 12)..]);
            if (length <= 0 || offset < 0 || (long)offset + length > ico.Length)
            {
                continue;
            }
            if (best is not { } b || Better(width, bits, b.Width, b.Bits, size))
            {
                best = (offset, length, width, bits);
            }
        }
        return best is { } r ? (r.Offset, r.Length) : null;
    }

    private static bool Better(int width, int bits, int bestWidth, int bestBits, int size)
    {
        bool fits = width >= size, bestFits = bestWidth >= size;
        if (fits != bestFits)
        {
            return fits;
        }
        if (width != bestWidth)
        {
            // 足りるもの同士なら小さい方、足りないもの同士なら大きい方
            return fits ? width < bestWidth : width > bestWidth;
        }
        return bits > bestBits;
    }
}
