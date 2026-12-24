using System.Globalization;
using System.Text.Json;
using Charu4.Core.Data;
using Charu4.Core.Settings;
using Charu4.Core.Translation;

namespace Charu4.Core.Tests;

public class TranslateSettingsTests
{
    [Theory]
    [InlineData("ja-JP", "English:E,Japanese:J")]
    [InlineData("en-US", "English:E")]
    [InlineData("fr-FR", "English:E,French:F")]
    [InlineData("et-EE", "English:E,Estonian:S")] // E は English が使っているので次の文字
    [InlineData("", "English:E")]
    public void DefaultLanguages_AreEnglishAndOsLanguage(string culture, string expected)
    {
        var l = TranslateSettings.DefaultLanguages(CultureInfo.GetCultureInfo(culture));
        Assert.Equal(expected, string.Join(",", l.Select(x => $"{x.Name}:{x.Key}")));
    }

    [Fact]
    public void AssignKeys_KeepsGivenKeys_AndFillsTheRest()
    {
        var l = TranslateSettings.AssignKeys([new("German", ""), new("Greek", "g"), new("日本語", ""), new("X", "F5")]);
        Assert.Equal(["E", "G", "A", "X"], l.Select(x => x.Key));
    }

    [Theory]
    [InlineData(HotKeyModifiers.Alt, HotKeyModifiers.Alt)]
    [InlineData(HotKeyModifiers.Control | HotKeyModifiers.Shift, HotKeyModifiers.Control | HotKeyModifiers.Shift)]
    [InlineData(HotKeyModifiers.Win, HotKeyModifiers.Alt)]
    [InlineData(HotKeyModifiers.Win | HotKeyModifiers.Control, HotKeyModifiers.Alt)]
    [InlineData(HotKeyModifiers.Shift, HotKeyModifiers.Alt)]
    [InlineData(HotKeyModifiers.None, HotKeyModifiers.Alt)]
    public void Modifiers_FollowPopupKey(HotKeyModifiers popup, HotKeyModifiers expected)
    {
        Assert.Equal(expected, TranslateSettings.ModifiersFor(popup));
    }

    [Fact]
    public void KeyWarnings()
    {
        TranslateLanguage[] ok = [new("English", "E"), new("Japanese", "J")];
        Assert.Empty(TranslateSettings.KeyWarnings(ok, HotKeyModifiers.Alt, 'X'));
        Assert.Contains("重なって", Assert.Single(TranslateSettings.KeyWarnings([.. ok, new("Estonian", "e")], HotKeyModifiers.Alt, 'X')));
        Assert.Contains("ポップアップキー", Assert.Single(TranslateSettings.KeyWarnings(ok, HotKeyModifiers.Alt, 'J')));
        Assert.Empty(TranslateSettings.KeyWarnings(ok, HotKeyModifiers.Win, 'J')); // 修飾キーが違うので重ならない
        Assert.Contains("Ctrl+Z", Assert.Single(TranslateSettings.KeyWarnings([new("Zulu", "Z")], HotKeyModifiers.Control, 'X')));
        Assert.Contains("英数字", Assert.Single(TranslateSettings.KeyWarnings([new("Zulu", "F5")], HotKeyModifiers.Alt, 'X')));
    }

    [Fact]
    public void Toml_RoundTrips()
    {
        var s = Charu4Settings.FromToml(TomlDoc.Parse("""
            [translate]
            enabled = true
            recent = 99
            model = "sonnet"
            [[translate.language]]
            name = "British English"
            [[translate.language]]
            name = "Japanese"
            key = "n"
            """), "/tmp");
        Assert.True(s.Translate.Enabled);
        Assert.Equal(10, s.Translate.Recent);
        Assert.Equal(2000, s.Translate.MaxChars);
        Assert.Equal(60, s.Translate.Timeout);
        Assert.Equal([new("British English", "B"), new("Japanese", "N")], s.Translate.Languages);
        Assert.Equal(1, s.Translate.IndexOfKey('N'));
        Assert.Equal(-1, s.Translate.IndexOfKey('E'));

        var c = s.Clone();
        Assert.True(c.Translate.Enabled);
        Assert.Equal("sonnet", c.Translate.Model);
        Assert.Equal(s.Translate.Languages, c.Translate.Languages);
    }

