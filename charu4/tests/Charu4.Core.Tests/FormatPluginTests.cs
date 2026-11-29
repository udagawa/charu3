using System.Text;
using Charu4.Core.Data;
using Charu4.Migrate.Formats;

namespace Charu4.Core.Tests;

public sealed class FormatPluginTests : IDisposable
{
    private readonly string _dir;
    private static readonly Encoding Sjis;

    static FormatPluginTests()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Sjis = Encoding.GetEncoding(932);
    }

    public FormatPluginTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "charu4-fmt-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch
        {
            // 無視
        }
    }

    private string P(string name) => Path.Combine(_dir, name);

    private static FlatRecord R(int id, int parent, DataKind kind, string title, string data, string macro = "", IconKind icon = IconKind.Default)
        => new(id, parent, kind, icon, title, data, macro, DateTime.MinValue, DateTime.MinValue);

    /// <summary>HotClip の履歴ファイル (.hch) の実例 (旧データ互換プラグインに同梱されていたサンプルと同じ内容)。</summary>
    private static readonly byte[] SampleHch = Convert.FromBase64String(
        "SG90Q2xpcCBDbGlwYm9hcmQgSGlzdG9yeSBEYXRhIEZpbGUNChMUBQAAAGNjYw0KBQQNChMUBAAAAGJiDQoFBA0KExQDAAAAYQ0KBQQNChMUBAAAAGRkZGQFBA0KExQDAAAAY2NjBQQNChMUAgAAAGJiBQQNChMUAQAAAGEFBA0KExQPAAAAI2RlZmluZSBST09UIC0xBQQNChMUBwAAAHN0clRleHQFBA0KExQWAAAACQlzdHJUZXh0ID0gc3RyQnVmZjsNCgUEDQo=");

    /// <summary>ヘッダだけの .hch (改行は LF)。</summary>
    private static readonly byte[] HeaderOnlyHch = System.Text.Encoding.ASCII.GetBytes("HotClip Clipboard History Data File\n");

    private static void AssertValidIds(List<FlatRecord> recs)
    {
        Assert.All(recs, r => Assert.NotEqual(0, r.Id));
        Assert.Equal(recs.Count, recs.Select(r => r.Id).Distinct().Count());
        var seen = new HashSet<int>();
        foreach (var r in recs)
        {
            Assert.True(r.ParentId == -1 || seen.Contains(r.ParentId), $"parent {r.ParentId} of {r.Id} must precede it");
            seen.Add(r.Id);
        }
    }

    // ---------------------------------------------------------------- 名前

    [Theory]
    [InlineData(typeof(Charu2Format), "Charu2", "dat", true, true)]
    [InlineData(typeof(ClclFormat), "CLCL", "dat", true, false)]
    [InlineData(typeof(HotClipFormat), "hotclip", "txt", true, true)]
    [InlineData(typeof(QTClipFormat), "QTClip", "txt", true, false)]
    [InlineData(typeof(QuuiFormat), "Quui", "qui", true, true)]
    [InlineData(typeof(ToClipFormat), "ToClip", "dat", true, true)]
    public void NamesAndCapabilities(Type type, string name, string ext, bool canRead, bool canWrite)
    {
        var p = (IDataFormatPlugin)Activator.CreateInstance(type)!;
        Assert.Equal(name, p.FormatName);
        Assert.Equal(ext, p.Extension);
        Assert.Equal(canRead, p.CanRead);
        Assert.Equal(canWrite, p.CanWrite);
        if (!canWrite)
        {
            Assert.Throws<NotSupportedException>(() => p.Write(Path.Combine(Path.GetTempPath(), "x"), []));
        }
    }

    // ---------------------------------------------------------------- Charu2

    [Fact]
    public void Charu2_RoundTrip()
    {
        var recs = new List<FlatRecord>
        {
            R(10, -1, DataKind.Folder | DataKind.FolderOpen, "定型文", "move=yes", "move=yes"),
            R(11, 10, DataKind.Lock, "あいさつ", "こんにちは\r\n世界", "", IconKind.Date),
            R(12, -1, DataKind.History, "履歴", "count=20", "count=20"),
            R(13, 12, DataKind.Lock, "h1", "履歴1"),
            R(14, -1, DataKind.OneTime, "one", "ワンタイムは保存されない"),
        };
        var f = new Charu2Format();
        var path = P("c2.dat");
        f.Write(path, recs);
        var back = f.Read(path);
        Assert.Equal(recs.Take(4).ToList(), back);
    }

    [Fact]
    public void Charu2_EndClearHistoryChildrenAreNotSaved()
    {
        var recs = new List<FlatRecord>
        {
            R(1, -1, DataKind.History, "履歴", "", "count=20\r\nendclear=yes\r\n"),
            R(2, 1, DataKind.Lock, "h1", "x"),
            R(3, -1, DataKind.Lock, "keep", "y"),
        };
        var f = new Charu2Format();
        var path = P("c2.dat");
        f.Write(path, recs);
        var back = f.Read(path);
        Assert.Equal([1, 3], back.Select(r => r.Id));
        Assert.Equal(DataKind.History, back[0].Kind);
    }

    [Fact]
    public void Charu2_ReadLegacyBytes()
    {
        // 種別0(通常)/ID0 の項目、アイコン200 の履歴フォルダ
        using var ms = new MemoryStream();
        using (var w = new BinaryWriter(ms, Encoding.ASCII, true))
        {
            w.Write(2);
            void Item(byte kind, byte open, byte icon, int id, int parent, string title, string data)
            {
                w.Write(kind);
                w.Write(open);
                w.Write(icon);
                w.Write((byte)0);
                w.Write(id);
                w.Write(parent);
                var t = Sjis.GetBytes(title + "\0");
                w.Write(t.Length);
                w.Write(t);
                var d = Sjis.GetBytes(data + "\0");
                w.Write(d.Length);
                w.Write(d);
            }
            Item(2, 0, 200, 5, -1, "履歴", "count=30");
            Item(0, 0, 0, 0, -1, "通常", "データ");
        }
        var path = P("old.cdt");
        File.WriteAllBytes(path, ms.ToArray());
        var back = new Charu2Format().Read(path);
        Assert.Equal(2, back.Count);
        Assert.Equal(DataKind.History, back[0].Kind);
        Assert.Equal("count=30", back[0].Macro);
        Assert.Equal(DataKind.OneTime, back[1].Kind);
        Assert.Equal(6, back[1].Id);
        Assert.Equal("データ", back[1].Data);
        AssertValidIds(back);
    }

    [Fact]
    public void Charu2_RejectsOtherExtension()
    {
        var path = P("x.txt");
        File.WriteAllBytes(path, new byte[4]);
        Assert.Throws<InvalidDataException>(() => new Charu2Format().Read(path));
    }

    // ---------------------------------------------------------------- CLCL

    private static void ClclData(Stream s, string title, uint time, params (string Format, byte[] Data)[] formats)
    {
        void Z(string v)
        {
            var b = Sjis.GetBytes(v);
            s.Write(b);
            s.WriteByte(0);
        }
        s.WriteByte(0x01);
        Z(title);
        Z(time.ToString("x"));
        Z("window");
        s.WriteByte(0x02);
        foreach (var (fmt, data) in formats)
        {
            Z(data.Length.ToString());
            Z(fmt);
            s.WriteByte(0x03);
            s.Write(data);
        }
    }

    private static byte[] Text(string s) => Sjis.GetBytes(s + "\0");

    [Fact]
    public void Clcl_ReadHistoryAndRegist()
    {
        using (var h = File.Create(P("history.dat")))
        {
            ClclData(h, "", 0x3eb0c000, ("TEXT", Text("履歴のテキスト\r\n2行目")), ("LOCALE", [0x11, 0x04, 0, 0]));
            ClclData(h, "bmp", 0, ("BITMAP", [1, 2, 3]));
            ClclData(h, "", 0, ("UNICODE TEXT", [0x41, 0, 0, 0]), ("TEXT", Text("A")));
        }
        using (var r = File.Create(P("regist.dat")))
        {
            r.WriteByte(0x04);
            r.Write(Sjis.GetBytes("フォルダA\0"));
            ClclData(r, "登録1", 0, ("TEXT", Text("data1")));
            r.WriteByte(0x05);
            ClclData(r, "登録2", 0, ("TEXT", Text("data2")));
        }
        var recs = new ClclFormat().Read(P("history.dat"));
        AssertValidIds(recs);
        Assert.Equal(
            ["@h履歴", "履歴のテキスト\r2行目", "A", "@t登録アイテム", "フォルダA", "登録1", "登録2"],
            recs.Select(x => x.Title));
        Assert.Equal(DataKind.History, recs[0].Kind);
        Assert.Equal("count=200\r\n", recs[0].Macro);
        Assert.Equal("履歴のテキスト\r\n2行目", recs[1].Data);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(0x3eb0c000).LocalDateTime, recs[1].Created);
        Assert.Equal(recs[0].Id, recs[1].ParentId);
        Assert.Equal(DataKind.Folder, recs[3].Kind);
        Assert.Equal(recs[3].Id, recs[4].ParentId);
        Assert.Equal(recs[4].Id, recs[5].ParentId);
        Assert.Equal(recs[3].Id, recs[6].ParentId);
        Assert.Equal("data2", recs[6].Data);
    }

    // ---------------------------------------------------------------- HotClip

    [Fact]
    public void HotClip_ReadSampleHch()
    {
        File.WriteAllBytes(P("HotClip.hch"), SampleHch);
        File.WriteAllText(P("hotclip.txt"), "");
        var recs = new HotClipFormat().Read(P("hotclip.txt"));
        AssertValidIds(recs);
        Assert.Equal(11, recs.Count);
        Assert.Equal(DataKind.History, recs[0].Kind);
        Assert.Equal("count=100\r\n", recs[0].Macro);
        Assert.Equal("ccc\r\n", recs[1].Data);
        Assert.Equal("ccc\\n", recs[1].Title);
        Assert.Equal("#define ROOT -1", recs[8].Data);
        Assert.Equal("\t\tstrText = strBuff;\r\n", recs[10].Data);
        Assert.Equal("strText = strBuff;\\n", recs[10].Title);
        Assert.All(recs.Skip(1), r => Assert.Equal(recs[0].Id, r.ParentId));
    }

    [Fact]
    public void HotClip_ReadHeaderOnlyHch()
    {
        File.WriteAllBytes(P("HotClip.hch"), HeaderOnlyHch);
        File.WriteAllText(P("hotclip.txt"), "");
        var recs = new HotClipFormat().Read(P("hotclip.txt"));
        Assert.Single(recs);
        Assert.Equal(DataKind.History, recs[0].Kind);
    }

    [Fact]
    public void HotClip_ReadTemplateText()
    {
        var txt = string.Join("\r\n",
            "[#コメント",
            "[[フォルダ",
            "\tこんにちは\\n世界",
            "[<データ\\t本体\\\\n>]タイトル",
            "[=Separator=]",
            "[=Break=]",
            "]]",
            "ルート\\\\",
            "");
        File.WriteAllBytes(P("t.txt"), Sjis.GetBytes(txt));
        var recs = new HotClipFormat().Read(P("t.txt"));
        AssertValidIds(recs);
        Assert.Equal(5, recs.Count);
        Assert.Equal(R(1, -1, DataKind.Folder, "フォルダ", "フォルダ"), recs[0]);
        Assert.Equal(R(2, 1, DataKind.Lock, "こんにちは\\n世界", "こんにちは\n世界"), recs[1]);
        Assert.Equal(R(3, 1, DataKind.Lock, "タイトル", "データ\t本体\\n"), recs[2]);
        Assert.Equal(R(4, 1, DataKind.Lock, "━━━━━━━━━", ""), recs[3]);
        Assert.Equal(R(5, -1, DataKind.Lock, "ルート\\\\", "ルート\\"), recs[4]);
    }

    [Fact]
    public void HotClip_WriteRoundTripHistory()
    {
        var recs = new List<FlatRecord>
        {
            R(1, -1, DataKind.Folder, "f", ""),
            R(2, 1, DataKind.Lock, "x", "保存されない"),
            R(3, -1, DataKind.History, "履歴", "", "count=100\r\n"),
            R(4, 3, DataKind.Lock, "a", "履歴その1\r\n"),
            R(5, 3, DataKind.Lock, "b", "two"),
        };
        File.WriteAllText(P("hotclip.txt"), "");
        var f = new HotClipFormat();
        f.Write(P("hotclip.txt"), recs);
        Assert.Equal("", File.ReadAllText(P("hotclip.txt")));
        var bytes = File.ReadAllBytes(P("HotClip.hch"));
        Assert.StartsWith("HotClip Clipboard History Data File\r\n\x13\x14", Encoding.Latin1.GetString(bytes));
        var back = f.Read(P("hotclip.txt"));
        Assert.Equal(["履歴その1\r\n", "two"], back.Skip(1).Select(r => r.Data));
        Assert.Throws<InvalidOperationException>(() => f.Write(P("hotclip.txt"), recs.Take(2).ToList()));
    }

    // ---------------------------------------------------------------- QTClip

    [Fact]
    public void QTClip_Read()
    {
        var txt = string.Join("\r\n",
            "*C 履歴",
            ">フォルダ",
            "タイトル\tデータ\\n2行目\\t\\\\",
            "-",
            "\t無視",
            "*T 無視",
            "*Eマクロ\\n",
            "<",
            "*Xあい",
            "そのまま\\n",
            "");
        File.WriteAllBytes(P("q.txt"), Sjis.GetBytes(txt));
        var recs = new QTClipFormat().Read(P("q.txt"));
        AssertValidIds(recs);
        Assert.Equal(
        [
            R(1, -1, DataKind.History, "*C 履歴", "", "count=100\r\n"),
            R(2, -1, DataKind.Folder, "フォルダ", ""),
            R(3, 2, DataKind.Lock, "タイトル", "データ\n2行目\t\\"),
            R(4, 2, DataKind.Lock, "━━━━━━━━━", ""),
            R(5, 2, DataKind.Lock, "*Eマクロ\\n", "*Eマクロ\n"),
            R(6, -1, DataKind.Lock, "あ", "あ"),
            R(7, -1, DataKind.Lock, "い", "い"),
            R(8, -1, DataKind.Lock, "そのまま\\n", "そのまま\\n"),
        ], recs);
    }

    // ---------------------------------------------------------------- Quui

    [Fact]
    public void Quui_RoundTrip()
    {
        var recs = new List<FlatRecord> { R(100, -1, DataKind.Folder, "f", "") };
        for (int i = 0; i < 25; i++)
        {
            recs.Add(R(101 + i, 100, DataKind.Lock, $"タイトル{i}", $"本文{i}\r\n改行"));
        }
        var f = new QuuiFormat();
        f.Write(P("a.qui"), recs);
        var bytes = File.ReadAllBytes(P("a.qui"));
        Assert.Equal(new byte[] { 0xe7, 0x23, 0x00 }, bytes[..3]);
        Assert.Equal(new byte[] { 0x00, 0xe7, 0x23, 0x01 }, bytes[^4..]);
        var back = f.Read(P("a.qui"));
        AssertValidIds(back);
        // 履歴フォルダ + フォルダ2つ + 25 件
        Assert.Equal(28, back.Count);
        Assert.Equal(DataKind.History, back[0].Kind);
        Assert.Equal("1_Quuiデータ", back[1].Title);
        Assert.Equal("2_Quuiデータ", back[22].Title);
        var items = back.Where(r => r.Kind == DataKind.Lock).ToList();
        Assert.Equal(recs.Skip(1).Select(r => (r.Title, r.Data)), items.Select(r => (r.Title, r.Data)));
        Assert.All(items.Take(20), r => Assert.Equal(back[1].Id, r.ParentId));
        Assert.All(items.Skip(20), r => Assert.Equal(back[22].Id, r.ParentId));
    }

    // ---------------------------------------------------------------- ToClip

    [Fact]
    public void ToClip_RoundTrip()
    {
        var recs = new List<FlatRecord>
        {
            R(1, -1, DataKind.History, "履歴", "", "count=50\r\n"),
            R(2, 1, DataKind.Lock, "h", "履歴1\r\n2行目"),
            R(3, 1, DataKind.Lock, "h", "履歴2"),
            R(4, -1, DataKind.Lock, "定型1", "本文1"),
            R(5, -1, DataKind.Folder, "フォルダ", ""),
            R(6, 5, DataKind.Lock, "中身", "保存されない"),
            R(7, -1, DataKind.Lock, "定型2", "本文2"),
        };
        var f = new ToClipFormat();
        var path = P("tctext.dat");
        f.Write(path, recs);
        Assert.True(File.Exists(P("clphistry.dat")));
        Assert.True(File.Exists(P("tctitle.dat")));
        var back = f.Read(path);
        AssertValidIds(back);
        Assert.Equal(
        [
            R(1, -1, DataKind.History, "@r履歴", "", "count=50\r\n"),
            R(2, 1, DataKind.Lock, "履歴1\\n2行目", "履歴1\r\n2行目"),
            R(3, 1, DataKind.Lock, "履歴2", "履歴2"),
            // 1 件目 (%ClipHistory) は読み飛ばされる
            R(4, -1, DataKind.Lock, "定型1", "本文1"),
            R(5, -1, DataKind.Lock, "フォルダ", ""),
            R(6, -1, DataKind.Lock, "定型2", "本文2"),
        ], back);
        Assert.Throws<InvalidOperationException>(() => f.Write(path, recs.Skip(3).ToList()));
    }

    // ---------------------------------------------------------------- 判別

    [Fact]
    public void Registry_DetectsByExtensionAndName()
    {
        var path = P("data.qui");
        new QuuiFormat().Write(path, [R(1, -1, DataKind.Lock, "t", "d")]);
        Assert.Contains(FormatRegistry.Read(path, null), r => r.Data == "d");
        Assert.IsType<ClclFormat>(FormatRegistry.FindByName("clcl"));
        Assert.Throws<NotSupportedException>(() => FormatRegistry.Read(P("x.unknown"), null));
    }

    [Fact]
    public void Registry_DetectsCharu2Cdt()
    {
        Assert.IsType<Charu2Format>(Assert.Single(FormatRegistry.ByExtension("old.cdt")));
    }
}
