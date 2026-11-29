using Charu4.Core.Data;

namespace Charu4.Core.Plugins;

/// <summary>プラグインから使える外部操作 (App 側で実装)。</summary>
public interface IPluginHost
{
    /// <summary>文字列入力ダイアログ。キャンセルなら null。</summary>
    string? InputBox(string title, string defaultText);

    /// <summary>貼り付け先ウィンドウにメッセージを送る。toFocus=true ならフォーカスウィンドウ、false ならアクティブウィンドウ。</summary>
    void SendMessageToTarget(bool post, bool toFocus, uint msg, nuint wParam, nint lParam);

    /// <summary>警告の通知。</summary>
    void Warn(string message);
}

/// <summary>$PLUG-IN 実行時の情報 (旧 CharuPlugIn の STRING_DATA / FOCUS_INFO 相当)。</summary>
public sealed record PluginContext(
    DataItem? Item,
    string Selection,
    string Clipboard,
    string WindowTitle,
    IPluginHost Host,
    /// <summary>辞書ファイル等を探すフォルダ (設定フォルダ, exe フォルダの順)。</summary>
    IReadOnlyList<string> SearchDirectories)
{
    /// <summary>
    /// 相対パスのファイルを SearchDirectories から探す。見つからなければ null。
    /// データに書かれたパスで任意のファイル (や \\server\share の UNC パス = 資格情報の送信) を読まないよう、
    /// 絶対パス・ドライブ指定・".." を含むパスは扱わない。
    /// </summary>
    public string? FindFile(string path)
    {
        if (!IsSafeRelativePath(path))
        {
            return null;
        }
        foreach (var d in SearchDirectories)
        {
            foreach (var cand in new[] { Path.Combine(d, path), Path.Combine(d, "plugin", path), Path.Combine(d, "plugins", path) })
            {
                if (File.Exists(cand))
                {
                    return cand;
                }
            }
        }
        return null;
    }

    /// <summary>検索フォルダの外を指さない相対パスか。</summary>
    public static bool IsSafeRelativePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Contains(':') || path.StartsWith('\\') || path.StartsWith('/') || Path.IsPathRooted(path))
        {
            return false;
        }
        return !path.Split('\\', '/').Any(seg => seg.Trim() == "..");
    }
}

/// <summary>
/// マクロプラグイン (旧 DLL の CharuPlugIn)。
/// <c>$PLUG-IN&lt;DLL名,引数&gt;$PLUG-IN</c> の DLL 名 (パス・拡張子を除いたファイル名) で選ばれる。
/// </summary>
public interface IMacroPlugin
{
    /// <summary>表示名。</summary>
    string Name { get; }

    /// <summary>対応する DLL 名 (拡張子なし、大文字小文字は区別しない)。例: "input", "URLencode"。</summary>
    IReadOnlyList<string> DllNames { get; }

    /// <summary>説明 (マニュアル・テンプレート用)。</summary>
    string Description { get; }

    /// <summary>引数を処理して結果の文字列を返す。</summary>
    string Invoke(string argument, PluginContext context);
}
