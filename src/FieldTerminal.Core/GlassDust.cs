using System;

namespace FieldTerminal.Core;

/// <summary>
/// Now and then a few grains of dirt, or of ash, fall on the glass and stay there until the glove brushes them off: it pushes them along in front of it, and they fall
/// over the edge. In metres from the middle of the PDA, as the player sees it.
/// </summary>
public sealed class GlassDust(Area screen, int seed = 0)
{
    public const int Most = 7;
    private const float Falls = 0.34f, Gone = 0.5f;

    public enum State { None, Falling, Lying, Pushed, Off }

    /// <param name="High">Above the glass, towards the player.</param>
    /// <param name="Turn">0 to 1, its own.</param>
    public record struct Grain(State Is, float X, float Y, float High, float Radius, float Turn, float Time, float SpeedX, float SpeedY)
    {
        public readonly bool IsSeen => Is != State.None && Time >= 0f;
    }

    private readonly Random _random = seed == 0 ? new() : new(seed);
    private bool _brushed;

    public Grain[] Grains { get; } = new Grain[Most];
    /// <summary>They are of ash and not of dirt.</summary>
    public bool IsAsh { get; private set; }
    /// <summary>So many lie on the glass or are about to.</summary>
    public int Count { get; private set; }
    /// <summary>Something has moved since the last time. To be set back by whoever draws it.</summary>
    public bool Moved { get; set; }

    /// <summary>Some fall on it, where the hand that brushes them off comes by.</summary>
    public void Fall(bool ash)
    {
        Clear();
        (IsAsh, Count) = (ash, _random.Next(3, Most + 1));
        float x = Any(0.014f) * screen.Width / 0.168f, y = 0.010f + Any(0.012f);
        for (int i = 0; i < Count; i++)
        {
            float at = Math.Clamp(x + Any(0.026f), -0.028f, 0.038f), up = Math.Clamp(y + Any(0.022f), -0.018f, 0.036f);
            Grains[i] = new(State.Falling, screen.X + at * screen.Width / 0.168f, screen.Y + up * screen.Height / 0.1108f, 0.03f, (ash ? 0.0009f : 0.0006f) + 0.0009f * Next(), Next(), -0.5f * Next(), 0f, 0f);
        }
    }

    /// <param name="downX">Which way is down on the glass, and how much of it: 0 when it lies flat.</param>
    public void Update(float seconds, float downX = 0f, float downY = -1f)
    {
        // The glove has left the glass, and what it pushed flies on.
        bool left = !_brushed;
        _brushed = false;
        if (Count == 0 && !Moved) return;
        for (int i = 0; i < Most; i++)
        {
            ref Grain g = ref Grains[i];
            if (g.Is is State.None or State.Lying) continue;
            Moved = true;
            g.Time += seconds;
            if (g.Is == State.Falling)
            {
                float t = Math.Clamp(g.Time / Falls, 0f, 1f);
                g.High = 0.03f * (1f - t * t);
                if (t >= 1f) g.Is = State.Lying;
            }
            else if (g.Is == State.Pushed && (left || g.X < screen.X - screen.Width / 2f)) (g.Is, g.Time, g.SpeedX, g.SpeedY) = (State.Off, 0f, -0.16f - 0.12f * Next(), 0.05f * Next());
            if (g.Is != State.Off) continue;
            (g.SpeedX, g.SpeedY) = (g.SpeedX + 1.6f * downX * seconds, g.SpeedY + 1.6f * downY * seconds);
            (g.X, g.Y, g.High) = (g.X + g.SpeedX * seconds, g.Y + g.SpeedY * seconds, g.High + 0.05f * seconds);
            if (g.Time < Gone) continue;
            g = default;
            Count--;
        }
    }

    /// <summary>The glove is here now: it takes along what it meets.</summary>
    public void Wipe(in Glove glove)
    {
        if (Count == 0) return;
        _brushed = true;
        for (int i = 0; i < Most; i++)
        {
            ref Grain g = ref Grains[i];
            if (g.Is is not (State.Falling or State.Lying or State.Pushed) || g.Is != State.Pushed && !glove.Covers(g.X, g.Y)) continue;
            // It rolls along just ahead of the glove, some a little further than others.
            float wide = glove.TipX - glove.HeelX, high = MathF.Max(0.01f, glove.TipY - glove.HeelY);
            float edge = glove.HeelX + (g.Y - glove.HeelY) * wide / high - glove.Reach * MathF.Sqrt(1f + wide * wide / (high * high)) - 0.004f * g.Turn;
            (g.Is, g.High, Moved) = (State.Pushed, 0f, true);
            float x = MathF.Min(g.X, edge);
            g.Turn = (g.Turn + 9f * (g.X - x)) % 1f;
            g.X = x;
        }
    }

    public void Clear()
    {
        if (Count > 0) Moved = true;
        Array.Clear(Grains, 0, Most);
        (Count, _brushed) = (0, false);
    }

    /// <summary>So many seconds until some fall again.</summary>
    public float NextIn() => 90f + 110f * Next();

    private float Next() => (float)_random.NextDouble();
    private float Any(float most) => (2f * Next() - 1f) * most;
}
