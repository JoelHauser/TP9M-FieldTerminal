using System;

namespace FieldTerminal.Core;

/// <summary>
/// The sway of something held in both hands while moving: once to each side and twice up and down per two steps.
/// It is a smooth curve of its own, so the jerks of the game's arms cannot come through; the arms only set its beat.
/// </summary>
public sealed class StrideSway
{
    public const float Side = 0.013f, Height = 0.010f; // metres at a full sprint
    const float Tau = MathF.PI * 2f, SprintBeat = 1.10f, WalkBeat = 0.80f; // two steps per beat, in beats a second

    private float _phase, _amount, _middle, _before;

    public float X { get; private set; }
    public float Y { get; private set; }

    /// <param name="effort">0 standing, 1 sprinting.</param>
    /// <param name="arms">How far one of the game's arms is in front of the other, in metres.</param>
    public void Update(float effort, float arms, float seconds)
    {
        effort = Math.Clamp(effort, 0f, 1f);
        _amount += (effort - _amount) * (1f - MathF.Exp(-5f * seconds));
        _phase = (_phase + Tau * (WalkBeat + (SprintBeat - WalkBeat) * effort) * seconds) % Tau;

        // Each time the arms pass each other in the same direction, move a little towards their beat.
        _middle += (arms - _middle) * (1f - MathF.Exp(-1.5f * seconds));
        float swing = arms - _middle;
        if (_before < 0f && swing >= 0f && effort > 0.2f)
        {
            float off = _phase > MathF.PI ? _phase - Tau : _phase;
            _nudge = -off * 0.35f;
        }
        _before = swing;
        float step = _nudge * (1f - MathF.Exp(-6f * seconds));
        _nudge -= step;
        _phase = (_phase + step + Tau) % Tau;

        X = MathF.Sin(_phase) * Side * _amount;
        Y = -MathF.Cos(2f * _phase) * Height * _amount;
    }

    private float _nudge;

    public void Reset() => _phase = _amount = _middle = _before = _nudge = X = Y = 0f;
}
