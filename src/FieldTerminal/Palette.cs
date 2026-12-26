using UnityEngine;

namespace FieldTerminal;

/// <summary>The screen's colours: charcoal, and the pale selection of the game's own menus.</summary>
internal static class Palette
{
    public static Color Ink, Panel, Raised, Line, Edge, Bone, Text, Soft, Ash, Brass, Green, Rust;

    // How bright a colour has to be set to be seen as intended: the game's own picture effects lift the dark ones.
    // Measured in raid screenshots of 0.8.0 and 0.8.2.
    private static readonly (float Seen, float Set)[] Curve = [(0f, 0f), (0.105f, 0.067f), (0.24f, 0.106f), (0.34f, 0.153f), (0.60f, 0.31f), (0.80f, 0.47f), (0.92f, 0.63f), (1f, 0.80f)];

    /// <summary>
    /// The part of its light the screen keeps. The game shows light about five times brighter than it is, which turned
    /// the light half of every picture white. With this, pictures look the way they were drawn.
    /// </summary>
    public const float Dim = 0.235f;

    /// <summary>What it really keeps: a touch more than looks as drawn, because that was a little too dark in a raid.</summary>
    public const float Light = Dim * 1.12f;

    static Palette() => Use(false);

    private static float Tame(float seen)
    {
        int i = 1;
        while (i < Curve.Length - 1 && seen > Curve[i].Seen) i++;
        return Mathf.Lerp(Curve[i - 1].Set, Curve[i].Set, Mathf.InverseLerp(Curve[i - 1].Seen, Curve[i].Seen, seen));
    }

    public static void Use(bool convert)
    {
        Color At(int rgb)
        {
            var c = new Color((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
            float light = c.maxColorComponent, tamed = Tame(light) / light;
            c = new Color(c.r * tamed, c.g * tamed, c.b * tamed).linear;
            c = new Color(Mathf.Min(c.r / Dim, 1f), Mathf.Min(c.g / Dim, 1f), Mathf.Min(c.b / Dim, 1f)).gamma; // the dimming comes on top
            return convert ? c.linear : c;
        }
        Ink = At(0x0F1110);
        Panel = At(0x181B19);
        Raised = At(0x232724);
        Line = At(0x3B403B);
        Edge = At(0x5A6059);
        Bone = At(0xCBC7B5);
        Text = At(0xD6D3C5);
        Soft = At(0xA9AB9F);
        Ash = At(0x8D9187);
        Brass = At(0xC6A662);
        Green = At(0x8AA65F);
        Rust = At(0xC05A3F);
    }
}
