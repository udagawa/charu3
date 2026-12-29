namespace Charu4.Core.Macro;

/// <summary>$SHELL で起動したプログラムの準備ができるまでの待ち。</summary>
public static class LaunchWait
{
    private const int SliceMs = 50;

    /// <summary>
    /// 入力待ちになる・別のウィンドウが前面に来る・時間切れのどれかまで待つ。
    /// Windows 11 の notepad.exe のように、別のプロセスを起動するだけで自分は入力待ちにならないものは、
    /// 前面の変化を見ないと、起動したアプリを閉じるまで (または時間切れまで) 待ってしまう。
    /// </summary>
    /// <param name="waitForInputIdle">指定したミリ秒まで入力待ちを待つ (Process.WaitForInputIdle)。</param>
    /// <param name="foregroundChanged">起動前と別のウィンドウが前面に来たか。</param>
    public static void Wait(Func<int, bool> waitForInputIdle, Func<bool> foregroundChanged, int timeoutMs)
    {
        try
        {
            for (int waited = 0; waited < timeoutMs; waited += SliceMs)
            {
                if (waitForInputIdle(SliceMs) || foregroundChanged())
                {
                    return;
                }
            }
        }
        catch (InvalidOperationException)
        {
            // 画面のないプログラム (cmd など) か、もう終了した。起動はできているので、待たずに続ける
        }
    }
}