    [Fact]
    public void Toml_WithoutTranslate_GetsDefaults()
    {
        var doc = new TomlDoc();
        Charu4Settings.FromToml(doc, "/tmp").WriteTo(doc);
        var text = doc.ToString();
        Assert.Contains("[translate]\nenabled = false\nrecent = 3\nmax_chars = 2000\nmodel = \"haiku\"\ntimeout = 60\ncommand = \"\"\n", text);
        Assert.Contains("[[translate.language]]\nname = \"English\"\nkey = \"E\"\n", text);
        Assert.False(TomlDoc.Parse(text).HasErrors);
    }
}

public class TranslationSessionTests
{
    private static TranslateSettings Settings() => new() { Languages = [new("English", "E"), new("Japanese", "J")] };

    /// <summary>呼び出しを記録し、「言語:原文」を返す偽の翻訳。</summary>
    private sealed class Fake
    {
        public List<string[]> Calls { get; } = new();
        public Func<string, bool> Drop { get; set; } = _ => false;

        public Task<string[]?[]> Run(IReadOnlyList<string> texts, IReadOnlyList<string> languages, CancellationToken cancel)
        {
            Calls.Add([.. texts]);
            return Task.FromResult(texts.Select(t => Drop(t) ? null : languages.Select(l => $"{l}:{t}").ToArray()).ToArray());
        }
    }

    [Fact]
    public void RecentTexts_NewestFirst_AcrossFolders_WithoutImagesAndDuplicates()
    {
        var now = new DateTime(2026, 1, 1);
        var t = new DataTree { Clock = () => now = now.AddSeconds(1) };
        t.Add(new DataItem { Kind = DataKind.History, Title = "h1", Macro = "Count=20" });
        t.Add(new DataItem { Kind = DataKind.History, Title = "h2", Macro = "Count=20" });
        t.Add(new DataItem { Kind = DataKind.Lock, Title = "定型文", Data = "snippet" });
        foreach (var s in new[] { "one", "two", "  \r\n", "three" })
        {
            t.AddToHistoryFolders(s);
        }
        t.AddImageToHistoryFolders([1, 2, 3], "[画像]");
        Assert.Equal(["three", "two"], TranslationSession.RecentTexts(t, 2));
        Assert.Equal(["three", "two", "one"], TranslationSession.RecentTexts(t, 10));
        Assert.Empty(TranslationSession.RecentTexts(new DataTree(), 3));
    }

    [Fact]
    public async Task Start_SendsAllInOneCall_ToEveryLanguage_AndReusesCache()
    {
        var fake = new Fake();
        var cache = new TranslationCache();
        var s = new TranslationSession(["a", "b"], Settings(), cache, fake.Run);
        int changed = 0;
        s.Changed += () => changed++;
        await s.StartAsync();
        Assert.Equal(["a", "b"], Assert.Single(fake.Calls));
        Assert.Equal(["English:a", "Japanese:a"], s.Rows[0].Translations);
        Assert.Equal(2, changed);

        // 新しい 1 件だけを送る
        s = new TranslationSession(["c", "a", "b"], Settings(), cache, fake.Run);
        Assert.Equal(TranslationState.Done, s.Rows[1].State);
        await s.StartAsync();
        Assert.Equal(["c"], fake.Calls[1]);

        // 全部訳してあれば送らない。モデルが違えば送る
        await new TranslationSession(["a"], Settings(), cache, fake.Run).StartAsync();
        Assert.Equal(2, fake.Calls.Count);
        var other = Settings();
        other.Model = "sonnet";
        await new TranslationSession(["a"], other, cache, fake.Run).StartAsync();
        Assert.Equal(3, fake.Calls.Count);

        // 訳し直しは残した訳を使わない
        await s.TranslateRowAsync(s.Rows[1]);
        Assert.Equal(["a"], fake.Calls[3]);
    }

    [Fact]
    public async Task LongTexts_AreNotSentAutomatically()
    {
        var fake = new Fake();
        var set = Settings();
        set.MaxChars = 3;
        var s = new TranslationSession(["first", "second", "ok"], set, new(), fake.Run);
        await s.StartAsync();
        Assert.Equal(["first", "ok"], Assert.Single(fake.Calls)); // 先頭は上限を超えても送る
        Assert.Equal(TranslationState.Skipped, s.Rows[1].State);
        await s.TranslateRowAsync(s.Rows[1]);
        Assert.Equal(TranslationState.Done, s.Rows[1].State);

        s = new TranslationSession([new string('x', TranslationSession.HardLimit + 1)], set, new(), fake.Run);
        await s.StartAsync();
        await s.TranslateRowAsync(s.Rows[0]);
        Assert.Equal(TranslationState.TooLong, s.Rows[0].State);
        Assert.Contains("20,001", s.Rows[0].Error);
        Assert.Equal(2, fake.Calls.Count);
    }

