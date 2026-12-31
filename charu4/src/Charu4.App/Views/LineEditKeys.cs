using System.Windows.Controls;
using System.Windows.Input;
using Charu4.Core;

namespace Charu4.Views;

/// <summary>複数行のテキスト欄の行操作キー: Ctrl+Shift+K (行を削除)、Alt+↑/↓ (行を移動)。</summary>
internal static class LineEditKeys
{
    public static void Attach(TextBox box)
    {
        box.PreviewKeyDown += (_, e) =>
        {
            // Alt を押している間は Key.System になる。日本語入力の変換中 (Key.ImeProcessed) は対象外
            var key = e.Key == Key.System ? e.SystemKey : e.Key;
            if (Find(key, Keyboard.Modifiers) is { } edit)
            {
                Apply(box, edit);
                e.Handled = true;
            }
        };
    }

    /// <summary>キーに当たる行操作。なければ null。</summary>
    public static Func<string, int, int, LineEdit?>? Find(Key key, ModifierKeys modifiers) => (key, modifiers) switch
    {
        (Key.K, ModifierKeys.Control | ModifierKeys.Shift) => LineEditing.Delete,
        (Key.Up, ModifierKeys.Alt) => LineEditing.MoveUp,
        (Key.Down, ModifierKeys.Alt) => LineEditing.MoveDown,
        _ => null,
    };

    /// <summary>行操作を 1 回の「元に戻す」で戻せる形で反映する。</summary>
    public static void Apply(TextBox box, Func<string, int, int, LineEdit?> edit)
    {
        if (box.IsReadOnly || !box.IsEnabled || edit(box.Text, box.SelectionStart, box.SelectionLength) is not { } r)
        {
            return;
        }
        // Text に代入すると本文全体の置き換えになるので、変わる範囲だけを選択して置き換える
        // DeclareChangeBlock でまとめると、元に戻したときに選択も操作前に戻る
        using (box.DeclareChangeBlock())
        {
            box.Select(r.Start, r.Length);
            box.SelectedText = r.Replacement;
            box.Select(r.SelectionStart, r.SelectionLength);
        }
        int line = box.GetLineIndexFromCharacterIndex(r.SelectionStart);
        if (line >= 0)
        {
            box.ScrollToLine(line);
        }
    }
}
