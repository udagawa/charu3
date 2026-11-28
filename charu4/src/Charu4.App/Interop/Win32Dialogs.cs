using System.Runtime.InteropServices;

namespace Charu4.Interop;

/// <summary>MessageBox / ファイルダイアログ (comdlg32)。</summary>
internal static class Win32Dialogs
{
    public const uint MB_OK = 0, MB_OKCANCEL = 1, MB_YESNO = 4, MB_YESNOCANCEL = 3;
    public const uint MB_ICONERROR = 0x10, MB_ICONQUESTION = 0x20, MB_ICONWARNING = 0x30, MB_ICONINFORMATION = 0x40;
    public const uint MB_SETFOREGROUND = 0x10000, MB_TOPMOST = 0x40000;
    public const int IDOK = 1, IDCANCEL = 2, IDYES = 6, IDNO = 7;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBox(nint hWnd, string text, string caption, uint type);

    public static int Show(string text, uint type = MB_OK | MB_ICONINFORMATION, nint owner = 0)
    {
        return MessageBox(owner, text, "Charu4", type | MB_SETFOREGROUND | MB_TOPMOST);
    }

    public static void Error(string text, nint owner = 0)
    {
        Show(text, MB_OK | MB_ICONERROR, owner);
    }

    public static bool Confirm(string text, nint owner = 0)
    {
        return Show(text, MB_YESNO | MB_ICONQUESTION, owner) == IDYES;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OPENFILENAME
    {
        public int lStructSize;
        public nint hwndOwner;
        public nint hInstance;
        public string lpstrFilter;
        public nint lpstrCustomFilter;
        public int nMaxCustFilter;
        public int nFilterIndex;
        public nint lpstrFile;
        public int nMaxFile;
        public nint lpstrFileTitle;
        public int nMaxFileTitle;
        public string? lpstrInitialDir;
        public string? lpstrTitle;
        public int Flags;
        public short nFileOffset;
        public short nFileExtension;
        public string? lpstrDefExt;
        public nint lCustData;
        public nint lpfnHook;
        public nint lpTemplateName;
        public nint pvReserved;
        public int dwReserved;
        public int FlagsEx;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetOpenFileName(ref OPENFILENAME ofn);

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetSaveFileName(ref OPENFILENAME ofn);

    private const int OFN_OVERWRITEPROMPT = 0x2, OFN_HIDEREADONLY = 0x4, OFN_NOCHANGEDIR = 0x8,
        OFN_PATHMUSTEXIST = 0x800, OFN_FILEMUSTEXIST = 0x1000, OFN_EXPLORER = 0x80000;

    /// <param name="filter">"表示名|*.ext;*.ext2|表示名2|*.*" 形式</param>
    public static string? OpenFile(string filter, string? initialDir = null, string? title = null, nint owner = 0)
    {
        return Run(false, filter, initialDir, title, null, null, owner);
    }

    public static string? SaveFile(string filter, string defaultExt, string? fileName = null, string? initialDir = null, string? title = null, nint owner = 0)
    {
        return Run(true, filter, initialDir, title, defaultExt, fileName, owner);
    }

    private static string? Run(bool save, string filter, string? initialDir, string? title, string? defExt, string? fileName, nint owner)
    {
        const int max = 4096;
        var buf = Marshal.AllocHGlobal(max * 2);
        try
        {
            var init = (fileName ?? "") + "\0";
            Marshal.Copy(init.ToCharArray(), 0, buf, Math.Min(init.Length, max - 1));
            Marshal.WriteInt16(buf, Math.Min(init.Length, max - 1) * 2, 0);
            var ofn = new OPENFILENAME
            {
                lStructSize = Marshal.SizeOf<OPENFILENAME>(),
                hwndOwner = owner,
                lpstrFilter = filter.Replace('|', '\0') + "\0\0",
                nFilterIndex = 1,
                lpstrFile = buf,
                nMaxFile = max,
                lpstrInitialDir = initialDir,
                lpstrTitle = title,
                lpstrDefExt = defExt,
                Flags = OFN_EXPLORER | OFN_HIDEREADONLY | OFN_NOCHANGEDIR | OFN_PATHMUSTEXIST
                    | (save ? OFN_OVERWRITEPROMPT : OFN_FILEMUSTEXIST),
            };
            bool ok = save ? GetSaveFileName(ref ofn) : GetOpenFileName(ref ofn);
            return ok ? Marshal.PtrToStringUni(buf) : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buf);
        }
    }
}
