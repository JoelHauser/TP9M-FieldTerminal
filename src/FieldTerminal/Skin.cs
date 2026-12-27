using FieldTerminal.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FieldTerminal;

/// <summary>A place on the page, from its top left corner.</summary>
internal readonly record struct Spot(float X, float Y, float Wide, float High);

/// <summary>
/// One interface: where everything is, and how its parts are drawn. The colours are the palette's, so every one of them works with
/// every interface. The pages ask the skin instead of asking which interface it is, wherever that is possible.
/// </summary>
internal sealed class Skin
{
    public required PdaInterface Kind;
    /// <summary>The window for the pages, and the bar beside it.</summary>
    public required float Left, Top, Right, Bottom, BarLeft, BarRight;
    public required Spot Place, Clock, Raid, Context, Foot;
    public TextAlignmentOptions PlaceAlign = TextAlignmentOptions.Left, ClockAlign = TextAlignmentOptions.Right;
    /// <summary>The tasks page. Face: the trader's picture, 0 without.</summary>
    public required float RowHeight, RowGap, GroupHeight, Face, TitleSize;
    /// <summary>The settings page.</summary>
    public required float LineHeight, LineGap;
    /// <summary>What is picked has the accent as its ground and dark letters.</summary>
    public bool Inverse;
    /// <summary>Lists lie on the bare page instead of each line having its own ground.</summary>
    public bool Bare;
    public float LetterSize = 1f;

    public float Wide => Right - Left;
    public float High => Bottom - Top;
    public bool IsZone => Kind == PdaInterface.Zone;
    public bool IsTerminal => Kind == PdaInterface.Terminal;
    public bool IsHandheld => Kind == PdaInterface.Handheld;
    public bool IsField => Kind == PdaInterface.Field;

    public Color Ground => Bare ? Palette.Ink : Palette.Raised;
    public Color PickedGround => Inverse ? Palette.Accent : Palette.Picked;
    public Color PickedText => Inverse ? Palette.Ink : IsZone ? Palette.Accent : Palette.Text;

    public static Skin Of(PdaInterface kind) => kind switch
    {
        PdaInterface.Terminal => new Skin
        {
            Kind = kind, Left = 8f, Top = 41f, Right = 417f, Bottom = 249f, BarLeft = 419.5f, BarRight = 427.3f,
            Place = new(9f, 4f, 250f, 14f), Clock = new(366f, 4f, 60f, 14f), Raid = new(300f, 4f, 50f, 14f), Context = new(5f, 254.5f, 425.3f, 14f), Foot = new(5f, 270.5f, 425.3f, 13.5f),
            RowHeight = 19f, RowGap = 1f, GroupHeight = 20f, Face = 0f, TitleSize = 13f, LineHeight = 27f, LineGap = 3f, Inverse = true, Bare = true, LetterSize = 0.92f,
        },
        PdaInterface.Handheld => new Skin
        {
            Kind = kind, Left = 5f, Top = 41f, Right = 415f, Bottom = 243f, BarLeft = 417.5f, BarRight = 430f,
            Place = new(22f, 1f, 330f, 17f), Clock = new(368f, 1f, 61f, 17f), Raid = new(372f, 267f, 54f, 16f), Context = new(4f, 21.5f, 427f, 15.5f), Foot = new(4f, 267f, 280f, 16f),
            RowHeight = 24f, RowGap = 0f, GroupHeight = 20f, Face = 20f, TitleSize = 14f, LineHeight = 29f, LineGap = 3f, Inverse = true, Bare = true, LetterSize = 0.90f,
        },
        PdaInterface.Field => new Skin
        {
            Kind = kind, Left = 56f, Top = 25f, Right = 420f, Bottom = 265f, BarLeft = 423f, BarRight = 430.3f,
            Place = new(330f, 268.5f, 98f, 15.5f), PlaceAlign = TextAlignmentOptions.Right, Clock = new(0f, 232f, 50f, 16f), ClockAlign = TextAlignmentOptions.Center, Raid = new(0f, 264f, 50f, 16f),
            Context = new(56f, 5f, 374.3f, 15.5f), Foot = new(56f, 268.5f, 270f, 15.5f),
            RowHeight = 40f, RowGap = 4f, GroupHeight = 21f, Face = 40f, TitleSize = 15.5f, LineHeight = 34f, LineGap = 4f,
        },
        _ => new Skin
        {
            Kind = PdaInterface.Zone, Left = 5f, Top = 45f, Right = 420f, Bottom = 266f, BarLeft = 423f, BarRight = 430.3f,
            Place = new(8f, 3f, 88f, 20f), Clock = new(368.3f, 3f, 60f, 20f), Raid = new(382.3f, 268.5f, 46f, 15.5f), Context = new(5f, 27f, 425.3f, 15.5f), Foot = new(5f, 268.5f, 425.3f, 15.5f),
            RowHeight = 34f, RowGap = 3f, GroupHeight = 22f, Face = 34f, TitleSize = 15.5f, LineHeight = 31f, LineGap = 3f,
        },
    };

    /// <summary>Thin edges around a part, which keep to its size: raised or pressed in on the handheld, a line on the terminal, nothing elsewhere.</summary>
    public void Edge(Image on, bool pressed = false)
    {
        if (IsHandheld) Lines(on.transform, pressed ? Palette.Line : Palette.Edge, pressed ? Palette.Edge : Palette.Line, 1f);
        else if (IsTerminal) Lines(on.transform, Palette.Line, Palette.Line, 0.8f);
    }

    /// <param name="first">Above and on the left.</param>
    public static void Lines(Transform on, Color first, Color second, float thick)
    {
        Line(on, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, thick), first);
        Line(on, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(thick, 0f), first);
        Line(on, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, thick), second);
        Line(on, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(thick, 0f), second);
    }

    /// <summary>Held at two corners of the part, so it grows with it.</summary>
    private static void Line(Transform on, Vector2 from, Vector2 to, Vector2 size, Color color)
    {
        RectTransform rect = PdaScreen.Box(on, 0f, 0f, 1f, 1f, color).rectTransform;
        (rect.anchorMin, rect.anchorMax) = (from, to);
        rect.pivot = new Vector2(from.x == to.x ? from.x : 0.5f, from.y == to.y ? from.y : 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = Vector2.zero;
    }

    /// <summary>For parts with edges: those only go away together with the part itself.</summary>
    public static void Show(Component part, bool shown) { if (part.gameObject.activeSelf != shown) part.gameObject.SetActive(shown); }
}
