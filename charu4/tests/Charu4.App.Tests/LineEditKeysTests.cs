using System.Windows.Controls;
using System.Windows.Input;
using Charu4.Core;
using Charu4.Views;

namespace Charu4.App.Tests;

/// <summary>編集画面の行操作キー (EDIT-19 / EDIT-20)。ウィンドウは出さずに確かめる。</summary>
public class LineEditKeysTests
{
    private const string Text = "aaa\r\nbbb\r\nccc";

    [Fact]
    public void Keys()
    {
        Assert.Equal(LineEditing.Delete, LineEditKeys.Find(Key.K, ModifierKeys.Control | ModifierKeys.Shift));
        Assert.Equal(LineEditing.MoveUp, LineEditKeys.Find(Key.Up, ModifierKeys.Alt));
        Assert.Equal(LineEditing.MoveDown, LineEditKeys.Find(Key.Down, ModifierKeys.Alt));
        Assert.Null(LineEditKeys.Find(Key.K, ModifierKeys.Control));
        Assert.Null(LineEditKeys.Find(Key.D, ModifierKeys.Control | ModifierKeys.Shift));
        Assert.Null(LineEditKeys.Find(Key.Up, ModifierKeys.None));
        Assert.Null(LineEditKeys.Find(Key.Down, ModifierKeys.Alt | ModifierKeys.Shift));
        Assert.Null(LineEditKeys.Find(Key.ImeProcessed, ModifierKeys.Control | ModifierKeys.Shift));
    }

    /// <summary>続けて操作しても、1 操作が 1 回の「元に戻す」で戻る。</summary>
    [Fact]
    public void Undo_OneStepPerOperation()
    {
        Run(box =>
        {
            box.Select(6, 0);
            LineEditKeys.Apply(box, LineEditing.MoveDown);
            Assert.Equal(("aaa\r\nccc\r\nbbb", 11, 0), State(box));
            LineEditKeys.Apply(box, LineEditing.MoveUp);
            Assert.Equal((Text, 6, 0), State(box));
            LineEditKeys.Apply(box, LineEditing.Delete);
            Assert.Equal(("aaa\r\nccc", 6, 0), State(box));

            // 選択も操作前に戻る
            box.Undo();
            Assert.Equal((Text, 6, 0), State(box));
            box.Undo();
            Assert.Equal(("aaa\r\nccc\r\nbbb", 11, 0), State(box));
            box.Undo();
            Assert.Equal((Text, 6, 0), State(box));
            Assert.False(box.CanUndo);
            box.Redo();
            Assert.Equal(("aaa\r\nccc\r\nbbb", 11, 0), State(box));
        });
    }

    /// <summary>移動できないときは「元に戻す」の履歴も増やさない。</summary>
    [Fact]
    public void NothingToDo_AddsNoUndo()
    {
        Run(box =>
        {
            box.Select(0, 1);
            LineEditKeys.Apply(box, LineEditing.MoveUp);
            Assert.Equal((Text, 0, 1), State(box));
            Assert.False(box.CanUndo);
        });
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ReadOnlyOrDisabled_DoesNothing(bool readOnly, bool enabled)
    {
        Run(box =>
        {
            box.IsReadOnly = readOnly;
            box.IsEnabled = enabled;
            box.Select(6, 0);
            LineEditKeys.Apply(box, LineEditing.Delete);
            LineEditKeys.Apply(box, LineEditing.MoveUp);
            LineEditKeys.Apply(box, LineEditing.MoveDown);
            Assert.Equal((Text, 6, 0), State(box));
        });
    }

    private static (string, int, int) State(TextBox box) => (box.Text, box.SelectionStart, box.SelectionLength);

    private static void Run(Action<TextBox> test)
    {
        using var ui = new UiThread();
        ui.Invoke(() =>
        {
            var box = new TextBox { AcceptsReturn = true, Text = Text };
            // 表示しなくても「元に戻す」と行の位置が使えるように、テンプレートを当ててレイアウトする
            box.BeginInit();
            box.EndInit();
            box.Measure(new System.Windows.Size(300, 200));
            box.Arrange(new System.Windows.Rect(0, 0, 300, 200));
            test(box);
        });
    }
}
