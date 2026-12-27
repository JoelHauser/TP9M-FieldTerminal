using FieldTerminal.Core;
using UnityEngine;

namespace FieldTerminal;

/// <summary>The screen's colours: a dark ground, and one muted colour for what is chosen. The player picks both.</summary>
internal static class Palette
{
    public static Color Ink, Case, Panel, Raised, Picked, Line, Edge, Bright, Text, Soft, Ash, Accent, Green, Rust;
    private static bool _convert;

    /// <summary>All of them, always in the same order: to change a page from one set of colours to another.</summary>
    public static Color[] All => [Ink, Case, Panel, Raised, Picked, Line, Edge, Bright, Text, Soft, Ash, Accent, Green, Rust];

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

    static Palette() => Use(PdaAccent.Teal, PdaTone.Charcoal, false);

    public static void Use(PdaAccent accent, PdaTone tone) => Use(accent, tone, _convert);

    private static float Tame(float seen)
    {
        int i = 1;
        while (i < Curve.Length - 1 && seen > Curve[i].Seen) i++;
        return Mathf.Lerp(Curve[i - 1].Set, Curve[i].Set, Mathf.InverseLerp(Curve[i - 1].Seen, Curve[i].Seen, seen));
    }

    /// <param name="convert">See PdaScreen.MeasureColours.</param>
    public static void Use(PdaAccent accent, PdaTone tone, bool convert)
    {
        _convert = convert;
        Color At(int rgb)
        {
            var c = new Color((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);
            float light = c.maxColorComponent, tamed = Tame(light) / light;
            c = new Color(c.r * tamed, c.g * tamed, c.b * tamed).linear;
            c = new Color(Mathf.Min(c.r / Dim, 1f), Mathf.Min(c.g / Dim, 1f), Mathf.Min(c.b / Dim, 1f)).gamma; // the dimming comes on top
            return convert ? c.linear : c;
        }
        static int Mix(int a, int b, float part)
        {
            int Byte(int shift) => (int)Mathf.Round(Mathf.Lerp(a >> shift & 255, b >> shift & 255, part)) << shift;
            return Byte(16) | Byte(8) | Byte(0);
        }
        int[] ground = tone switch // Ink, Case, Panel, Raised, Line, Edge
        {
            PdaTone.Olive => [0x13150F, 0x0C0E0A, 0x1D2017, 0x25291E, 0x3E4233, 0x656A54],
            PdaTone.Slate => [0x10141A, 0x0A0D12, 0x1A2029, 0x222A35, 0x37414F, 0x5C6A7C],
            PdaTone.Black => [0x070808, 0x030404, 0x101212, 0x181B1B, 0x2D3131, 0x505656],
            _ => [0x121415, 0x0B0C0D, 0x1C1F20, 0x25292A, 0x3A3F41, 0x5E6567],
        };
        int chosen = accent switch
        {
            PdaAccent.Amber => 0xD7A24C, PdaAccent.Green => 0x8FB562, PdaAccent.Ice => 0x7DAFD4, PdaAccent.Red => 0xD0695A, PdaAccent.Bone => 0xC9BD98, _ => 0x5DB3A8,
        };
        Ink = At(ground[0]);
        Case = At(ground[1]);
        Panel = At(ground[2]);
        Raised = At(ground[3]);
        Line = At(ground[4]);
        Edge = At(ground[5]);
        Picked = At(Mix(ground[3], chosen, 0.24f));
        Accent = At(chosen);
        Bright = At(Mix(chosen, 0xFFFFFF, 0.3f));
        Text = At(0xD3D3CB);
        Soft = At(0xA8A9A3);
        Ash = At(0x868983);
        Green = At(0x7FA35C);
        Rust = At(0xC0523C);
    }
}
