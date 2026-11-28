using Charu4.Core.Settings;

namespace Charu4.Core.Macro;

/// <summary>キー名 ⇔ 仮想キーコード (旧 m_keyStruct / getKeycode)。</summary>
public static class KeyNames
{
    private static readonly Dictionary<string, int> NameToVk = Build();

    /// <summary>1 文字キーの解決 (App 側で VkKeyScanEx を差し込む)。null なら英数字のみ。</summary>
    public static Func<char, int>? CharResolver { get; set; }

    private static Dictionary<string, int> Build()
    {
        var d = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0x60; i <= 0x69; i++)
        {
            d[$"NUM{i - 0x60}"] = i;
        }

        for (int i = 0x70; i <= 0x87; i++)
        {
            d[$"F{i - 0x6f}"] = i;
        }

        int[] codes = { 0x08, 0x09, 0x0c, 0x0d, 0x10, 0x11, 0x12, 0x13, 0x14, 0x1B, 0x20, 0x21, 0x22, 0x23, 0x24, 0x25,
                        0x26, 0x27, 0x28, 0x29, 0x2b, 0x2c, 0x2d, 0x2e, 0x2f, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F, 0x90,
                        0x91, 0x92, 0xBB, 0xBC };
        string[] names = { "BS", "TAB", "CLEAR", "ENTER", "SHIFT", "CTRL", "ALT", "PAUSE",
                           "CAPSLOCK", "ESC", "SPACE", "PAGEUP", "PAGEDOWN", "END", "HOME", "LEFT",
                           "UP", "RIGHT", "DOWN", "SELECT", "EXECUTE", "PRINTSCREEN", "INSERT", "DEL",
                           "HELP", "NUM*", "NUM+", "NUMSEP", "NUM-", "NUM.", "NUM/", "NUMLOCK",
                           "SCROLLLOCK", "NUM=", "SEMICOLON", "COMMA" };
        for (int i = 0; i < codes.Length; i++)
        {
            d[names[i]] = codes[i];
        }
        // Charu4 追加の別名
        d["WIN"] = 0x5B; d["APPS"] = 0x5D; d["DELETE"] = 0x2E; d["RETURN"] = 0x0D; d["ESCAPE"] = 0x1B;
        d["BACKSPACE"] = 0x08; d["CONTROL"] = 0x11; d["PGUP"] = 0x21; d["PGDN"] = 0x22;
        d["NONCONVERT"] = 0x1D; d["CONVERT"] = 0x1C; d["KANA"] = 0x15; d["KANJI"] = 0x19;
        return d;
    }

    /// <summary>キー名から VK を取得。"0x41" 形式、1 文字、名前に対応。不明は 0。</summary>
    public static int ToVk(string name)
    {
        name = name.Trim();
        if (name.Length == 0)
        {
            return 0;
        }

        if (name.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(name[2..], System.Globalization.NumberStyles.HexNumber, null, out var hex) && hex > 0)
        {
            return hex & 0xff;
        }

        if (name.Length == 1)
        {
            char c = name[0];
            if (CharResolver is { } r) { int v = r(c); if (v > 0)
                {
                    return v;
                }
            }
            if (char.IsAsciiLetter(c))
            {
                return char.ToUpperInvariant(c);
            }

            if (char.IsAsciiDigit(c))
            {
                return c;
            }

            return 0;
        }
        return NameToVk.TryGetValue(name, out var vk) ? vk : 0;
    }

    /// <summary>VK から表示名 (設定画面用)。</summary>
    public static string ToName(int vk)
    {
        if (vk is >= 'A' and <= 'Z' or >= '0' and <= '9')
        {
            return ((char)vk).ToString();
        }

        foreach (var kv in NameToVk)
        {
            if (kv.Value == vk)
            {
                return kv.Key;
            }
        }

        return $"0x{vk:X2}";
    }
}

/// <summary>ホットキー文字列 ("ctrl+shift+F1", "ALT*2" 等) の解析結果。</summary>
public readonly record struct HotKeySpec(HotKeyModifiers Modifiers, int Vk, bool IsDoubleTap)
{
    /// <summary>旧 convHotKeyConf。</summary>
    public static HotKeySpec Parse(string text)
    {
        var s = text.ToUpperInvariant();
        int plus = s.LastIndexOf('+');
        if (plus < 0)
        {
            var t = s.Trim();
            var mod = t switch
            {
                "SHIFT*2" => HotKeyModifiers.Shift,
                "CTRL*2" => HotKeyModifiers.Control,
                "ALT*2" => HotKeyModifiers.Alt,
                _ => HotKeyModifiers.None,
            };
            if (mod != HotKeyModifiers.None)
            {
                return new(mod, 0, true);
            }

            return new(HotKeyModifiers.None, KeyNames.ToVk(t), false);
        }
        var vkName = s[(plus + 1)..].Trim();
        var head = s[..plus];
        // "ctrl++" のように '+' キー自体を指定した場合
        if (vkName.Length == 0 && head.EndsWith('+')) { vkName = "NUM+"; head = head[..^1]; }
        var m = HotKeyModifiers.None;
        if (head.Contains("SHIFT"))
        {
            m |= HotKeyModifiers.Shift;
        }

        if (head.Contains("CTRL"))
        {
            m |= HotKeyModifiers.Control;
        }

        if (head.Contains("ALT"))
        {
            m |= HotKeyModifiers.Alt;
        }

        if (head.Contains("WIN"))
        {
            m |= HotKeyModifiers.Win;
        }

        return new(m, KeyNames.ToVk(vkName), false);
    }

    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotKeyModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (Modifiers.HasFlag(HotKeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (Modifiers.HasFlag(HotKeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (Modifiers.HasFlag(HotKeyModifiers.Win))
        {
            parts.Add("Win");
        }

        if (IsDoubleTap)
        {
            return $"{parts.FirstOrDefault()}*2";
        }

        parts.Add(Vk == 0 ? "(なし)" : KeyNames.ToName(Vk));
        return string.Join("+", parts);
    }
}

/// <summary>キーマクロ "キー,キー;回数;待ちms" (旧 execKeyMacro の書式)。</summary>
public sealed record KeyMacro(IReadOnlyList<int> Keys, int Count, int SleepMs)
{
    public static KeyMacro Parse(string text)
    {
        var parts = text.Split(';');
        int count = 1, sleep = 0;
        if (parts.Length >= 2) { count = Math.Min(Data.DataOptions.Atoi(parts[1]), 256); }
        if (parts.Length >= 3) { sleep = Math.Min(Data.DataOptions.Atoi(parts[2]), 10000); }
        var keys = new List<int>();
        foreach (var k in parts[0].Split(','))
        {
            if (k.Trim().Length == 0)
            {
                break;
            }

            keys.Add(KeyNames.ToVk(k));
            if (keys.Count >= 16)
            {
                break;
            }
        }
        return new KeyMacro(keys, Math.Max(count, 0), Math.Max(sleep, 0));
    }
}
