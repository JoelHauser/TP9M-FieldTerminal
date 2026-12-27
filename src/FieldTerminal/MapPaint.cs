using System.Collections;
using System.Diagnostics;
using FieldTerminal.Core;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FieldTerminal;

/// <summary>
/// Draws the map of Dynamic Maps in the colours of the page. The player's own map screen shows the very same map, so
/// everything keeps its own colour here and gets it back as soon as the map is not on the PDA.
/// </summary>
internal sealed class MapPaint
{
    /// <summary>A part of the ground: up to 16384 points, each with a colour.</summary>
    private sealed class Sheet
    {
        public required Mesh Mesh;
        public required Graphic Graphic;
        public required Il2CppStructArray<Color32> Own;
        public int Painted; // the number of the colours it has, 0: its own
    }

    /// <summary>A marker's picture, a name, the ground behind it all.</summary>
    private sealed class Part
    {
        public required Graphic Graphic;
        public Color Own, Set;
        public TMP_Text? Text;
        public int Painted, Outlined;
        public float OwnWidth;
        public bool IsGround;
    }

    private const double Budget = 1.5; // ms in a frame

    private readonly Dictionary<object, Sheet> _sheets = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<IntPtr, Part> _parts = [];
    private readonly Stopwatch _watch = new();
    private MapInk _ink = new(default);
    private PageColours? _page;
    private int _number, _wanted, _count;
    private float _nextLook;
    private bool _told;

    /// <summary>Something still has the page's colours.</summary>
    public bool IsOn { get; private set; }

    /// <summary>Every frame. Returns true when something on the map looks different now.</summary>
    /// <param name="page">Null: everything gets its own colours back.</param>
    public bool Update(object screen, PageColours? page)
    {
        if (page == null && !IsOn) return false;
        bool fresh = page != _page;
        if (fresh)
        {
            _page = page;
            _wanted = page == null ? 0 : ++_number;
            if (page is { } colours) _ink = new MapInk(colours);
            _told = false;
        }
        _watch.Restart();
        bool changed = false;
        if (page != null)
        {
            IsOn = true;
            var view = (Component)LooseCall.Get(screen, "_mapView")!;
            if (view == null) return false;
            // Markers come and go, floors are made when they are first shown, and Dynamic Maps colours some markers again.
            int count = view.transform.hierarchyCount;
            if (fresh || count != _count || Time.time >= _nextLook)
            {
                (_count, _nextLook) = (count, Time.time + 0.25f);
                changed = Look(screen, view);
            }
        }
        else if (fresh) changed = GiveBack();

        bool done = true;
        foreach ((object key, Sheet sheet) in _sheets)
        {
            if (sheet.Painted == _wanted) continue;
            if (_watch.Elapsed.TotalMilliseconds > Budget) { done = false; break; }
            if (sheet.Mesh == null || sheet.Graphic == null) { _sheets.Remove(key); continue; }
            sheet.Mesh.colors32 = page == null ? sheet.Own : Inked(sheet.Own);
            sheet.Graphic.SetVerticesDirty();
            sheet.Painted = _wanted;
            changed = true;
        }
        if (!done) return changed;
        if (page == null)
        {
            IsOn = false;
            _parts.Clear();
            foreach ((object key, Sheet sheet) in _sheets) if (sheet.Mesh == null) _sheets.Remove(key); // of an earlier map
        }
        if (!_told && _sheets.Count > 0)
        {
            _told = true;
            ActionLog.Did(page == null ? "map has its own colours again" : $"map drawn in the theme's colours: {_sheets.Count} sheets, {_sheets.Values.Sum(s => s.Own.Length)} points, {_parts.Count} markers and names");
        }
        return changed;
    }

