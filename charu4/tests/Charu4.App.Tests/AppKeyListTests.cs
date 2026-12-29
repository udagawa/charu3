using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Charu4.Core.Settings;
using Charu4.Views;

namespace Charu4.App.Tests;

/// <summary>アプリごとのキー設定の一覧と編集欄 (PST-09)。ウィンドウは出さずに確かめる。</summary>
public class AppKeyListTests
{
    /// <summary>別の項目に移って戻っても、両方の編集内容が残る。</summary>
    [Fact]
    public void SelectOther_KeepsEdits()
    {
        Run(t =>
        {
            t.Title.Text = "A2";
            t.Match.SelectedIndex = (int)TitleMatch.Phrase;
            t.Apps.List.SelectedIndex = 1;
            Assert.Equal("B", t.Title.Text);
            t.Title.Text = "B2";
            t.Apps.List.SelectedIndex = 0;
            Assert.Equal("A2", t.Title.Text);
            Assert.Equal((int)TitleMatch.Phrase, t.Match.SelectedIndex);
            Assert.Equal(["A2", "B2"], t.Items.Select(a => a.Title));
            Assert.Equal(TitleMatch.Phrase, t.Items[0].Match);
        });
    }

    /// <summary>一覧の表示は入力に合わせて変わる (設定にはまだ書き込まない)。</summary>
    [Fact]
    public void Typing_UpdatesRow()
    {
        Run(t =>
        {
            t.Title.Text = "A2";
            Assert.StartsWith("A2  (含む)", t.Row(0));
            t.Match.SelectedIndex = (int)TitleMatch.Phrase;
            Assert.StartsWith("A2  (完全一致)", t.Row(0));
            Assert.Equal("A", t.Items[0].Title);
            Assert.StartsWith("B  ", t.Row(1));
        });
    }

    /// <summary>設定画面の OK では、編集中の項目も書き込む。</summary>
    [Fact]
    public void ApplyPending_AppliesCurrent()
    {
        Run(t =>
        {
            t.Title.Text = "A2";
            t.Apps.ApplyPending();
            Assert.Equal(["A2", "B"], t.Items.Select(a => a.Title));
            Assert.Equal("A2", t.Title.Text);
        });
    }

    [Fact]
    public void Add_KeepsEdits_AndSelectsNew()
    {
        Run(t =>
        {
            t.Title.Text = "A2";
            Click(t.Apps.Add);
            Assert.Equal(["A2", "B", "新しいアプリ"], t.Items.Select(a => a.Title));
            Assert.Equal(3, t.Apps.List.Items.Count);
            Assert.Equal(2, t.Apps.List.SelectedIndex);
            Assert.Equal("新しいアプリ", t.Title.Text);
        });
    }

    /// <summary>編集中の項目を削除しても、隣の項目に編集内容が書き込まれない。空にしてから追加もできる。</summary>
    [Fact]
    public void Delete_RemovesOnlyCurrent()
    {
        Run(t =>
        {
            t.Title.Text = "A2";
            Click(t.Apps.Delete);
            Assert.Equal("B", Assert.Single(t.Items).Title);
            Assert.Equal("B", t.Title.Text);
            Click(t.Apps.Delete);
            Click(t.Apps.Delete);
            t.Apps.ApplyPending();
            Assert.Empty(t.Items);
            Click(t.Apps.Add);
            Assert.Single(t.Items);
            Assert.Equal("新しいアプリ", t.Title.Text);
        });
    }

    private sealed class Target
    {
        public List<AppKeySetting> Items { get; } = [new() { Title = "A" }, new() { Title = "B" }];
        public AppKeyList Apps { get; }
        public TextBox Title { get; private set; } = null!;
        public ComboBox Match { get; private set; } = null!;

        public Target()
        {
            Apps = new AppKeyList(Items, Build);
        }

        public string Row(int i) => (string)((ListBoxItem)Apps.List.Items[i]!).Content;

        private AppKeyEditor Build(AppKeySetting a)
        {
            var title = new TextBox { Text = a.Title };
            var match = new ComboBox { ItemsSource = Enum.GetNames<TitleMatch>(), SelectedIndex = (int)a.Match };
            Title = title;
            Match = match;
            var p = new StackPanel();
            p.Children.Add(title);
            p.Children.Add(match);
            return new AppKeyEditor(p, () =>
            {
                a.Title = title.Text;
                a.Match = (TitleMatch)match.SelectedIndex;
            }, () => AppKeyList.LabelOf(title.Text, match.SelectedIndex, "Ctrl+V"));
        }
    }

    private static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

    private static void Run(Action<Target> test)
    {
        using var ui = new UiThread();
        ui.Invoke(() => test(new Target()));
    }
}
