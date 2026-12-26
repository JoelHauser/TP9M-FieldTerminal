using UnityEngine;

namespace FieldTerminal;

/// <summary>The screen's colours: charcoal, and the pale selection of the game's own menus.</summary>
internal static class Palette
{
    public static Color Ink, Panel, Raised, Line, Edge, Bone, Text, Soft, Ash, Brass, Green, Rust;

    // How bright a colour has to be set to be seen as intended: the game's own picture effects lift the dark ones.
    // Measured in a raid screenshot of 0.8.0.
    private static readonly (float Seen, float Set)[] Curve = [(0f, 0f), (0.105f, 0.067f), (0.24f, 0.106f), (0.34f, 0.153f), (0.95f, 0.796f), (1f, 1f)];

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
            c = new Color(c.r * tamed, c.g * tamed, c.b * tamed);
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
