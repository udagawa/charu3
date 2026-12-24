using Charu4.Core.Data;
using Charu4.Core.Settings;

namespace Charu4.Core.Translation;

public enum TranslationState
{
    /// <summary>まだ送っていない (max_chars を超えたので自動では送らない)。</summary>
    Skipped,
    /// <summary>翻訳中。</summary>
    Running,
    /// <summary>全言語の訳がある。</summary>
    Done,
    /// <summary>失敗 (理由は <see cref="TranslationRow.Error"/>)。</summary>
    Failed,
    /// <summary>長すぎて送れない。</summary>
    TooLong,
}

/// <summary>翻訳の一覧の 1 行 (履歴 1 件)。</summary>
public sealed class TranslationRow(string source)
{
    public string Source { get; } = source;
    public TranslationState State { get; internal set; }
    /// <summary>登録した言語の順の訳。<see cref="TranslationState.Done"/> のときだけ入っている。</summary>
    public IReadOnlyList<string> Translations { get; internal set; } = Array.Empty<string>();
    public string Error { get; internal set; } = "";
}

/// <summary>訳をメモリに残す (原文・言語・モデルがキー)。上限を超えたら使っていない順に消す。ファイルには保存しない。</summary>
public sealed class TranslationCache(int capacity = 100)
{
    private readonly record struct Key(string Text, string Language, string Model);

    private readonly Dictionary<Key, LinkedListNode<(Key Key, string Value)>> _map = new();
    private readonly LinkedList<(Key Key, string Value)> _order = new();

    public int Count => _map.Count;

    public string? Get(string text, string language, string model)
    {
        if (!_map.TryGetValue(new(text, language, model), out var node))
        {
            return null;
        }
        _order.Remove(node);
        _order.AddFirst(node);
        return node.Value.Value;
    }

    public void Set(string text, string language, string model, string value)
    {
        var key = new Key(text, language, model);
        if (_map.Remove(key, out var old))
        {
            _order.Remove(old);
        }
        _map[key] = _order.AddFirst((key, value));
        while (_map.Count > capacity)
        {
            _map.Remove(_order.Last!.Value.Key);
            _order.RemoveLast();
        }
    }
}

/// <summary>翻訳の実行。引数と戻り値は <see cref="ClaudeTranslator.TranslateAsync"/> と同じ。</summary>
public delegate Task<string[]?[]> TranslateFunc(IReadOnlyList<string> texts, IReadOnlyList<string> languages, CancellationToken cancel);

/// <summary>
/// 翻訳の一覧の中身と状態。対象の履歴のうち、まだ訳していないものだけを 1 回にまとめて全言語に訳す。
/// メソッドの呼び出しと <see cref="Changed"/> は同じスレッド (App では UI スレッド) で行う。
/// </summary>
public sealed class TranslationSession
{
    /// <summary>1 件で送れる長さの上限 (文字数)。</summary>
    public const int HardLimit = 20000;

    private readonly TranslationCache _cache;
    private readonly TranslateFunc _translate;
    private readonly CancellationTokenSource _cancel = new();
    private readonly string _model;
    private readonly int _maxChars;

    public IReadOnlyList<TranslationRow> Rows { get; }
    public IReadOnlyList<string> Languages { get; }

    /// <summary>行の状態が変わった。</summary>
    public event Action? Changed;

    public TranslationSession(IReadOnlyList<string> texts, TranslateSettings settings, TranslationCache cache, TranslateFunc translate)
    {
        _cache = cache;
        _translate = translate;
        _model = settings.Model;
        _maxChars = settings.MaxChars;
        Languages = settings.Languages.Select(l => l.Name).ToList();
        Rows = texts.Select(t => new TranslationRow(t)).ToList();
        for (int i = 0; i < Rows.Count; i++)
        {
            var row = Rows[i];
            if (!LoadCached(row))
            {
                row.State = row.Source.Length > HardLimit ? TranslationState.TooLong : TranslationState.Skipped;
                row.Error = row.State == TranslationState.TooLong ? $"長すぎるため翻訳できません ({row.Source.Length:N0} 文字。上限 {HardLimit:N0} 文字)" : "";
            }
        }
    }

