using System;
using System.Numerics;

namespace FieldTerminal.Core;

/// <summary>
/// Many small shapes of the same build for one mesh: drops, flakes, glints. Each has a middle and one or two rings around it. Only plain numbers, so that
/// the tests can look at what the game will draw: seen from outside the corners go clockwise, or the graphics card leaves the shape out.
/// </summary>
/// <param name="most">So many shapes.</param>
/// <param name="around">Points in a ring.</param>
/// <param name="rings">1 or 2.</param>
public sealed class ShapeList(int most, int around, int rings)
{
    private readonly Vector2[] _ring = MakeRing(around);
    private readonly bool[] _shown = new bool[Math.Max(1, most)];

    public int Each => 1 + rings * around;
    public Vector3[] At { get; } = new Vector3[Math.Max(1, most) * (1 + rings * around)];
    public Vector3[] Normals { get; } = Same(Math.Max(1, most) * (1 + rings * around));
    public Vector2[] Places { get; } = new Vector2[Math.Max(1, most) * (1 + rings * around)];
    /// <summary>How many can be seen.</summary>
    public int Count { get; private set; }
    /// <summary>Something is different since this was last set to false.</summary>
    public bool Changed { get; set; }

    private static Vector3[] Same(int count)
    {
        var all = new Vector3[count];
        for (int i = 0; i < count; i++) all[i] = -Vector3.UnitZ;
        return all;
    }

    private static Vector2[] MakeRing(int around)
    {
        var ring = new Vector2[around];
        for (int k = 0; k < around; k++) ring[k] = new Vector2(MathF.Cos(k * 2f * MathF.PI / around), MathF.Sin(k * 2f * MathF.PI / around));
        return ring;
    }

    public int[] Corners()
    {
        var corners = new int[_shown.Length * around * (rings * 6 - 3)];
        for (int b = 0, i = 0; b < _shown.Length; b++)
        for (int k = 0; k < around; k++)
        {
            int first = b * Each, inner = first + 1 + k, next = first + 1 + (k + 1) % around;
            (corners[i++], corners[i++], corners[i++]) = (first, next, inner);
            if (rings < 2) continue;
            (corners[i++], corners[i++], corners[i++]) = (inner, next, next + around);
            (corners[i++], corners[i++], corners[i++]) = (inner, next + around, inner + around);
        }
        return corners;
    }

    /// <summary>A drop.</summary>
    /// <param name="tall">Longer than wide, while it runs.</param>
    /// <param name="tail">Where its thin end points while it runs, on the glass.</param>
    /// <param name="high">Its height as a part of its radius.</param>
    /// <param name="place">The place of its middle in the picture.</param>
    /// <param name="perMetre">How much of the picture a metre is.</param>
    /// <param name="lens">How far from its middle it shows the picture, turned upside down.</param>
    public void Dome(int shape, Vector3 at, Vector3 normal, float radius, float tall, float high, Vector2 tail, Vector2 place, Vector2 perMetre, float lens)
    {
        if (!Begin(shape, radius)) return;
        (Vector3 right, Vector3 up) = Sides(normal);
        int i = shape * Each;
        Write(i++, at + normal * (radius * high), normal, place);
        for (int ring = 2 - rings; ring < 2; ring++)
        {
            float wide = ring == 0 ? 0.62f : 1f, rise = ring == 0 ? 0.72f : 0f, shows = ring == 0 ? -0.35f * lens : -lens;
            (float cos, float sin) = ring == 0 ? (0.8525f, 0.5227f) : (0.4085f, 0.9128f); // of its lean, 0.55 and 1.15
            foreach (Vector2 way in _ring)
            {
                // Heavy at the bottom, thin at the top.
                float along = way.X * tail.X + way.Y * tail.Y, across = way.X * tail.Y - way.Y * tail.X;
                if (along > 0f) (along, across) = (along * (2f * tall - 1f), across * (1f - 0.45f * (tall - 1f) * along));
                float x = along * tail.X + across * tail.Y, y = along * tail.Y - across * tail.X;
                Write(i++, at + (right * x + up * y) * (radius * wide) + normal * (radius * high * rise), normal * cos + (right * way.X + up * way.Y) * sin, place + way * perMetre * (radius * shows));
            }
        }
    }

    /// <summary>A flake: a small uneven clump.</summary>
    /// <param name="turn">From 0 to 1, its own: no two look the same.</param>
    /// <param name="high">Its height as a part of its radius.</param>
    public void Flake(int shape, Vector3 at, Vector3 normal, float radius, float turn, float high = 0.35f)
    {
        if (!Begin(shape, radius)) return;
        (Vector3 right, Vector3 up) = Sides(normal);
        int i = shape * Each;
        var place = new Vector2(at.X * SnowCover.Grains + turn, at.Y * SnowCover.Grains);
        Write(i++, at + normal * (radius * high), normal, place);
        for (int ring = 2 - rings; ring < 2; ring++)
            for (int k = 0; k < around; k++)
            {
                float rough = Rough(k + ring * around, turn);
                Vector3 side = right * _ring[k].X + up * _ring[k].Y;
                Write(i++, at + side * (radius * (ring == 0 ? 0.40f + 0.2f * rough : 0.62f + 0.42f * rough)) + normal * (ring == 0 ? radius * high * (0.5f + 0.6f * rough) : 0f), Vector3.Normalize(normal + side * (ring == 0 ? 0.5f * rough : 0.7f)), place + _ring[k] * (radius * SnowCover.Grains));
            }
    }

    /// <summary>A flat spot, all of one place in the picture.</summary>
    public void Spot(int shape, Vector3 at, Vector3 normal, float wide, float high, Vector2 place)
    {
        if (!Begin(shape, wide)) return;
        (Vector3 right, Vector3 up) = Sides(normal);
        int i = shape * Each;
        Write(i++, at, normal, place);
        for (int ring = 2 - rings; ring < 2; ring++)
            foreach (Vector2 way in _ring) Write(i++, at + (right * (way.X * wide) + up * (way.Y * high)) * (ring == 0 ? 0.6f : 1f), normal, place);
    }

    /// <summary>From 0 to 1, always the same for the same corner of the same flake.</summary>
    private static float Rough(int corner, float turn)
    {
        float far = MathF.Sin(corner * 12.99f + turn * 78.23f) * 437.58f;
        return far - MathF.Floor(far);
    }

    /// <summary>To the right and up as the player sees it who looks at the surface.</summary>
    private static (Vector3 Right, Vector3 Up) Sides(Vector3 normal)
    {
        Vector3 up = Vector3.UnitY - normal * normal.Y;
        up = up.LengthSquared() < 1e-6f ? Vector3.UnitZ : Vector3.Normalize(up);
        return (Vector3.Cross(normal, up), up);
    }

    /// <summary>False: there is nothing to draw, and it is taken away if it was there.</summary>
    private bool Begin(int shape, float radius)
    {
        bool shown = radius > 0.00005f;
        if (!shown && !_shown[shape]) return false;
        Changed = true;
        if (shown != _shown[shape]) { _shown[shape] = shown; Count += shown ? 1 : -1; }
        if (!shown) Array.Clear(At, shape * Each, Each);
        return shown;
    }

    public void Hide(int shape) => Begin(shape, 0f);

    private void Write(int i, Vector3 at, Vector3 normal, Vector2 place) => (At[i], Normals[i], Places[i]) = (at, normal, place);
}
