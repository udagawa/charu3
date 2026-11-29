using System.Text;

namespace Charu4.Core.Settings;

/// <summary>
/// シンプルな INI ファイル (UTF-8 で保存)。
/// 読み込み時は UTF-8 (BOM 有無) として解釈し、不正なバイト列なら旧 Charu3 の cp932 とみなす。
/// セクション/キーは大文字小文字を区別しない。キーの順序は保持する。
/// </summary>
public sealed class IniFile
{
    private readonly List<(string Name, List<KeyValuePair<string, string>> Items)> _sections = new();

    static IniFile() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public static IniFile Load(string path)
    {
        var ini = new IniFile();
        if (!File.Exists(path))
        {
            return ini;
        }

        ini.ParseInto(DecodeText(File.ReadAllBytes(path)));
        return ini;
    }

    public static IniFile Parse(string text)
    {
        var ini = new IniFile();
        ini.ParseInto(text);
        return ini;
    }

    private void ParseInto(string text)
    {
        List<KeyValuePair<string, string>>? cur = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            var t = line.Trim();
            if (t.Length == 0 || t[0] == ';' || t[0] == '#')
            {
                continue;
            }

            if (t[0] == '[' && t.EndsWith(']'))
            {
                cur = GetOrAddSection(t[1..^1].Trim());
                continue;
            }
            int eq = line.IndexOf('=');
            if (eq < 0 || cur is null)
            {
                continue;
            }

            var key = line[..eq].Trim();
            var val = line[(eq + 1)..].Trim();
            if (val.Length >= 2 && val[0] == '"' && val[^1] == '"')
            {
                val = val[1..^1]; // GetPrivateProfileString 互換
            }

            int idx = cur.FindIndex(kv => kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (idx >= 0)
            {
                cur[idx] = new(key, val);
            }
            else
            {
                cur.Add(new(key, val));
            }
        }
    }

    /// <summary>UTF-8 として正しければ UTF-8、そうでなければ cp932 で復号。</summary>
    public static string DecodeText(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
        }

        try { return new UTF8Encoding(false, true).GetString(bytes); }
        catch (DecoderFallbackException) { return Encoding.GetEncoding(932).GetString(bytes); }
    }

    private List<KeyValuePair<string, string>> GetOrAddSection(string name)
    {
        foreach (var s in _sections)
        {
            if (s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return s.Items;
            }
        }

        var list = new List<KeyValuePair<string, string>>();
        _sections.Add((name, list));
        return list;
    }

    private List<KeyValuePair<string, string>>? FindSection(string name)
    {
        foreach (var s in _sections)
        {
            if (s.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                return s.Items;
            }
        }

        return null;
    }

    public string? Get(string section, string key)
    {
        var s = FindSection(section);
        if (s is null)
        {
            return null;
        }

        foreach (var kv in s)
        {
            if (kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                return kv.Value;
            }
        }

        return null;
    }

    public bool Has(string section, string key) => Get(section, key) is not null;

    public string GetString(string section, string key, string def) => Get(section, key) ?? def;

    /// <summary>GetPrivateProfileInt 互換 (先頭の数値部分。解析不能なら既定値)。</summary>
    public int GetInt(string section, string key, int def)
    {
        var v = Get(section, key);
        if (string.IsNullOrWhiteSpace(v))
        {
            return def;
        }

        v = v.Trim();
        if (v.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(v[2..], System.Globalization.NumberStyles.HexNumber, null, out var hx))
        {
            return hx;
        }

        int i = 0;
        if (i < v.Length && (v[i] == '-' || v[i] == '+'))
        {
            i++;
        }

        while (i < v.Length && char.IsAsciiDigit(v[i]))
        {
            i++;
        }

        return long.TryParse(v[..i], out var n) ? (int)n : def;
    }

    public void Set(string section, string key, string value)
    {
        value = value.Replace("\r", "").Replace("\n", " ");
        var s = GetOrAddSection(section);
        int idx = s.FindIndex(kv => kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
        {
            s[idx] = new(s[idx].Key, value);
        }
        else
        {
            s.Add(new(key, value));
        }
    }

    public void Set(string section, string key, int value) => Set(section, key, value.ToString());

    public void RemoveKey(string section, string key)
    {
        var s = FindSection(section);
        s?.RemoveAll(kv => kv.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
    }

    public void RemoveSection(string name)
    {
        _sections.RemoveAll(s => s.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    public IEnumerable<string> SectionNames => _sections.Select(s => s.Name).ToList();

    public IEnumerable<KeyValuePair<string, string>> Section(string name) =>
        FindSection(name) ?? Enumerable.Empty<KeyValuePair<string, string>>();

    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (var (name, items) in _sections)
        {
            sb.Append('[').Append(name).Append("]\r\n");
            foreach (var kv in items)
            {
                sb.Append(kv.Key).Append('=').Append(kv.Value).Append("\r\n");
            }

            sb.Append("\r\n");
        }
        return sb.ToString();
    }

    /// <summary>UTF-8 (BOM なし) で保存。一時ファイル経由で置き換える。</summary>
    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tmp = path + ".tmp";
        File.WriteAllText(tmp, ToString(), new UTF8Encoding(false));
        File.Move(tmp, path, overwrite: true);
    }
}