    /// <summary>
    /// 対象の履歴: すべての履歴フォルダのテキストを新しい順に recent 件。画像と空白だけのものは飛ばし、同じ文章は 1 件にまとめる。
    /// </summary>
    public static List<string> RecentTexts(DataTree tree, int recent) =>
        tree.All().Where(i => i.IsHistoryFolder)
            .SelectMany(f => DataTree.Walk(f.Children))
            .Where(i => i.IsData && !i.IsImage && !string.IsNullOrWhiteSpace(i.Data))
            .OrderByDescending(i => i.Created) // 同じ時刻なら並び順のまま (上が新しい)
            .Select(i => i.Data)
            .Distinct()
            .Take(Math.Clamp(recent, TranslateSettings.MinRecent, TranslateSettings.MaxRecent))
            .ToList();

    public bool IsRunning => Rows.Any(r => r.State == TranslationState.Running);

    /// <summary>翻訳中で、対象と設定が同じか (開き直したときに同じものを二重に送らない)。</summary>
    public bool IsSameAs(IReadOnlyList<string> texts, TranslateSettings settings) =>
        !_cancel.IsCancellationRequested && settings.Model == _model && settings.MaxChars == _maxChars
        && Languages.SequenceEqual(settings.Languages.Select(l => l.Name)) && Rows.Select(r => r.Source).SequenceEqual(texts);

    /// <summary>まだ訳していない行をまとめて送る。2 件目以降で max_chars を超えるものは送らない。</summary>
    public Task StartAsync() =>
        RunAsync(Rows.Where((r, i) => r.State == TranslationState.Skipped && (i == 0 || r.Source.Length <= _maxChars)).ToList());

    /// <summary>1 行だけ訳す (自動で送らなかった行の Enter、F5 の訳し直し)。翻訳中・長すぎる行では何もしない。</summary>
    public Task TranslateRowAsync(TranslationRow row) =>
        row.State is TranslationState.Running or TranslationState.TooLong ? Task.CompletedTask : RunAsync(new[] { row });

    /// <summary>翻訳中なら中止する。このセッションはもう使わない。</summary>
    public void Cancel() => _cancel.Cancel();

    private bool LoadCached(TranslationRow row)
    {
        var t = Languages.Select(l => _cache.Get(row.Source, l, _model)).ToList();
        if (t.Count == 0 || t.Contains(null))
        {
            return false;
        }
        row.Translations = t!;
        row.State = TranslationState.Done;
        return true;
    }

    private async Task RunAsync(IReadOnlyList<TranslationRow> rows)
    {
        if (rows.Count == 0 || _cancel.IsCancellationRequested)
        {
            return;
        }
        foreach (var r in rows)
        {
            r.State = TranslationState.Running;
            r.Error = "";
        }
        Changed?.Invoke();
        try
        {
            var results = await _translate(rows.Select(r => r.Source).ToList(), Languages, _cancel.Token);
            for (int i = 0; i < rows.Count; i++)
            {
                if (results[i] is not { } t)
                {
                    Fail(rows[i], "翻訳できませんでした");
                    continue;
                }
                rows[i].Translations = t;
                rows[i].State = TranslationState.Done;
                for (int l = 0; l < Languages.Count; l++)
                {
                    _cache.Set(rows[i].Source, Languages[l], _model, t[l]);
                }
            }
        }
        catch (OperationCanceledException)
        {
            foreach (var r in rows)
            {
                Fail(r, "翻訳を中止しました");
            }
        }
        catch (TranslationException ex)
        {
            foreach (var r in rows)
            {
                Fail(r, ex.Message);
            }
        }
        Changed?.Invoke();
    }

    private static void Fail(TranslationRow row, string error)
    {
        row.State = TranslationState.Failed;
        row.Translations = Array.Empty<string>();
        row.Error = error;
    }
}
