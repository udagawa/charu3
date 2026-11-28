namespace Charu4.Core.Macro;

/// <summary>C# マクロから呼べる外部操作 (App 側で実装)。</summary>
public interface IScriptActions
{
    /// <summary>キーマクロ書式 ("ctrl,s;1;100") でキーを送る。</summary>
    void SendKeys(string keyMacro);
    /// <summary>コマンドを起動 ($SHELL 相当)。</summary>
    void Shell(string commandLine);
    /// <summary>関連付けで開く ($RELATE 相当)。</summary>
    void Open(string target);
}

/// <summary>C# マクロのコンパイル/実行エラー。</summary>
public sealed class MacroScriptException(string message, Exception? inner = null) : Exception(message, inner);
