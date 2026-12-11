using System.Reflection;
using Charu4.Core.Settings;

namespace Charu4.Core.Tests;

/// <summary>
/// Charu4.toml の書式の版 (format_version) と、古い版からの変換のテスト。
/// Charu4Settings.Upgrades に段を足したら、その段のテスト VersionUp_{旧版}_to_{新版} をここに足す
/// (無いと <see cref="EveryUpgradeStep_HasVersionUpTest"/> が失敗する)。
/// </summary>
public class SettingsFormatVersionTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("charu4format").FullName;
    private string SettingsPath => Path.Combine(_dir, Charu4Settings.FileName);

    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    /// <summary>版 from の文書に Upgrades[from] (from → from+1) の 1 段だけをかける。</summary>
    private static TomlDoc VersionUp(int from, string toml)
    {
        var doc = TomlDoc.Parse(toml);
        Charu4Settings.Upgrades[from](doc);
        return doc;
    }

    // ------------------------------------------------------------
    // 段ごとのテスト (Upgrades に段を足したらここに足す)

    [Fact]
    public void VersionUp_0_to_1()
    {
        // format_version を入れる前の版。項目は変わらない
        const string v0 = "# メモ\n[general]\nto_clipboard = false # コメント\n";
        var doc = VersionUp(0, v0);
        Assert.Equal(v0, doc.ToString());
    }

    // ------------------------------------------------------------
    // 仕組みのテスト

    [Fact]
    public void EveryUpgradeStep_HasVersionUpTest()
    {
        var names = GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(m => m.GetCustomAttribute<FactAttribute>() is not null)
            .Select(m => m.Name)
            .ToHashSet();
        var missing = Enumerable.Range(0, Charu4Settings.FormatVersion)
            .Select(v => $"VersionUp_{v}_to_{v + 1}")
            .Where(n => !names.Contains(n))
            .ToList();
        Assert.True(missing.Count == 0, $"変換の段のテストがありません: {string.Join(", ", missing)}");
    }

    [Fact]
    public void Upgrades_RunInOrderFromFileVersion()
    {
        var done = new List<int>();
        Action<TomlDoc> Step(int n) => doc =>
        {
            done.Add(n);
            doc.Root.Set("v", n + 1);
        };
        var steps = new[] { Step(0), Step(1), Step(2), Step(3) };

        // 版 1 の文書を版 4 のアプリで読む → 1→2→3→4
        var doc = TomlDoc.Parse("format_version = 1\n");
        Charu4Settings.ApplyUpgrades(doc, 1, steps);
        Assert.Equal([1, 2, 3], done);
        Assert.Equal(4, doc.Root.GetInt("v", -1));

        // 今の版以上なら何もしない
        done.Clear();
        Charu4Settings.ApplyUpgrades(doc, 4, steps);
        Charu4Settings.ApplyUpgrades(doc, 5, steps);
        Assert.Empty(done);
    }

    [Fact]
    public void NewFile_HasCurrentVersionAtTop()
    {
        var s = Charu4Settings.LoadOrCreate(_dir, _dir);
        s.FilePath = SettingsPath;
        s.Save();
        Assert.StartsWith($"format_version = {Charu4Settings.FormatVersion}\n", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public void MissingFile_IsNotCreatedByLoad()
    {
        var s = Charu4Settings.Load(SettingsPath, _dir);
        Assert.Null(s.LoadError);
        Assert.Null(s.UpgradedFrom);
        Assert.False(File.Exists(SettingsPath));
        Assert.False(File.Exists(SettingsPath + ".v0.bak"));
    }

    [Fact]
    public void OldFile_IsRewrittenOnLoad_KeepingCommentsAndBackup()
    {
        var path = SettingsPath;
        const string old = "# 自分のメモ\n[general]\nto_clipboard = false # コメント\n";
        File.WriteAllText(path, old);
        var s = Charu4Settings.Load(path, _dir);
        Assert.Null(s.LoadError);
        Assert.False(s.Etc.ToClipboard);
        Assert.Equal(0, s.UpgradedFrom);

        var doc = TomlDoc.Load(path);
        Assert.Equal(Charu4Settings.FormatVersion, doc.Root.GetInt(Charu4Settings.FormatVersionKey, -1));
        Assert.True(doc.Table("popup")!.Has("hotkey")); // 足りない項目は既定値で埋める
        var text = File.ReadAllText(path);
        Assert.Contains("# 自分のメモ", text);
        Assert.Contains("to_clipboard = false # コメント", text);
        Assert.Equal(old, File.ReadAllText(path + ".v0.bak"));

        // 2 回目は書き直さない (.bak も作らない)
        File.Delete(path + ".v0.bak");
        Assert.Null(Charu4Settings.Load(path, _dir).UpgradedFrom);
        Assert.False(File.Exists(path + ".v0.bak"));
    }

    [Fact]
    public void NewerFile_IsReadButNotSaved()
    {
        var newer = $"format_version = {Charu4Settings.FormatVersion + 1}\n\n[general]\nto_clipboard = false\nfuture_key = 1\n";
        File.WriteAllText(SettingsPath, newer);
        var s = Charu4Settings.Load(SettingsPath, _dir);
        Assert.True(s.IsNewerFormat);
        Assert.NotNull(s.LoadError);
        Assert.False(s.Etc.ToClipboard);
        Assert.False(s.Save());
        Assert.Equal(newer, File.ReadAllText(SettingsPath));
    }
}
