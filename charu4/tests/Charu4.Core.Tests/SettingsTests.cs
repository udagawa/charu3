using System.Text;
using Charu4.Core.Settings;

namespace Charu4.Core.Tests;

public class SettingsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("charu4settings").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void Defaults_WhenEmpty()
    {
        var s = Charu4Settings.FromToml(new TomlDoc(), _dir);
        Assert.Equal(88u, s.Popup.PopupKey);
        Assert.Equal(HotKeyModifiers.Alt, s.Popup.PopupKeyMod);
        Assert.Equal('V', (char)s.Keys.Default.PasteVk);
        Assert.Equal(Path.Combine(_dir, "Charu4.duckdb"), s.DataFile);
        Assert.Contains(s.MacroTemplates, t => t.Name == "西暦4桁");
        Assert.Contains(s.DataMacroTemplates, t => t.Text == "Count=" && t.Target == MacroTemplateTarget.HistoryFolder);
    }

    [Fact]
    public void DataFile_InsideIniDir_IsSavedRelative()
    {
        var ini = Path.Combine(_dir, "Charu4.toml");
        File.WriteAllText(ini, "");
        var s = Charu4Settings.Load(ini, _dir);
        s.DataFile = Path.Combine(_dir, "data", "my.duckdb");
        s.Save();
        Assert.Equal(Path.Combine("data", "my.duckdb"), TomlDoc.Load(ini).Table("data")!.GetString("data_file"));

        // フォルダごと移動しても読める
        var moved = Directory.CreateTempSubdirectory("charu4moved").FullName;
        try
        {
            File.Copy(ini, Path.Combine(moved, "Charu4.toml"));
            var m = Charu4Settings.Load(Path.Combine(moved, "Charu4.toml"), moved);
            Assert.Equal(Path.Combine(moved, "data", "my.duckdb"), m.DataFile);
            Assert.Equal(m.DataFile, m.Clone().DataFile);
        }
        finally
        {
            Directory.Delete(moved, true);
        }
    }

    [Fact]
    public void DataFile_OutsideIniDir_IsSavedAbsolute()
    {
        var ini = Path.Combine(_dir, "Charu4.toml");
        File.WriteAllText(ini, "");
        var s = Charu4Settings.Load(ini, _dir);
        var other = Path.GetFullPath(Path.Combine(_dir, "..", "elsewhere.duckdb"));
        s.DataFile = other;
        s.Save();
        Assert.Equal(other, TomlDoc.Load(ini).Table("data")!.GetString("data_file"));
    }

    [Fact]
    public void LegacyCp932Ini_IsConvertedByMigrateTool_WithWarnings()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var legacy = """
            [PouupSetting]
            PopupKey=67
            PopupKeyM=6
            PopupKeyDC=3
            CaretHoseiX=-20
            [FifoSetting]
            CopySound=1
            NoClear=1
            [KeySetting]
            KeySetCount=1
            KeySetTitle_0=秀丸
            KeySetMatch_0=2
            KeySetCode_0=2,45,4,45
            KeyMessage_0=1
            PasteMessage_0=302,0,0
            [Environment]
            DataFile=C:\Charu3\user\Charu3.c3d
            [MacroTemplate]
            Macro_01=テスト@D@abc
            """;
        var src = Path.Combine(_dir, "Charu3.ini");
        File.WriteAllBytes(src, Encoding.GetEncoding(932).GetBytes(legacy));
        var dst = Path.Combine(_dir, "appdata", "Charu4.toml");
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);

        var warnings = Charu4.Migrate.Legacy.ConvertIni(src, dst);
        Assert.Contains(warnings, w => w.Contains("PopupKeyDC"));
        Assert.Contains(warnings, w => w.Contains("CopySound"));
        Assert.Contains(warnings, w => w.Contains("Charu2Pro") && w.Contains("秀丸"));
        Assert.Contains(warnings, w => w.Contains("Charu3.c3d"));
        Assert.DoesNotContain(warnings, w => w.Contains("CaretHoseiX") || w.Contains("NoClear"));

        var text = new UTF8Encoding(false, true).GetString(File.ReadAllBytes(dst)); // UTF-8 として正しいこと
        Assert.Contains("[[app]]\ntitle = \"秀丸\"", text);
        Assert.Contains("hotkey = \"Ctrl+Shift+C\"", text);
        Assert.DoesNotContain("PouupSetting", text); // Charu4.toml は Charu4 の書式
        Assert.False(TomlDoc.Parse(text).HasErrors);

        var s = Charu4Settings.LoadOrCreate(_dir, Path.Combine(_dir, "appdata"));
        Assert.Equal(67u, s.Popup.PopupKey);
        Assert.Equal(HotKeyModifiers.Control | HotKeyModifiers.Shift, s.Popup.PopupKeyMod);
        var a = Assert.Single(s.Keys.AppKeys);
        Assert.Equal("秀丸", a.Title);
        Assert.Equal(45u, a.Key.CopyVk);
        Assert.Equal(HotKeyModifiers.Shift, a.Key.PasteMod);
        Assert.Equal(KeySendMethod.Event, a.Key.Method);
        Assert.Equal(new WindowsMessage(0x302, 0, 0), a.Key.PasteMessage);
        Assert.Equal(Path.Combine(_dir, "appdata", "Charu4.duckdb"), s.DataFile);
        Assert.Equal("テスト", s.MacroTemplates[0].Name);
        Assert.Equal("和暦", s.MacroTemplates[1].Name); // 2 番目以降は既定で補完
    }

    [Fact]
    public void Charu3Ini_IsNotImportedByApp()
    {
        File.WriteAllText(Path.Combine(_dir, "Charu3.ini"), "[PouupSetting]\nPopupKey=67\n");
        var s = Charu4Settings.LoadOrCreate(_dir, Path.Combine(_dir, "appdata"));
        Assert.NotEqual(67u, s.Popup.PopupKey);
    }

    [Fact]
    public void Charu4Toml_IsReadable_AndRoundTrips()
    {
        var path = Path.Combine(_dir, "Charu4.toml");
        File.WriteAllText(path, """
            [popup]
            hotkey = "Ctrl+Alt+NUM+"
            stock_key = ""
            [visual]
            back_color = "#102030"
            [keys]
            paste = "Shift+INSERT"
            [[app]]
            title = "ターミナル"
            match = "Backward"
            method = "Message"
            [[app]]
            title = "Excel"
            """);
        var s = Charu4Settings.Load(path, _dir);
        Assert.Null(s.LoadError);
        Assert.Equal(HotKeyModifiers.Control | HotKeyModifiers.Alt, s.Popup.PopupKeyMod);
        Assert.Equal(0x6Bu, s.Popup.PopupKey);
        Assert.Equal(0u, s.Popup.FifoKey);
        Assert.Equal(0x102030, s.Visual.BackColor);
        Assert.Equal(0x2Du, s.Keys.Default.PasteVk);
        Assert.Equal(2, s.Keys.AppKeys.Count);
        Assert.Equal(TitleMatch.Backward, s.Keys.AppKeys[0].Match);
        Assert.Equal(KeySendMethod.Message, s.Keys.AppKeys[0].Key.Method);

        s.Keys.AppKeys.RemoveAt(1);
        Assert.True(s.Save());
        var text = File.ReadAllText(path);
        Assert.DoesNotContain("Excel", text);
        var re = Charu4Settings.Load(path, _dir);
        Assert.Null(re.LoadError);
        Assert.Equal(s.Popup.PopupKey, re.Popup.PopupKey);
        Assert.Equal(s.Popup.PopupKeyMod, re.Popup.PopupKeyMod);
        Assert.Equal(0x102030, re.Visual.BackColor);
        Assert.Single(re.Keys.AppKeys);
        Assert.Equal("ターミナル", re.Keys.AppKeys[0].Title);
        Assert.Equal(s.MacroTemplates, re.MacroTemplates);
        Assert.Equal(s.DataMacroTemplates, re.DataMacroTemplates);
    }

    [Fact]
    public void Save_KeepsComments_AndUnknownKeys()
    {
        var path = Path.Combine(_dir, "Charu4.toml");
        File.WriteAllText(path, """
            # 自分用のメモ
            [general]
            to_clipboard = false   # 行末のコメント
            my_key = "そのまま"

            # ポップアップ
            [popup]
            hotkey = "Alt+X"

            # アプリごと
            [[app]]
            title = "A"   # A のコメント

            # B の前のコメント
            [[app]]
            title = "B"

            # 最後のコメント
            [template]
            """);
        var s = Charu4Settings.Load(path, _dir);
        s.Etc.ToClipboard = true;
        s.Keys.AppKeys[0].Title = "A2";
        s.Keys.AppKeys.Add(new AppKeySetting { Title = "C" });
        Assert.True(s.Save());
        var text = File.ReadAllText(path);
        Assert.Contains("# 自分用のメモ\n[general]\nto_clipboard = true   # 行末のコメント\nmy_key = \"そのまま\"\n", text);
        Assert.Contains("# ポップアップ\n[popup]\nhotkey = \"Alt+X\"", text);
        Assert.Contains("title = \"A2\"   # A のコメント", text);
        Assert.Contains("# B の前のコメント\n[[app]]\ntitle = \"B\"", text);
        Assert.Contains("# 最後のコメント\n[template]", text);
        Assert.False(TomlDoc.Parse(text).HasErrors);

        // 並び: 既存の [[app]] の後ろに足す
        Assert.True(text.IndexOf("title = \"B\"", StringComparison.Ordinal) < text.IndexOf("title = \"C\"", StringComparison.Ordinal));
        Assert.True(text.IndexOf("title = \"C\"", StringComparison.Ordinal) < text.IndexOf("# 最後のコメント", StringComparison.Ordinal));

        // 消しても他のコメントは残る
        var re = Charu4Settings.Load(path, _dir);
        Assert.Equal(new[] { "A2", "B", "C" }, re.Keys.AppKeys.Select(a => a.Title));
        re.Keys.AppKeys.RemoveAt(1);
        Assert.True(re.Save());
        text = File.ReadAllText(path);
        Assert.DoesNotContain("\"B\"", text);
        Assert.Contains("# 自分用のメモ", text);
        Assert.Contains("# 最後のコメント\n[template]", text);
        Assert.Equal(new[] { "A2", "C" }, Charu4Settings.Load(path, _dir).Keys.AppKeys.Select(a => a.Title));
    }

    [Fact]
    public void Save_WritesOnlyWhenChanged()
    {
        var path = Path.Combine(_dir, "Charu4.toml");
        var s = Charu4Settings.LoadOrCreate(_dir, _dir);
        Assert.True(s.Save()); // 初回は作る
        var first = File.ReadAllText(path);
        Assert.False(TomlDoc.Parse(first).HasErrors);

        // 手で書き換えた後、変わっていなければ書き込まない
        File.WriteAllText(path, "# 手で書いた\n" + first);
        var stamp = new DateTime(2020, 1, 1);
        File.SetLastWriteTime(path, stamp);
        var re = Charu4Settings.Load(path, _dir);
        Assert.True(re.Save());
        Assert.True(re.SaveEnv());
        Assert.Equal(stamp, File.GetLastWriteTime(path));

        re.PopupWidth = 400;
        Assert.True(re.SaveEnv());
        Assert.NotEqual(stamp, File.GetLastWriteTime(path));
        Assert.StartsWith("# 手で書いた\n", File.ReadAllText(path));
        Assert.Equal(400, Charu4Settings.Load(path, _dir).PopupWidth);
    }

    [Fact]
    public void SyntaxError_UsesDefaults_AndDoesNotOverwrite()
    {
        var path = Path.Combine(_dir, "Charu4.toml");
        const string broken = "[popup]\nhotkey = \"Ctrl+F1\"\nwidth = \n";
        File.WriteAllText(path, broken);
        var s = Charu4Settings.LoadOrCreate(_dir, Path.Combine(_dir, "appdata"));
        Assert.NotNull(s.LoadError);
        Assert.Contains("Charu4.toml(3,", s.LoadError);
        Assert.Equal(HotKeyModifiers.Alt, s.Popup.PopupKeyMod); // 既定値
        s.PopupWidth = 999;
        Assert.False(s.Save());
        Assert.False(s.SaveEnv());
        Assert.Equal(broken, File.ReadAllText(path));

        // 起動後に壊れた場合も上書きしない
        File.WriteAllText(path, "");
        var ok = Charu4Settings.Load(path, _dir);
        File.WriteAllText(path, broken);
        Assert.False(ok.Save());
        Assert.Equal(broken, File.ReadAllText(path));
    }

    [Fact]
    public void Templates_AreTableArrays_WithMultilineText()
    {
        var path = Path.Combine(_dir, "Charu4.toml");
        File.WriteAllText(path, "");
        var s = Charu4Settings.Load(path, _dir);
        s.MacroTemplates = new()
        {
            new("複数行", MacroTemplateTarget.Data, "<charuCS>\r\nvar a = \"x\\y\";\r\na\r\n</charuCS>"),
            new("1 行", MacroTemplateTarget.All, "C:\\path \"q\""),
        };
        s.DataMacroTemplates = new() { new("履歴数", MacroTemplateTarget.HistoryFolder, "Count=") };
        Assert.True(s.Save());
        var text = File.ReadAllText(path);
        Assert.Contains("[[template.macro]]\nname = \"複数行\"\ntarget = \"data\"\ntext = '''\n<charuCS>\nvar a = \"x\\y\";\na\n</charuCS>'''\n", text);
        Assert.Contains("text = 'C:\\path \"q\"'", text);
        Assert.Contains("[[template.data_macro]]\nname = \"履歴数\"\ntarget = \"history\"", text);
        Assert.True(text.IndexOf("[[template.macro]]", StringComparison.Ordinal) < text.IndexOf("[[template.data_macro]]", StringComparison.Ordinal));

        var re = Charu4Settings.Load(path, _dir);
        Assert.Equal(s.MacroTemplates, re.MacroTemplates); // 改行は CRLF に戻る
        Assert.Equal(s.DataMacroTemplates, re.DataMacroTemplates);

        // 保存し直しても変わらない
        File.SetLastWriteTime(path, new DateTime(2020, 1, 1));
        Assert.True(re.Save());
        Assert.Equal(new DateTime(2020, 1, 1), File.GetLastWriteTime(path));
    }

    [Fact]
    public void SettingsFile_WrongTypes_UseDefaults()
    {
        var path = Path.Combine(_dir, "Charu4.toml");
        File.WriteAllText(path, "[general]\nrecord_image = 0\n[popup]\nwidth = \"300\"\n");
        var s = Charu4Settings.Load(path, _dir);
        Assert.Null(s.LoadError);
        Assert.True(s.Etc.RecordImage);
        Assert.Equal(250, s.PopupWidth);
    }

    [Fact]
    public void KeySettings_ResolveByTitle()
    {
        var k = new KeySettings();
        k.AppKeys.Add(new AppKeySetting { Title = "Excel", Match = TitleMatch.Backward, Key = new CopyPasteKey { PasteVk = 1 } });
        k.AppKeys.Add(new AppKeySetting { Title = "Book", Match = TitleMatch.Forward, Key = new CopyPasteKey { PasteVk = 2 } });
        Assert.Equal(1u, k.Resolve("Book1 - Excel").PasteVk);
        Assert.Equal(2, k.ResolveAll("Book1 - Excel", k.Default).Count());
        Assert.Same(k.Default, k.Resolve("メモ帳"));
    }

    [Fact]
    public void FormatVersion_UpgradesHaveOneStepPerVersion()
    {
        Assert.True(Charu4Settings.Upgrades.Count == Charu4Settings.FormatVersion, "Upgrades の段数が FormatVersion と違う");
    }

    [Fact]
    public void FormatVersion_NewFileHasCurrentVersionAtTop()
    {
        var path = Path.Combine(_dir, "Charu4.toml");
        var s = Charu4Settings.LoadOrCreate(_dir, _dir);
        s.FilePath = path;
        s.Save();
        var text = File.ReadAllText(path);
        Assert.StartsWith($"format_version = {Charu4Settings.FormatVersion}\n", text);
    }

    [Fact]
    public void FormatVersion_OldFileIsUpgradedOnLoad()
    {
        var path = Path.Combine(_dir, "Charu4.toml");
        const string old = "# 自分のメモ\n[general]\nto_clipboard = false # コメント\n";
        File.WriteAllText(path, old);
        var s = Charu4Settings.Load(path, _dir);
        Assert.Null(s.LoadError);
        Assert.False(s.Etc.ToClipboard);

        var doc = TomlDoc.Load(path);
        Assert.Equal(Charu4Settings.FormatVersion, doc.Root.GetInt(Charu4Settings.FormatVersionKey, -1));
        Assert.True(doc.Table("popup")!.Has("hotkey")); // 足りない項目は既定値で埋める
        var text = File.ReadAllText(path);
        Assert.Contains("# 自分のメモ", text);
        Assert.Contains("to_clipboard = false # コメント", text);
        Assert.Equal(old, File.ReadAllText(path + ".v0.bak"));
    }

    [Fact]
    public void FormatVersion_NewerFileIsReadButNotSaved()
    {
        var path = Path.Combine(_dir, "Charu4.toml");
        var newer = $"format_version = {Charu4Settings.FormatVersion + 1}\n\n[general]\nto_clipboard = false\nfuture_key = 1\n";
        File.WriteAllText(path, newer);
        var s = Charu4Settings.Load(path, _dir);
        Assert.True(s.IsNewerFormat);
        Assert.NotNull(s.LoadError);
        Assert.False(s.Etc.ToClipboard);
        Assert.False(s.Save());
        Assert.Equal(newer, File.ReadAllText(path));
    }
}

public class SettingsCloneTests
{
    [Fact]
    public void Clone_IsDeepAndEqual()
    {
        var s = Charu4Settings.FromToml(new TomlDoc(), "/tmp");
        s.Keys.AppKeys.Add(new AppKeySetting { Title = "X" });
        s.Popup.PopupKey = 70;
        var c = s.Clone();
        Assert.Equal(70u, c.Popup.PopupKey);
        Assert.Equal("X", c.Keys.AppKeys.Single().Title);
        c.Keys.AppKeys[0].Title = "Y";
        Assert.Equal("X", s.Keys.AppKeys[0].Title);
        Assert.Equal(s.DataFile, c.DataFile);
    }
}