    private static int Rgb(Color c) => (int)(Mathf.Clamp01(c.r) * 255f + 0.5f) << 16 | (int)(Mathf.Clamp01(c.g) * 255f + 0.5f) << 8 | (int)(Mathf.Clamp01(c.b) * 255f + 0.5f);
    private static bool Alike(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.0005f;

    private Il2CppStructArray<Color32> Inked(Il2CppStructArray<Color32> own)
    {
        int length = own.Length, last = -1;
        var inked = new Il2CppStructArray<Color32>(length);
        Color32 ink = default;
        for (int i = 0; i < length; i++)
        {
            Color32 c = own[i];
            int rgb = c.r << 16 | c.g << 8 | c.b;
            if (rgb != last)
            {
                last = rgb;
                ink = Palette.Seen(_ink.Land(rgb));
            }
            ink.a = c.a; // some lie over others, and the edges fade out
            inked[i] = ink;
        }
        return inked;
    }

    private bool Look(object screen, object view)
    {
        foreach (object? layer in (IEnumerable)LooseCall.Get(view, "_layers")!)
        {
            // Null: a floor nobody has looked at yet, or a picture instead of a drawing. Those keep their colours.
            if (layer is not Component alive || alive == null || LooseCall.Get(layer, "_vectorRenderer") is not { } drawing) continue;
            foreach (object batch in (IEnumerable)LooseCall.Get(drawing, "_batches")!)
            {
                if (_sheets.ContainsKey(batch)) continue;
                var mesh = (Mesh)LooseCall.Get(batch, "Mesh")!;
                _sheets[batch] = new Sheet { Mesh = mesh, Graphic = (Graphic)LooseCall.Get(batch, "Graphic")!, Own = mesh.colors32 };
            }
        }
        // It lies half black behind the map.
        bool changed = Paint(LooseCall.Get(screen, "_scrollMaskImage") as Graphic, true);
        foreach (object? marker in (IEnumerable)LooseCall.Get(view, "_markers")!)
        {
            if (marker is not Component there || there == null) continue;
            changed |= Paint(LooseCall.Get(marker, "Image") as Graphic, false);
            changed |= Paint(LooseCall.Get(marker, "Label") as Graphic, false);
        }
        foreach (object? name in (IEnumerable)LooseCall.Get(view, "_labels")!)
            if (name is Component there && there != null) changed |= Paint(LooseCall.Get(name, "Label") as Graphic, false);
        return changed;
    }

    private bool Paint(Graphic? graphic, bool ground)
    {
        if (graphic == null) return false;
        Color now = graphic.color;
        bool changed = false;
        if (!_parts.TryGetValue(graphic.Pointer, out Part? part))
            _parts[graphic.Pointer] = part = new Part { Graphic = graphic, Own = now, IsGround = ground, Text = graphic.TryCast<TMP_Text>() };
        else if (!Alike(now, part.Set)) (part.Own, part.Painted) = (now, 0); // Dynamic Maps has given it another one since
        if (part.Painted != _wanted)
        {
            Color ink = ground ? Palette.Ink : Palette.Seen(_ink.Marker(Rgb(part.Own)));
            part.Set = new Color(ink.r, ink.g, ink.b, ground ? 1f : now.a); // how clear it is says which floor it is on
            graphic.color = part.Set;
            part.Painted = _wanted;
            changed = true;
        }
        // A name that is not shown yet has no material.
        if (part.Text is { } text && part.Outlined != _wanted && text.isActiveAndEnabled && text.fontSharedMaterial != null)
        {
            if (part.Outlined == 0) part.OwnWidth = text.outlineWidth;
            Outline(text, Palette.Outline, 0.22f, 0.2f);
            part.Outlined = _wanted;
            changed = true;
        }
        return changed;
    }

    /// <param name="grow">Half of the edge lies on the letters. Letters that are as much bolder stay readable.</param>
    private static void Outline(TMP_Text text, Color32 color, float width, float grow)
    {
        text.outlineColor = color;
        text.outlineWidth = width;
        text.fontMaterial.SetFloat("_FaceDilate", grow);
        text.UpdateMeshPadding();
    }

    private bool GiveBack()
    {
        foreach (Part part in _parts.Values)
        {
            if (part.Graphic == null) continue;
            Color now = part.Graphic.color;
            if (Alike(now, part.Set)) part.Graphic.color = new Color(part.Own.r, part.Own.g, part.Own.b, part.IsGround ? part.Own.a : now.a);
            if (part.Outlined != 0 && part.Text is { } text && text.fontSharedMaterial != null) Outline(text, new Color32(0, 0, 0, 255), part.OwnWidth, 0f);
        }
        return true;
    }
}
