using System;

namespace FieldTerminal.Core;

/// <summary>
/// What hands do while their owner reads: every few seconds the PDA sinks or tilts a touch to rest differently, and now and
/// then one hand loosens its fingers and takes hold again. Small enough to go on reading.
/// </summary>
public sealed class IdleMotion(int seed = 0)
{
    private readonly Random _random = seed == 0 ? new() : new(seed);
    private Pose _from, _to;
    private float _at, _takes = 1f, _rests = 2.5f, _left = 9f, _right = 9f;
    private bool _lastLeft;

    /// <summary>To be added to the way it is held.</summary>
    public Pose Now { get; private set; }
    /// <summary>0 to 1: how far the fingers of a hand are loosened.</summary>
    public float LeftLoose => Loose(_left);
    public float RightLoose => Loose(_right);

    /// <param name="calm">The player does something with it: it goes back to the middle and stays there.</param>
    public void Update(float seconds, bool calm)
    {
        _at += seconds;
        (_left, _right) = (_left + seconds, _right + seconds);
        if (calm && !_to.Equals(default)) Go(default, 0.9f);
        else if (!calm && _at >= _takes + _rests)
        {
            Go(new Pose(Any(0.0070f), Any(0.0045f) - 0.0015f, Any(0.0050f), Any(1.6f), Any(2.4f), Any(2.6f), 0f, 0f, 0f, 0f), 1.1f + 0.8f * _random.NextSingle());
            if (_random.NextSingle() < 0.5f) { if (_lastLeft = !_lastLeft) _left = -0.15f; else _right = -0.15f; }
        }
        float u = Math.Clamp(_at / _takes, 0f, 1f);
        Now = Pose.Lerp(_from, _to, u * u * u * (10f + u * (-15f + 6f * u)));
        // Taking hold again presses it down for a moment.
        Now = Now with { Y = Now.Y - 0.0016f * (LeftLoose + RightLoose), Roll = Now.Roll + 0.7f * (LeftLoose - RightLoose) };
    }

    public void Reset() => (_from, _to, Now, _at, _takes, _rests, _left, _right) = (default, default, default, 0f, 1f, 2.5f, 9f, 9f);

    private void Go(Pose to, float takes)
    {
        float u = Math.Clamp(_at / _takes, 0f, 1f);
        (_from, _to, _at, _takes, _rests) = (Pose.Lerp(_from, _to, u * u * u * (10f + u * (-15f + 6f * u))), to, 0f, takes, 2.5f + 4.5f * _random.NextSingle());
    }

    private float Any(float most) => (2f * _random.NextSingle() - 1f) * most;

    private static float Loose(float t) => t is <= 0f or >= 0.9f ? 0f : 0.5f - 0.5f * MathF.Cos(t / 0.9f * 2f * MathF.PI);
}
