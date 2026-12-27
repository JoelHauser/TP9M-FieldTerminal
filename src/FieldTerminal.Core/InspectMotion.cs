using System;

namespace FieldTerminal.Core;

/// <summary>
/// Looking the PDA over: a little to one side, a little to the other, then the right hand lets go and the left arm rolls
/// over, palm up, so its back can be seen. The poses were measured on the game's arm rig, so the wrist
/// never bends or turns further than a real one. Everything is added to the way it is held, so it can start and end at any moment.
/// </summary>
public sealed class InspectMotion
{
    /// <summary>The right hand is off the PDA between these, in seconds.</summary>
    public const float LetsGo = 2.75f, TakesHold = 5.90f;
    private const float Stop = 0.60f;

    // Metres and degrees from the hold, turned about the PDA's own middle as the player sees it.
    private static readonly PoseTimeline Way = new(
    [
        new(0.00f, At(0f, 0f, 0f, 0f, 0f, 0f), Ease.Linear),
        new(1.00f, At(0.020f, 0.012f, 0.008f, -2f, 22f, 4f), Ease.Sweep),
        new(1.35f, At(0.021f, 0.013f, 0.008f, -2f, 23f, 4f), Ease.Sweep),
        new(2.45f, At(-0.020f, 0.008f, 0.006f, 1f, -21f, -2f), Ease.Sweep),
        new(2.80f, At(-0.021f, 0.008f, 0.006f, 1f, -22f, -2f), Ease.Sweep),
        new(4.25f, At(-0.040f, 0.026f, 0.004f, 3f, 92f, 76f, 1f), Ease.Sweep),
        new(5.05f, At(-0.040f, 0.029f, 0.002f, 1f, 97f, 79f, 1f), Ease.Sweep),
        new(6.40f, At(0f, 0f, 0f, 0f, 0f, 0f), Ease.Sweep),
    ]);

    private float _time, _amount;
    private bool _stopping;

    public static float Length => Way.Duration;
    public bool IsOn { get; private set; }
    /// <summary>It goes on, and was not broken off.</summary>
    public bool IsRunning => IsOn && !_stopping;
    /// <summary>The left hand has the PDA alone.</summary>
    public bool FreesRight => IsRunning && _time is >= LetsGo and < TakesHold;
    /// <summary>What to add to the hold. HandAngle says how far the left arm is rolled over, 0 to 1.</summary>
    public Pose Now { get; private set; }
    /// <summary>0 to 1: how far it is away from the plain hold.</summary>
    public float Amount { get; private set; }

    public void Start()
    {
        if (IsOn) return;
        (_time, _amount, _stopping, IsOn) = (0f, 1f, false, true);
    }

    /// <summary>Back to the hold from wherever it is, without a jerk.</summary>
    public void End() => _stopping |= IsOn;

    public void Reset() => (IsOn, _stopping, _time, _amount, Now, Amount) = (false, false, 0f, 0f, default, 0f);

    public void Update(float seconds)
    {
        if (!IsOn) return;
        // Broken off, it does not go any further along its way, but fades out from there.
        if (_stopping) _amount -= seconds / Stop; else _time += seconds;
        if (_amount <= 0f || _time >= Length) { Reset(); return; }
        float s = _amount * _amount * (3f - 2f * _amount), edge = Math.Min(_time, Length - _time) / 0.6f;
        Now = Pose.Add(default, Way.Sample(_time), s);
        edge = Math.Clamp(edge, 0f, 1f);
        Amount = edge * edge * (3f - 2f * edge) * s;
    }

    private static Pose At(float x, float y, float z, float pitch, float yaw, float roll, float over = 0f) => new(x, y, z, pitch, yaw, roll, over, 0f, 0f, 0f);
}
