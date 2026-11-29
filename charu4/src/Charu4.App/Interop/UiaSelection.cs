using System.Runtime.InteropServices;
using System.Text;

namespace Charu4.Interop;

/// <summary>
/// UI Automation の TextPattern で、フォーカスのあるコントロールの選択文字列を取得する (I6)。
/// クリップボードもキー送信も使わないので速く確実。対応していないアプリでは失敗するので、呼び出し側はコピーキー方式に戻す。
/// COM は vtable を直接呼ぶ (依存パッケージなし)。
/// </summary>
internal static unsafe class UiaSelection
{
    private static readonly Guid ClsidCUIAutomation = new("ff48dba4-60ef-4201-aa87-54103eef594e");
    private static readonly Guid IidIUIAutomation = new("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee");
    private static readonly Guid IidTextPattern = new("32eba289-3583-42c9-9c59-3b6d9a1e9b6a");
    private const int UIA_TextPatternId = 10014;
    private const int CLSCTX_INPROC_SERVER = 1;
    private const int MaxLength = 1024 * 1024;

    // vtable の位置 (UIAutomationClient.h の宣言順。IUnknown の 3 つを含む)
    private const int SlotRelease = 2;
    private const int SlotGetFocusedElement = 8;       // IUIAutomation
    private const int SlotGetCurrentPatternAs = 14;    // IUIAutomationElement
    private const int SlotGetSelection = 5;            // IUIAutomationTextPattern
    private const int SlotArrayLength = 3;             // IUIAutomationTextRangeArray
    private const int SlotArrayGetElement = 4;
    private const int SlotGetText = 12;                // IUIAutomationTextRange

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(in Guid clsid, nint outer, int context, in Guid iid, out nint obj);

    /// <summary>直近の失敗の理由 (ログ・テスト用)。</summary>
    public static string LastFailure { get; private set; } = "";

    private static string? Fail(string reason)
    {
        LastFailure = reason;
        Log.Info($"UIA: {reason}");
        return null;
    }

    /// <summary>選択文字列を取得する。対応していない・時間切れ・選択なしは false。</summary>
    public static bool TryGet(int timeoutMs, out string text)
    {
        string? result = null;
        // UIA はクライアント側で別プロセスと通信するので、UI スレッドではなく MTA のスレッドで呼ぶ
        var thread = new Thread(() =>
        {
            try
            {
                result = GetSelectionText();
            }
            catch (Exception ex)
            {
                Fail(ex.Message);
            }
        })
        {
            IsBackground = true,
            Name = "UiaSelection",
        };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        LastFailure = "";
        if (!thread.Join(timeoutMs))
        {
            Fail("タイムアウト");
            text = "";
            return false;
        }
        text = result ?? "";
        return text.Length > 0;
    }

    private static string? GetSelectionText()
    {
        nint uia = 0, element = 0, pattern = 0, ranges = 0;
        try
        {
            int hr = CoCreateInstance(ClsidCUIAutomation, 0, CLSCTX_INPROC_SERVER, IidIUIAutomation, out uia);
            if (hr < 0 || uia == 0)
            {
                return Fail($"CoCreateInstance hr=0x{hr:X8}");
            }
            hr = Call(uia, SlotGetFocusedElement, out element);
            if (hr < 0 || element == 0)
            {
                return Fail($"GetFocusedElement hr=0x{hr:X8}");
            }
            var iid = IidTextPattern;
            nint p;
            hr = ((delegate* unmanaged[Stdcall]<nint, int, Guid*, nint*, int>)VTable(element, SlotGetCurrentPatternAs))(
                element, UIA_TextPatternId, &iid, &p);
            pattern = p;
            if (hr < 0 || pattern == 0)
            {
                return Fail($"TextPattern なし hr=0x{hr:X8}");
            }
            hr = Call(pattern, SlotGetSelection, out ranges);
            if (hr < 0 || ranges == 0)
            {
                return Fail($"GetSelection hr=0x{hr:X8}");
            }
            int count;
            hr = ((delegate* unmanaged[Stdcall]<nint, int*, int>)VTable(ranges, SlotArrayLength))(ranges, &count);
            if (hr < 0)
            {
                return Fail($"Length hr=0x{hr:X8}");
            }
            if (count == 0)
            {
                Fail("選択範囲なし");
            }
            var sb = new StringBuilder();
            for (int i = 0; i < count; i++)
            {
                nint range;
                if (((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)VTable(ranges, SlotArrayGetElement))(ranges, i, &range) < 0 || range == 0)
                {
                    continue;
                }
                try
                {
                    nint bstr;
                    if (((delegate* unmanaged[Stdcall]<nint, int, nint*, int>)VTable(range, SlotGetText))(range, MaxLength, &bstr) >= 0 && bstr != 0)
                    {
                        if (sb.Length > 0)
                        {
                            sb.Append("\r\n");
                        }
                        sb.Append(Marshal.PtrToStringBSTR(bstr));
                        Marshal.FreeBSTR(bstr);
                    }
                }
                finally
                {
                    Release(range);
                }
            }
            return NormalizeNewlines(sb.ToString());
        }
        finally
        {
            Release(ranges);
            Release(pattern);
            Release(element);
            Release(uia);
        }
    }

    /// <summary>コピーキーで取得したときと同じく改行を CRLF にそろえる (RichEdit などは CR だけを返す)。</summary>
    internal static string NormalizeNewlines(string s)
    {
        return s.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n");
    }

    private static nint VTable(nint obj, int slot)
    {
        return (*(nint**)obj)[slot];
    }

    private static int Call(nint obj, int slot, out nint result)
    {
        nint r;
        int hr = ((delegate* unmanaged[Stdcall]<nint, nint*, int>)VTable(obj, slot))(obj, &r);
        result = r;
        return hr;
    }

    private static void Release(nint obj)
    {
        if (obj != 0)
        {
            ((delegate* unmanaged[Stdcall]<nint, uint>)VTable(obj, SlotRelease))(obj);
        }
    }
}
