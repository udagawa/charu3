// charu4: timeout=300
// Claude Code に頼んで、その結果を貼り付ける: $PLUG-IN<claude,指示>$PLUG-IN
//   例: <charuMACRO>$PLUG-IN<claude,次の文章を丁寧な敬語に書き直して:
//       $SEL>$PLUG-IN</charuMACRO>
//   Arg (指示) に $SEL を入れると選択文字列も渡せる。
//
// 必要なもの: Claude Code (claude コマンド) をインストールし、一度起動してログインしておくこと。
// 動き:
//   - claude -p (非対話モード) を起動し、指示を標準入力で渡して、標準出力をそのまま返す
//   - ツール (ファイルの読み書き・コマンド実行など) は使わせない (--tools "")。空の一時フォルダで実行する
//   - 結果だけを返すよう指示を追加する (前置き・説明・コードブロックの囲みなし)
//   - 1 行目の "charu4: timeout=300" で最長 5 分待つ。実行中は Esc で中止できる (claude も終了させる)
//   - モデルを変えたいときは下の Model を "sonnet" や "opus" などにする
using System.Diagnostics;

const string Model = "";
const string Instruction =
    "出力はそのまま貼り付けに使われます。結果のテキストだけを出力し、前置き・説明・まとめ、" +
    "全体を囲むコードブロック (```) は付けないでください。";

if (Arg.Trim().Length == 0)
{
    throw new ArgumentException("claude: 指示を書いてください。例: $PLUG-IN<claude,英訳して: $SEL>$PLUG-IN");
}

string FindClaude()
{
    var dirs = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).ToList();
    dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin"));
    foreach (var name in OperatingSystem.IsWindows() ? new[] { "claude.exe", "claude.cmd" } : new[] { "claude" })
    {
        foreach (var dir in dirs.Where(d => d.Length > 0))
        {
            var path = Path.Combine(dir.Trim('"'), name);
            if (File.Exists(path))
            {
                return path;
            }
        }
    }
    throw new FileNotFoundException("claude: Claude Code (claude コマンド) が見つかりません。インストールしてください。");
}

var work = Directory.CreateTempSubdirectory("charu4-claude");
try
{
    var psi = new ProcessStartInfo(FindClaude())
    {
        WorkingDirectory = work.FullName,
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardInput = true,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        StandardInputEncoding = new UTF8Encoding(false),
        StandardOutputEncoding = Encoding.UTF8,
        StandardErrorEncoding = Encoding.UTF8,
    };
    foreach (var a in new[] { "-p", "--output-format", "text", "--tools", "", "--no-session-persistence", "--append-system-prompt", Instruction })
    {
        psi.ArgumentList.Add(a);
    }
    if (Model.Length > 0)
    {
        psi.ArgumentList.Add("--model");
        psi.ArgumentList.Add(Model);
    }

    using var p = Process.Start(psi) ?? throw new InvalidOperationException("claude: 起動できませんでした");
    using var reg = Cancel.Register(() =>
    {
        try
        {
            p.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // もう終わっている
        }
    });
    var stdout = p.StandardOutput.ReadToEndAsync();
    var stderr = p.StandardError.ReadToEndAsync();
    await p.StandardInput.WriteAsync(Arg);
    p.StandardInput.Close();
    await p.WaitForExitAsync(Cancel);

    if (p.ExitCode != 0)
    {
        var err = (await stderr).Trim();
        var outText = (await stdout).Trim();
        throw new InvalidOperationException($"claude: 失敗しました (終了コード {p.ExitCode}) {(err.Length > 0 ? err : outText)}");
    }
    return (await stdout).TrimEnd('\r', '\n');
}
finally
{
    try
    {
        work.Delete(true);
    }
    catch (Exception e) when (e is IOException or UnauthorizedAccessException)
    {
        // claude が使用中なら残す (一時フォルダなので問題ない)
    }
}
