using System.Runtime.InteropServices;

namespace Charu4.Views;

/// <summary>Windows の色の設定ダイアログ (ChooseColor)。色は 0xRRGGBB。</summary>
internal static class ColorDialog
{
    [StructLayout(LayoutKind.Sequential)]
    private struct CHOOSECOLOR
    {
        public int lStructSize;
        public nint hwndOwner;
        public nint hInstance;
        public int rgbResult;
        public nint lpCustColors;
        public int Flags;
        public nint lCustData;
        public nint lpfnHook;
        public nint lpTemplateName;
    }

    [DllImport("comdlg32.dll", EntryPoint = "ChooseColorW")]
    private static extern bool ChooseColor(ref CHOOSECOLOR cc);

    private const int CC_RGBINIT = 0x1, CC_FULLOPEN = 0x2;

    private static readonly int[] CustomColors = new int[16];

    /// <summary>色を選ばせる。キャンセルなら null。</summary>
    public static int? Show(nint owner, int rgb)
    {
        var custom = Marshal.AllocHGlobal(sizeof(int) * 16);
        try
        {
            Marshal.Copy(CustomColors, 0, custom, 16);
            var cc = new CHOOSECOLOR
            {
                lStructSize = Marshal.SizeOf<CHOOSECOLOR>(),
                hwndOwner = owner,
                rgbResult = ToColorRef(rgb),
                lpCustColors = custom,
                Flags = CC_RGBINIT | CC_FULLOPEN,
            };
            if (!ChooseColor(ref cc))
            {
                return null;
            }
            Marshal.Copy(custom, CustomColors, 0, 16);
            return ToColorRef(cc.rgbResult); // COLORREF (0x00BBGGRR) と RGB の変換は対称
        }
        finally
        {
            Marshal.FreeHGlobal(custom);
        }
    }

    private static int ToColorRef(int v)
    {
        return ((v & 0xff) << 16) | (v & 0xff00) | ((v >> 16) & 0xff);
    }
}
