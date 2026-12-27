using System;

namespace FieldTerminal.Core;

public enum BootStage { None, Closing, Dark, Loading, Opening }

/// <summary>
/// The PDA restarts with another interface: the old page closes, it is dark for a moment, the new one loads and opens. The page is
/// changed while it is dark, so nobody sees it being built, and a slow frame there never skips a part.
/// </summary>
public sealed class Reboot
{
    public const float Closing = 0.30f, Dark = 0.35f, Loading = 1.90f, Opening = 0.30f;

    private float _time;
    public BootStage Stage { get; private set; }
    public bool IsOn => Stage != BootStage.None;
    /// <summary>How far this stage has come, 0 to 1.</summary>
    public float Part => Stage == BootStage.None ? 0f : Math.Clamp(_time / Length(Stage), 0f, 1f);

    public void Start() { if (!IsOn) Enter(BootStage.Closing); }
    public void End() => Enter(BootStage.None);

    /// <summary>Returns true in the step in which it has just become dark: the time to change the page.</summary>
    public bool Update(float seconds)
    {
        if (!IsOn) return false;
        _time += Math.Min(seconds, 0.1f);
        if (_time < Length(Stage)) return false;
        Enter(Stage == BootStage.Opening ? BootStage.None : Stage + 1);
        return Stage == BootStage.Dark;
    }

    private static float Length(BootStage stage) => stage switch { BootStage.Closing => Closing, BootStage.Dark => Dark, BootStage.Loading => Loading, _ => Opening };

    private void Enter(BootStage stage) => (Stage, _time) = (stage, 0f);
}
