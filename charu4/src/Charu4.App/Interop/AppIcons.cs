using Charu4.Core.Imaging;

namespace Charu4.Interop;

/// <summary>
/// exe に埋め込んだアイコン (Assets\*.ico)。単一ファイルの exe にするため、ファイルを置かずに埋め込みリソースから読む。
/// </summary>
internal static class AppIcons
{
    public const string App = "Charu4.ico";
    public const string TrayNormal = "tray_normal.ico";
    public const string TrayStock = "tray_stock.ico";
    public const string TrayBusy = "tray_busy.ico";

    /// <summary>埋め込みの .ico を開く。無ければ null。</summary>
    public static Stream? Open(string name)
    {
        return typeof(AppIcons).Assembly.GetManifestResourceStream("Assets/" + name);
    }

    /// <summary>埋め込みの .ico から size × size の HICON を作る (使い終わったら DestroyIcon)。失敗したら 0。</summary>
    public static nint CreateHIcon(string name, int size)
    {
        using var s = Open(name);
        if (s == null)
        {
            return 0;
        }
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        var ico = ms.ToArray();
        if (IcoFile.SelectImage(ico, size) is not { } img)
        {
            return 0;
        }
        const uint IconVersion = 0x00030000;
        return Native.CreateIconFromResourceEx(ref ico[img.Offset], (uint)img.Length, true, IconVersion, size, size, 0);
    }
}
