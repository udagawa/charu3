using System.Text;
using Charu4.Core.Settings;

namespace Charu4.Core.Tests;

public class SettingsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("charu4ini").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    [Fact]
    public void Defaults_WhenEmpty()
    {
        var s = Charu4Settings.FromIni(new IniFile(), _dir);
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
        var ini = Path.Combine(_dir, "Charu4.ini");
        File.WriteAllText(ini, "");
        var s = Charu4Settings.Load(ini, _dir);
        s.DataFile = Path.Combine(_dir, "data", "my.duckdb");
        s.Save();
        Assert.Contains("DataFile=" + Path.Combine("data", "my.duckdb"), File.ReadAllText(ini));

        // フォルダごと移動しても読める
        var moved = Directory.CreateTempSubdirectory("charu4moved").FullName;
        try
        {
            File.Copy(ini, Path.Combine(moved, "Charu4.ini"));
            var m = Charu4Settings.Load(Path.Combine(moved, "Charu4.ini"), moved);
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
        var ini = Path.Combine(_dir, "Charu4.ini");
        File.WriteAllText(ini, "");
        var s = Charu4Settings.Load(ini, _dir);
        var other = Path.GetFullPath(Path.Combine(_dir, "..", "elsewhere.duckdb"));
        s.DataFile = other;
        s.Save();
        Assert.Contains("DataFile=" + other, File.ReadAllText(ini));
    }

    [Fact]
    public void LegacyCp932Ini_IsReadAndSavedAsUtf8()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        var legacy = """
            [PouupSetting]
            PopupKey=67
            PopupKeyM=6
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
        File.WriteAllBytes(Path.Combine(_dir, "Charu3.ini"), Encoding.GetEncoding(932).GetBytes(legacy));
        var s = Charu4Settings.LoadOrCreate(_dir, Path.Combine(_dir, "appdata"));
        Assert.Equal(67u, s.Popup.PopupKey);
        Assert.Equal(HotKeyModifiers.Control | HotKeyModifiers.Shift, s.Popup.PopupKeyMod);
        var a = Assert.Single(s.Keys.AppKeys);
        Assert.Equal("秀丸", a.Title);
        Assert.Equal(45u, a.Key.CopyVk);
        Assert.Equal(HotKeyModifiers.Shift, a.Key.PasteMod);
        Assert.Equal(KeySendMethod.Charu2Pro, a.Key.Method);
        Assert.Equal(@"C:\Charu3\user\Charu3.c3d", s.LegacyDataFile);
        Assert.EndsWith("Charu4.duckdb", s.DataFile);
        Assert.Equal("テスト", s.MacroTemplates[0].Name);
        Assert.Equal("和暦(令和)", s.MacroTemplates[1].Name); // 2 番目以降は既定で補完

        s.Save();
        var bytes = File.ReadAllBytes(Path.Combine(_dir, "appdata", "Charu4.ini"));
        var text = new UTF8Encoding(false, true).GetString(bytes); // UTF-8 として正しいこと
        Assert.Contains("KeySetTitle_0=秀丸", text);

        var re = Charu4Settings.LoadOrCreate(_dir, Path.Combine(_dir, "appdata"));
        Assert.Equal("秀丸", re.Keys.AppKeys[0].Title);
        Assert.Equal(new WindowsMessage(0x302, 0, 0), re.Keys.AppKeys[0].Key.PasteMessage);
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
}

public class SettingsCloneTests
{
    [Fact]
    public void Clone_IsDeepAndEqual()
    {
        var s = Charu4Settings.FromIni(new IniFile(), "/tmp");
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
