using System.Collections;
using FieldTerminal.Core;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.U2D;
using UnityEngine.UI;

namespace FieldTerminal.Compat;

/// <summary>
/// A drawing of Dynamic Maps with a colour for each point. Its 5.0 version makes meshes; the ones for 4.1 make a sprite
/// for each floor, which its SVGImage turns into a mesh. The colours are the same ones, only kept elsewhere.
/// </summary>
internal sealed class MapSheet(Sprite sprite)
{
    public Color32[] colors32
    {
        get => sprite.GetVertexAttribute<Color32>(VertexAttribute.Color).ToArray();
        set
        {
            using var colours = new NativeArray<Color32>(value, Allocator.Temp);
            sprite.SetVertexAttribute(VertexAttribute.Color, colours);
        }
    }

    public static bool operator ==(MapSheet? sheet, object? other) => other is null ? sheet is null || sheet.IsGone : ReferenceEquals(sheet, other);
    public static bool operator !=(MapSheet? sheet, object? other) => !(sheet == other);
    public override bool Equals(object? other) => ReferenceEquals(this, other);
    public override int GetHashCode() => sprite.GetHashCode();
    private bool IsGone => sprite == null; // destroyed together with its map

    /// <summary>The drawings of all floors, each under the object it belongs to. A floor that is a picture has none and keeps its colours.</summary>
    public static IEnumerable<(object Key, MapSheet Mesh, Graphic Graphic)> Of(object view)
    {
        foreach (object? layer in (IEnumerable)LooseCall.Get(view, "_layers")!)
        {
            if (layer is not Component alive || alive == null || LooseCall.Get(layer, "Image") is not Graphic image || image == null || image is Image) continue;
            if (LooseCall.Get(image, "sprite") is Sprite drawing && drawing != null && drawing.HasVertexAttribute(VertexAttribute.Color)) yield return (drawing, new MapSheet(drawing), image);
        }
    }
}
