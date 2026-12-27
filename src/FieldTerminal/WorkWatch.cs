using System.Diagnostics;

namespace FieldTerminal;

/// <summary>How long the PDA itself keeps the game busy in a frame, for the log. It costs next to nothing.</summary>
internal sealed class WorkWatch
{
    private long _spent;
    private int _open;
    private long _since;

    /// <summary>Milliseconds: the most of one frame, and the longest frame of the whole game.</summary>
    public double Most { get; private set; }
    public float LongestFrame { get; private set; }

    public readonly struct Part(WorkWatch watch) : IDisposable
    {
        public void Dispose() => watch.Stop();
    }

    public Part Measure()
    {
        if (_open++ == 0) _since = Stopwatch.GetTimestamp();
        return new Part(this);
    }

    private void Stop() { if (--_open == 0) _spent += Stopwatch.GetTimestamp() - _since; }

    /// <param name="last">How long the frame before took, in seconds.</param>
    public void NextFrame(float last)
    {
        Most = Math.Max(Most, _spent * 1000.0 / Stopwatch.Frequency);
        LongestFrame = Math.Max(LongestFrame, last * 1000f);
        _spent = 0;
    }

    public void Reset() => (_spent, Most, LongestFrame) = (0, 0, 0f);
}
