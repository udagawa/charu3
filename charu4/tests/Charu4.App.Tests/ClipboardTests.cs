using System.Runtime.InteropServices;
using Charu4.Interop;

namespace Charu4.App.Tests;

/// <summary>クリップボードの読み書き・退避/復元・除外形式・変更通知。</summary>
[Collection(DesktopCollection.Name)]
public class ClipboardTests
{
    private readonly ClipboardGuard _guard;
    private readonly ClipboardService _clip;

    public ClipboardTests(ClipboardGuard guard)
    {
        _guard = guard;
        _clip = guard.Clipboard();
    }

    [DesktopFact]
    public void Text_RoundTrip()
    {
        const string text = "日本語 ﾃｷｽﾄ 😀\r\n2 行目\t";
        Assert.True(_clip.SetText(text));
        Assert.True(_clip.TryGetText(out var got, out bool sensitive));
        Assert.Equal(text, got);
        Assert.False(sensitive);
    }

    [DesktopFact]
    public void ExcludeFormat_IsSensitive()
    {
        // パスワードマネージャーと同じく「監視アプリに渡さない」形式を付けて置く
        SetRaw(("CF_UNICODETEXT", Native.CF_UNICODETEXT, Utf16("secret")),
            ("Exclude", Native.RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"), new byte[] { 0 }));
        Assert.True(_clip.TryGetText(out var got, out bool sensitive));
        Assert.Equal("secret", got);
        Assert.True(sensitive);
    }

    [DesktopFact]
    public void Snapshot_RestoresAllFormats()
    {
        uint custom = Native.RegisterClipboardFormatW("Charu4.Test.Custom");
        var payload = new byte[] { 1, 2, 3, 4, 5 };
        SetRaw(("CF_UNICODETEXT", Native.CF_UNICODETEXT, Utf16("元のテキスト")), ("custom", custom, payload));

        var snap = _clip.Snapshot();
        Assert.True(_clip.SetText("上書き"));
        Assert.True(_clip.Restore(snap));

        Assert.Equal("元のテキスト", _clip.GetText());
        Assert.Equal(payload, ReadRaw(custom)?.Take(payload.Length).ToArray());
    }

    /// <summary>
    /// 「監視アプリに渡さない」印を中身なし (NULL) で置くアプリがある (PowerToys の Advanced Paste など)。
    /// 印は中身を読めないが、戻したときに落とすと、パスワードなどが Windows のクリップボード履歴に残る (B15)。
    /// </summary>
    [DesktopTheory]
    [InlineData("ExcludeClipboardContentFromMonitorProcessing", true)]
    [InlineData("ExcludeClipboardContentFromMonitorProcessing", false)]
    [InlineData("Clipboard Viewer Ignore", true)]
    public void Snapshot_KeepsExcludeMark_WithoutData(string mark, bool withOwner)
    {
        uint format = Native.RegisterClipboardFormatW(mark);
        SetTextWithEmptyMark("secret", format, withOwner ? _guard.Owner : 0);
        Assert.True(_clip.TryGetText(out _, out bool sensitive));
        Assert.True(sensitive, "置いた時点で印がありません");

        var snap = _clip.Snapshot();
        Assert.True(_clip.SetText("上書き"));
        Assert.True(_clip.TryGetText(out _, out sensitive));
        Assert.False(sensitive);
        Assert.True(_clip.Restore(snap));

        Assert.True(_clip.TryGetText(out var got, out sensitive));
        Assert.Equal("secret", got);
        Assert.True(sensitive, "戻したときに印が落ちました");
    }

    [DesktopFact]
    public void Snapshot_TextOnly_KeepsExcludeMark()
    {
        // 上限を超えてテキストだけ退避したときも、印を落とさない (B15)
        SetRaw(("CF_UNICODETEXT", Native.CF_UNICODETEXT, Utf16("secret")),
            ("custom", Native.RegisterClipboardFormatW("Charu4.Test.Custom"), new byte[1000]),
            ("Exclude", Native.RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"), new byte[] { 0 }));
        var snap = _clip.Snapshot(maxBytes: 100);
        Assert.Equal("secret", snap.TextOnly);
        Assert.True(_clip.SetText("上書き"));
        Assert.True(_clip.Restore(snap));

        Assert.True(_clip.TryGetText(out var got, out bool sensitive));
        Assert.Equal("secret", got);
        Assert.True(sensitive, "戻したときに印が落ちました");
    }

    [DesktopFact]
    public void Snapshot_DoesNotAddExcludeMark()
    {
        // 印の無い普通の内容には付けない
        Assert.True(_clip.SetText("普通のテキスト"));
        var snap = _clip.Snapshot();
        Assert.True(_clip.SetText("上書き"));
        Assert.True(_clip.Restore(snap));
        Assert.True(_clip.TryGetText(out var got, out bool sensitive));
        Assert.Equal("普通のテキスト", got);
        Assert.False(sensitive);
    }

    [DesktopFact]
    public void Snapshot_OwnerNotResponding_FailsAndKeepsClipboard()
    {
        // 所有者が応答しない間は退避できない。空の内容で元のデータを消さず、失敗を返す
        const string text = "消えてはいけない";
        using var owner = new BusyDelayedRenderOwner(text, busyMs: 2500, openForMs: 5000);
        owner.Start();
        var snap = _clip.Snapshot();
        Assert.True(snap.Failed);
        Assert.True(owner.Done.Wait(10000), "所有者が終わりません");
        Assert.True(owner.Flushed);

        // 書き込んでいないので、元の内容のまま
        Assert.True(_clip.Restore(snap));
        Assert.Equal(text, _clip.GetText());

        // 書き込んだ後は戻せないので失敗を返し、空の内容で上書きしない
        Assert.True(_clip.SetText("上書き"));
        Assert.False(_clip.Restore(snap));
        Assert.Equal("上書き", _clip.GetText());
    }

    [DesktopFact]
    public void Restore_TooLargeButUnchanged_KeepsClipboard()
    {
        uint custom = Native.RegisterClipboardFormatW("Charu4.Test.Custom");
        SetRaw(("custom", custom, new byte[1000]));
        var snap = _clip.Snapshot(maxBytes: 100);
        Assert.Equal("", snap.TextOnly);

        // 書き換えていなければ、退避できなかった形式を消さない
        Assert.True(_clip.Restore(snap));
        Assert.NotNull(ReadRaw(custom));

        // 書き換えた後は、テキストだけの退避に戻す
        Assert.True(_clip.SetText("上書き"));
        Assert.True(_clip.Restore(snap));
        Assert.Equal("", _clip.GetText());
    }

    [DesktopFact]
    public void Snapshot_EnhMetaFile_RespectsLimit()
    {
        const uint CF_ENHMETAFILE = 14;
        var dc = CreateEnhMetaFileW(0, null, 0, null);
        Assert.NotEqual(0, dc);
        var emf = CloseEnhMetaFile(dc);
        OpenOrFail();
        try
        {
            Native.EmptyClipboard();
            Assert.NotEqual(0, Native.SetClipboardData(CF_ENHMETAFILE, emf));
        }
        finally
        {
            Native.CloseClipboard();
        }

        Assert.Null(_clip.Snapshot().TextOnly);
        Assert.Equal("", _clip.Snapshot(maxBytes: 10).TextOnly); // 上限を超えるのでテキストだけ
    }

    [System.Runtime.InteropServices.DllImport("gdi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern nint CreateEnhMetaFileW(nint hdc, string? file, nint rect, string? description);

    [System.Runtime.InteropServices.DllImport("gdi32.dll")]
    private static extern nint CloseEnhMetaFile(nint hdc);

    [DesktopFact]
    public async Task Image_SetAndGet()
    {
        var dib = TestImages.Dib(3, 2);
        var conv = await ImageCodec.DibToPngAsync(dib);
        Assert.NotNull(conv);
        Assert.True(_clip.SetImage(dib, conv.Value.Png));

        Assert.True(_clip.TryGetImage(64 * 1024 * 1024, out var png, out _));
        Assert.NotNull(png);
        var back = await ImageCodec.PngToDibAsync(png);
        Assert.NotNull(back);
        Assert.Equal(TestImages.Pixels(dib), TestImages.Pixels(back));

        // テキストが無いので、履歴の記録ではテキストとして扱われない
        Assert.True(_clip.TryGetText(out var text, out _));
        Assert.Equal("", text);
    }

    [DesktopFact]
    public void ClipboardUpdate_IsNotified()
    {
        using var ui = new UiThread();
        int count = 0;
        var (window, service) = ui.Invoke(() =>
        {
            var w = new MessageWindow();
            w.ClipboardUpdate += () => Interlocked.Increment(ref count);
            var s = new ClipboardService(w.Handle);
            s.StartListening();
            return (w, s);
        });
        try
        {
            _clip.SetText("通知テスト " + Guid.NewGuid());
            Assert.True(TestEdit.WaitUntil(() => Volatile.Read(ref count) > 0), "WM_CLIPBOARDUPDATE が届きません");
        }
        finally
        {
            ui.Invoke(() =>
            {
                service.Dispose();
                window.Dispose();
            });
        }
    }

    /// <summary>
    /// SourceTree (WPF) からのコピーで固まった件の再現。WPF の Clipboard.SetText は OleSetClipboard (遅延レンダリング) の後、
    /// OleFlushClipboard で全形式を書き出す。開けなければ Thread.Sleep (メッセージを処理しない) で待ってやり直す。
    /// 変更通知を受けた側がその間にクリップボードを開いて GetClipboardData すると、所有者への WM_RENDERFORMAT の応答を
    /// 待ち続け、所有者はクリップボードを開けずに待ち続ける (お互いを待つ)。
    /// Windows のクリップボード履歴 (svchost) なども同じように所有者を待つことがあるので、他のプロセスに阻まれた回はやり直す。
    /// </summary>
    [DesktopFact]
    public void BusyDelayedRenderOwner_DoesNotDeadlock()
    {
        const string text = "遅延レンダリングのテキスト";
        var others = new List<uint>();
        for (int attempt = 0; attempt < 3; attempt++)
        {
            using var owner = new BusyDelayedRenderOwner(text, busyMs: 200, openForMs: 2000);
            owner.Start();

            var read = Task.Run(() => (Ok: _clip.TryGetText(out var s, out _), Text: s));
            Assert.True(owner.Done.Wait(10000), "所有者が終わりません");
            Assert.True(read.Wait(10000), "TryGetText が戻りません");
            Assert.DoesNotContain((uint)Environment.ProcessId, owner.HolderPids);
            if (owner.Flushed)
            {
                Assert.True(read.Result.Ok);
                Assert.Equal(text, read.Result.Text);
                return;
            }
            others.AddRange(owner.HolderPids);
        }
        Assert.Fail($"他のプロセスがクリップボードを開いたままで確かめられません (pid={string.Join(",", others.Distinct())})");
    }

    // ---- 生のクリップボード操作 (テスト用) ----

    private void OpenOrFail()
    {
        // 書き換えた直後は、クリップボード履歴 (svchost) や explorer が読みに来て開いていることが多いので、開けるまでやり直す
        int err = 0;
        if (!TestEdit.WaitUntil(() =>
        {
            bool ok = Native.OpenClipboard(_guard.Owner);
            err = ok ? 0 : System.Runtime.InteropServices.Marshal.GetLastPInvokeError();
            return ok;
        }))
        {
            nint holder = GetOpenClipboardWindow();
            Native.GetWindowThreadProcessId(holder, out uint pid);
            Assert.Fail($"クリップボードを開けません err={err} owner={_guard.Owner} 開いているウィンドウ={holder} pid={pid} 自分={Environment.ProcessId}");
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern nint GetOpenClipboardWindow();

    private static byte[] Utf16(string s) => System.Text.Encoding.Unicode.GetBytes(s + "\0");

    private void SetRaw(params (string Name, uint Format, byte[] Data)[] items)
    {
        OpenOrFail();
        try
        {
            Native.EmptyClipboard();
            foreach (var (name, format, data) in items)
            {
                var h = Native.GlobalAlloc(Native.GMEM_MOVEABLE, (nuint)data.Length);
                var p = Native.GlobalLock(h);
                Marshal.Copy(data, 0, p, data.Length);
                Native.GlobalUnlock(h);
                Assert.True(Native.SetClipboardData(format, h) != 0, $"SetClipboardData 失敗: {name}");
            }
        }
        finally
        {
            Native.CloseClipboard();
        }
    }

    /// <summary>テキストと、中身なし (NULL) の印を置く。owner が 0 なら所有者なしで開く (Advanced Paste と同じ)。</summary>
    private void SetTextWithEmptyMark(string text, uint mark, nint owner)
    {
        Assert.True(TestEdit.WaitUntil(() => Native.OpenClipboard(owner)), "クリップボードを開けません");
        try
        {
            Native.EmptyClipboard();
            var data = Utf16(text);
            var h = Native.GlobalAlloc(Native.GMEM_MOVEABLE, (nuint)data.Length);
            var p = Native.GlobalLock(h);
            Marshal.Copy(data, 0, p, data.Length);
            Native.GlobalUnlock(h);
            Assert.True(Native.SetClipboardData(Native.CF_UNICODETEXT, h) != 0, "SetClipboardData 失敗");
            Native.SetClipboardData(mark, 0); // 中身なしのときは成功しても 0 が返る
        }
        finally
        {
            Native.CloseClipboard();
        }
    }

    private byte[]? ReadRaw(uint format)
    {
        OpenOrFail();
        try
        {
            var h = Native.GetClipboardData(format);
            if (h == 0)
            {
                return null;
            }
            var p = Native.GlobalLock(h);
            try
            {
                var buf = new byte[(int)Native.GlobalSize(h)];
                Marshal.Copy(p, buf, 0, buf.Length);
                return buf;
            }
            finally
            {
                Native.GlobalUnlock(h);
            }
        }
        finally
        {
            Native.CloseClipboard();
        }
    }
}
