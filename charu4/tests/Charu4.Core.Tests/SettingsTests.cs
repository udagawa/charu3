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
        var dst = Path.Combine(_dir, "appdata", "Charu4.ini");
        Directory.CreateDirectory(Path.GetDirectoryName(dst)!);

        var warnings = Charu4.Migrate.Legacy.ConvertIni(src, dst);
        Assert.Contains(warnings, w => w.Contains("PopupKeyDC"));
        Assert.Contains(warnings, w => w.Contains("CopySound"));
        Assert.Contains(warnings, w => w.Contains("Charu2Pro") && w.Contains("秀丸"));
        Assert.Contains(warnings, w => w.Contains("Charu3.c3d"));
        Assert.DoesNotContain(warnings, w => w.Contains("CaretHoseiX") || w.Contains("NoClear"));

        var text = new UTF8Encoding(false, true).GetString(File.ReadAllBytes(dst)); // UTF-8 として正しいこと
        Assert.Contains("[App1]\r\nTitle=秀丸", text);
        Assert.Contains("HotKey=Ctrl+Shift+C", text);
        Assert.DoesNotContain("PouupSetting", text); // Charu4.ini は Charu4 の書式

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
    public void Charu4Ini_IsReadable_AndRoundTrips()
    {
        var ini = Path.Combine(_dir, "Charu4.ini");
        File.WriteAllText(ini, """
            [Popup]
            HotKey=Ctrl+Alt+NUM+
            StockKey=
            [Visual]
            BackColor=#102030
            [Keys]
            Paste=Shift+INSERT
            [App1]
            Title=ターミナル
            Match=Backward
            Method=Message
            [App2]
            Title=Excel
            """);
        var s = Charu4Settings.Load(ini, _dir);
        Assert.Equal(HotKeyModifiers.Control | HotKeyModifiers.Alt, s.Popup.PopupKeyMod);
        Assert.Equal(0x6Bu, s.Popup.PopupKey);
        Assert.Equal(0u, s.Popup.FifoKey);
        Assert.Equal(0x102030, s.Visual.BackColor);
        Assert.Equal(0x2Du, s.Keys.Default.PasteVk);
        Assert.Equal(2, s.Keys.AppKeys.Count);
        Assert.Equal(TitleMatch.Backward, s.Keys.AppKeys[0].Match);
        Assert.Equal(KeySendMethod.Message, s.Keys.AppKeys[0].Key.Method);

        s.Keys.AppKeys.RemoveAt(1);
        s.Save();
        var text = File.ReadAllText(ini);
        Assert.DoesNotContain("[App2]", text);
        var re = Charu4Settings.Load(ini, _dir);
        Assert.Equal(s.Popup.PopupKey, re.Popup.PopupKey);
        Assert.Equal(s.Popup.PopupKeyMod, re.Popup.PopupKeyMod);
        Assert.Equal(0x102030, re.Visual.BackColor);
        Assert.Single(re.Keys.AppKeys);
        Assert.Equal("ターミナル", re.Keys.AppKeys[0].Title);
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