    [Fact]
    public async Task MissingTranslation_FailsOnlyThatRow_AndCanBeRetried()
    {
        var fake = new Fake { Drop = t => t == "b" };
        var s = new TranslationSession(["a", "b"], Settings(), new(), fake.Run);
        await s.StartAsync();
        Assert.Equal(TranslationState.Done, s.Rows[0].State);
        Assert.Equal(TranslationState.Failed, s.Rows[1].State);
        Assert.Equal("翻訳できませんでした", s.Rows[1].Error);
        fake.Drop = _ => false;
        await s.TranslateRowAsync(s.Rows[1]);
        Assert.Equal(TranslationState.Done, s.Rows[1].State);
        Assert.Equal("", s.Rows[1].Error);
    }

    [Fact]
    public async Task Error_IsShownInRows_AndCancelStops()
    {
        var s = new TranslationSession(["a"], Settings(), new(), (_, _, _) => throw new TranslationException("理由"));
        await s.StartAsync();
        Assert.Equal("理由", s.Rows[0].Error);

        var wait = new TranslationSession(["a"], Settings(), new(), async (_, _, c) =>
        {
            await Task.Delay(Timeout.Infinite, c);
            return [];
        });
        var run = wait.StartAsync();
        Assert.True(wait.IsRunning);
        Assert.True(wait.IsSameAs(["a"], Settings()));
        Assert.False(wait.IsSameAs(["b"], Settings()));
        wait.Cancel();
        await run;
        Assert.False(wait.IsRunning);
        Assert.False(wait.IsSameAs(["a"], Settings()));
        Assert.Equal(TranslationState.Failed, wait.Rows[0].State);
    }

    [Fact]
    public void Cache_DropsLeastRecentlyUsed()
    {
        var c = new TranslationCache(2);
        c.Set("a", "E", "m", "1");
        c.Set("b", "E", "m", "2");
        Assert.Equal("1", c.Get("a", "E", "m"));
        c.Set("c", "E", "m", "3");
        Assert.Equal(2, c.Count);
        Assert.Null(c.Get("b", "E", "m"));
        Assert.Equal("1", c.Get("a", "E", "m"));
    }
}

