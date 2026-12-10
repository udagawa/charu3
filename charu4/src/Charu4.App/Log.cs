using System.Text;

namespace Charu4;

/// <summary>デバッグログ (設定 debug = true のとき UTF-8 でファイルに追記)。</summary>
internal static class Log
{
    private static readonly object Gate = new();
    public static string? FilePath { get; set; }
    public static bool Enabled { get; set; }

    public static void Info(string message)
    {
        System.Diagnostics.Debug.WriteLine(message);
        if (!Enabled || FilePath is null)
        {
            return;
        }
        try
        {
            lock (Gate)
            {
                File.AppendAllText(FilePath, $"{DateTime.Now:yyyy/MM/dd HH:mm:ss.fff} {message}{Environment.NewLine}", new UTF8Encoding(false));
            }
        }
        catch
        {
            // ログ失敗は無視
        }
    }

    public static void Error(string where, Exception ex)
    {
        Info($"[ERROR] {where}: {ex}");
    }
}
