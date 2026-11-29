using Charu4.Core.Data;
using Charu4.Core.Macro;
using Charu4.Scripting;

// C# プラグイン (.csx) をアプリなしで実行・検証するツール。
//   charu4-plugin-run <plugin.csx> [引数] [--sel 選択文字列] [--clip クリップボード] [--now "2026/01/02 03:04"] [--check]
// Keys.Send / Shell / Open は実行せず、標準エラーに表示するだけ。

string? path = null;
string? arg = null;
string sel = "", clip = "";
DateTime now = DateTime.Now;
bool check = false;
for (int i = 0; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--sel" when i + 1 < args.Length:
            sel = args[++i];
            break;
        case "--clip" when i + 1 < args.Length:
            clip = args[++i];
            break;
        case "--now" when i + 1 < args.Length:
            now = DateTime.Parse(args[++i]);
            break;
        case "--check":
            check = true;
            break;
        default:
            if (path is null)
            {
                path = args[i];
            }
            else
            {
                arg = arg is null ? args[i] : arg + " " + args[i];
            }
            break;
    }
}

if (path is null)
{
    Console.Error.WriteLine("""
        使い方: charu4-plugin-run <plugin.csx> [引数] [--sel 選択文字列] [--clip クリップボード] [--now 日時] [--check]
          引数      $PLUG-IN<名前,引数>$PLUG-IN の「引数」部分 (Arg)
          --sel     選択文字列 (Sel)
          --clip    クリップボード (Clip)
          --now     実行時刻 (Now) を固定する
          --check   コンパイルだけ行いエラーを表示する
        """);
    return 1;
}
if (!File.Exists(path))
{
    Console.Error.WriteLine($"ファイルがありません: {path}");
    return 2;
}

Console.OutputEncoding = System.Text.Encoding.UTF8;
var runner = new CSharpMacroRunner(new ConsoleActions());

if (check)
{
    var errors = runner.Validate(File.ReadAllText(path));
    foreach (var e in errors)
    {
        Console.Error.WriteLine(e);
    }
    Console.WriteLine(errors.Count == 0 ? "OK: エラーはありません" : $"{errors.Count} 個のエラー");
    return errors.Count == 0 ? 0 : 3;
}

try
{
    var item = new DataItem { Title = "(plugin-run)", Data = $"$PLUG-IN<{Path.GetFileNameWithoutExtension(path)},{arg}>$PLUG-IN" };
    var result = runner.RunFile(path, arg ?? "", new MacroContext(sel, clip, item, "(plugin-run)", now));
    Console.WriteLine(result);
    return 0;
}
catch (MacroScriptException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 4;
}

/// <summary>キー送信などは実行せず表示だけする。</summary>
internal sealed class ConsoleActions : IScriptActions
{
    public void SendKeys(string keyMacro)
    {
        Console.Error.WriteLine($"[Keys.Send] {keyMacro}");
    }

    public void Shell(string commandLine)
    {
        Console.Error.WriteLine($"[Shell] {commandLine}");
    }

    public void Open(string target)
    {
        Console.Error.WriteLine($"[Open] {target}");
    }
}