/// <summary>claude の呼び出し。偽の claude (用意した出力を返すスクリプト) を使い、通信しない。</summary>
public class ClaudeTranslatorTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("charu4translate").FullName;

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch (IOException)
        {
        }
    }

    private static string Envelope(string result, bool error = false) =>
        JsonSerializer.Serialize(new { type = "result", is_error = error, result });

    /// <summary>標準入力を in.json、引数を args.txt に残し、out.json を返す偽の claude。</summary>
    private TranslateSettings FakeClaude(string output, int exitCode = 0, string stderr = "", bool hang = false)
    {
        File.WriteAllText(Path.Combine(_dir, "out.json"), output);
        string path;
        if (OperatingSystem.IsWindows())
        {
            path = Path.Combine(_dir, "claude.cmd");
            File.WriteAllText(path, "@echo off\r\necho %*> \"%~dp0args.txt\"\r\nfindstr \"^\" > \"%~dp0in.json\"\r\n"
                + (hang ? "ping -n 30 127.0.0.1 > nul\r\n" : "")
                + (stderr.Length > 0 ? $"echo {stderr} 1>&2\r\n" : "")
                + $"type \"%~dp0out.json\"\r\nexit /b {exitCode}\r\n");
        }
        else
        {
            path = Path.Combine(_dir, "claude");
            File.WriteAllText(path, "#!/bin/sh\nd=$(dirname \"$0\")\necho \"$@\" > \"$d/args.txt\"\ncat > \"$d/in.json\"\n"
                + (hang ? "sleep 30\n" : "")
                + (stderr.Length > 0 ? $"echo '{stderr}' >&2\n" : "")
                + $"cat \"$d/out.json\"\nexit {exitCode}\n");
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
        return new TranslateSettings { Command = path };
    }

    [Fact]
    public async Task Translate_PassesJson_AndReadsResults()
    {
        var s = FakeClaude(Envelope("""{"results":[{"id":2,"translations":["bye","さようなら"]},{"id":1,"translations":["hi\nthere","やあ\nどうも"]}]}"""), stderr: "[warning] noise");
        var r = await ClaudeTranslator.TranslateAsync(["やあ\r\nどうも", "bye"], ["English", "Japanese"], s, default);
        Assert.Equal(["hi\r\nthere", "やあ\r\nどうも"], r[0]!); // 番号で対応させ、改行は原文に合わせる
        Assert.Equal(["bye", "さようなら"], r[1]!);

        using var input = JsonDocument.Parse(File.ReadAllText(Path.Combine(_dir, "in.json")));
        Assert.Equal(2, input.RootElement.GetProperty("languages").GetArrayLength());
        Assert.Equal("やあ\nどうも", input.RootElement.GetProperty("texts")[0].GetProperty("text").GetString());
        var args = File.ReadAllText(Path.Combine(_dir, "args.txt"));
        Assert.Contains("--safe-mode", args);
        Assert.Contains("--effort low", args);
        Assert.Contains("--model haiku", args);
    }

    [Fact]
    public async Task Failures_HaveReasons()
    {
        async Task<string> Error(TranslateSettings s) =>
            (await Assert.ThrowsAsync<TranslationException>(() => ClaudeTranslator.TranslateAsync(["a"], ["English"], s, default))).Message;

        Assert.Contains("Not logged in", await Error(FakeClaude(Envelope("Not logged in", error: true), exitCode: 1)));
        Assert.Contains("unknown option", await Error(FakeClaude("", exitCode: 1, stderr: "unknown option")));
        Assert.Contains("読めませんでした", await Error(FakeClaude("not json")));
        Assert.Contains("読めませんでした", await Error(FakeClaude(Envelope("Sorry, I cannot"))));
        Assert.Contains("ファイルがありません", await Error(new TranslateSettings { Command = Path.Combine(_dir, "none.exe") }));
    }

    [Fact]
    public async Task Check_SendsOnlyTheSample()
    {
        var ok = FakeClaude(Envelope("""{"results":[{"id":1,"translations":["こんにちは"]}]}"""));
        Assert.Equal("こんにちは", await ClaudeTranslator.CheckAsync(ok, default));
        Assert.Equal("""{"languages":["Japanese"],"texts":[{"id":1,"text":"Hello"}]}""", File.ReadAllText(Path.Combine(_dir, "in.json")).Trim());

        var empty = FakeClaude(Envelope("""{"results":[]}"""));
        await Assert.ThrowsAsync<TranslationException>(() => ClaudeTranslator.CheckAsync(empty, default));
    }

    [Fact]
    public async Task TimeoutAndCancel_StopTheProcess()
    {
        var s = FakeClaude("{}", hang: true);
        s.Timeout = 1;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var ex = await Assert.ThrowsAsync<TranslationException>(() => ClaudeTranslator.TranslateAsync(["a"], ["English"], s, default));
        Assert.Contains("1 秒", ex.Message);

        s.Timeout = 60;
        using var cts = new CancellationTokenSource(500);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ClaudeTranslator.TranslateAsync(["a"], ["English"], s, cts.Token));
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(20), $"{sw.Elapsed}");
    }

    [Fact]
    public void Input_KeepsJapaneseUnescaped()
    {
        Assert.Equal("""{"languages":["English"],"texts":[{"id":1,"text":"日本語 <b>\"x\""}]}""", ClaudeTranslator.BuildInput(["日本語 <b>\"x\""], ["English"]));
    }

    [Fact]
    public void ParseOutput_HandlesFenceArrayAndMissingRows()
    {
        var inner = "```json\n{\"results\":[{\"id\":1,\"translations\":[\"A\"]},{\"id\":2,\"translations\":[\"B\",\"extra\"]},{\"id\":9,\"translations\":[\"?\"]}]}\n```";
        var r = ClaudeTranslator.ParseOutput($"[{{\"type\":\"system\"}},{Envelope(inner)}]", ["a", "b", "c"], 1);
        Assert.Equal(["A"], r[0]!);
        Assert.Null(r[1]); // 訳の数が言語の数と違う
        Assert.Null(r[2]); // 欠けている
    }
}
