using FieldTerminal.Core;
using UnityEngine;
using UnityEngine.UI;

namespace FieldTerminal;

/// <summary>Lies over the whole page: black while the PDA is off. The page is behind it all the time, so it is ready at once.</summary>
internal sealed class PowerView
{
    private readonly Image _cover;
    private float _dark = -1f;

    public PowerView(Transform canvas, float width, float height)
    {
        _cover = PdaScreen.Box(canvas, 0f, 0f, width, height, Color.black);
        Show(ScreenState.Dark, 0f);
    }

    /// <summary>Returns true while something changes.</summary>
    public bool Show(ScreenState state, float progress)
    {
        float dark = state switch
        {
            ScreenState.On => 0f, ScreenState.Starting => 1f - Mathf.SmoothStep(0f, 1f, progress), ScreenState.Stopping => Mathf.SmoothStep(0f, 1f, progress), _ => 1f,
        };
        if (Mathf.Approximately(dark, _dark)) return false;
        _dark = dark;
        _cover.enabled = dark > 0f;
        _cover.color = new Color(0f, 0f, 0f, dark);
        return true;
    }
}
