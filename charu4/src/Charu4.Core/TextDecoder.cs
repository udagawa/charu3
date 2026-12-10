using System.Text;

namespace Charu4.Core;

/// <summary>旧 Charu3 のファイル (cp932 のことがある) の文字コード判定。</summary>
public static class TextDecoder
{
    /// <summary>
    /// バイト列を文字列にする (BOM があればそれに従い、UTF-8 として正しければ UTF-8、そうでなければ cp932)。
    /// </summary>
    public static string DecodeAuto(byte[] bytes)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }

        try { return new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException) { return Encoding.GetEncoding(932).GetString(bytes); }
    }
}
