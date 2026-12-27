using System.Diagnostics;
using System.Reflection;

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

/// <summary>
/// .NET compiles a method when it runs for the first time. Taking the PDA out runs hundreds of them in one frame, and so does opening a page. So all
/// of them are compiled ahead, a few in every frame from the game's start on, without running them.
/// </summary>
internal sealed class FirstRuns
{
    private const double MostMilliseconds = 1.0;

    private readonly Stopwatch _watch = new();
    private IEnumerator<MethodBase>? _methods = All().GetEnumerator();
    private int _count, _failed;
    private double _spent;

    /// <summary>Every frame.</summary>
    public void Step()
    {
        if (_methods == null) return;
        _watch.Restart();
        bool more = true;
        try
        {
            while (_watch.Elapsed.TotalMilliseconds < MostMilliseconds && (more = _methods.MoveNext()))
            {
                // Whatever cannot be compiled now says so itself once it is needed.
                try { _methods.Current.MethodHandle.GetFunctionPointer(); _count++; } // 4.1: Mono's PrepareMethod does nothing
                catch (Exception) { _failed++; }
            }
        }
        catch (Exception e)
        {
            more = false;
            Plugin.Logger.LogWarning($"Compiling ahead stopped, the first time out may stutter: {e.Message}");
        }
        _spent += _watch.Elapsed.TotalMilliseconds;
        if (more) return;
        _methods = null;
        Plugin.Logger.LogInfo($"Compiled ahead: {_count} methods in {_spent:F0} ms{(_failed > 0 ? $", {_failed} could not be" : "")}");
    }

    private static IEnumerable<MethodBase> All()
    {
        const BindingFlags own = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (Assembly assembly in (Assembly[])[typeof(FirstRuns).Assembly, typeof(Core.PosePlayer).Assembly])
        foreach (Type type in assembly.GetTypes())
        {
            if (type.ContainsGenericParameters || type.TypeInitializer != null) continue; // 4.1: Mono would also run that one, long before the game is ready for it
            foreach (MethodBase method in type.GetMethods(own).Cast<MethodBase>().Concat(type.GetConstructors(own)))
                if (!method.IsAbstract && !method.ContainsGenericParameters) yield return method;
        }
    }
}
