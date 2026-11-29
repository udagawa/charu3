using System.Globalization;

namespace Charu4.Core.Macro;

/// <summary>和暦 (I4)。元号の切り替わりは .NET の JapaneseCalendar (Windows では OS の元号情報) に従うので、改元に追従する。</summary>
public static class JapaneseEra
{
    private static readonly JapaneseCalendar Calendar = new();
    private static readonly string[] KnownNames = { "", "明治", "大正", "昭和", "平成", "令和" };

    /// <summary>元号名 (例: 令和)。</summary>
    public static string Name(DateTime t)
    {
        int era = Calendar.GetEra(t);
        if (era < KnownNames.Length)
        {
            return KnownNames[era];
        }
        // 新しい元号: OS / ICU の日本語の元号名を使う
        try
        {
            var ja = (CultureInfo)CultureInfo.GetCultureInfo("ja-JP").Clone();
            ja.DateTimeFormat.Calendar = Calendar;
            return ja.DateTimeFormat.GetEraName(era);
        }
        catch (CultureNotFoundException)
        {
            return "";
        }
    }

    /// <summary>元号の年 (元年は 1)。</summary>
    public static int Year(DateTime t)
    {
        return Calendar.GetYear(t);
    }
}
