using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;

namespace FieldTerminal.Core;

/// <summary>Stones set into the case around the screen.</summary>
public enum PdaStones { None, Diamond, Ruby, Emerald, Sapphire, Amethyst, BlackDiamond }

/// <summary>A case of bare or coloured metal, in place of the paint. Rubber, buttons, screws and the lens stay what they are.</summary>
/// <param name="Tint">What it mirrors is of this colour.</param>
/// <param name="Smooth">0 to 1: how sharp lights are on it.</param>
/// <param name="Grain">How much is left of the roughness of the paint.</param>
/// <param name="Rainbow">Its colour changes with the way it is looked at.</param>
/// <param name="PaleInk">The letters on it are light.</param>
public sealed record Finish(Vector3 Tint, float Smooth = 0.86f, float Grain = 0.25f, bool Rainbow = false, bool PaleInk = false)
{
    /// <summary>Null: it is painted.</summary>
    public static Finish? Of(PdaCase paint) => paint switch
    {
        PdaCase.Gold => new(new Vector3(1.00f, 0.71f, 0.29f)),
        PdaCase.Silver => new(new Vector3(0.95f, 0.94f, 0.91f), 0.87f),
        PdaCase.RoseGold => new(new Vector3(0.98f, 0.62f, 0.52f)),
        PdaCase.Copper => new(new Vector3(0.95f, 0.50f, 0.30f), 0.82f, 0.45f),
        PdaCase.BlackChrome => new(new Vector3(0.27f, 0.28f, 0.31f), 0.90f, 0.22f, PaleInk: true),
        PdaCase.Cobalt => new(new Vector3(0.11f, 0.27f, 0.80f), 0.82f, 0.45f, PaleInk: true),
        PdaCase.Crimson => new(new Vector3(0.70f, 0.06f, 0.09f), 0.82f, 0.45f, PaleInk: true),
        PdaCase.Jade => new(new Vector3(0.07f, 0.53f, 0.31f), 0.82f, 0.45f, PaleInk: true),
        PdaCase.Violet => new(new Vector3(0.43f, 0.18f, 0.74f), 0.82f, 0.45f, PaleInk: true),
        PdaCase.OilSlick => new(new Vector3(0.80f, 0.80f, 0.86f), 0.88f, 0.25f, true),
        _ => null,
    };
}

/// <summary>
/// Turns the pictures of a painted case into those of a metal one, in the graphics card's own format and in all their sizes, so that the game only has
/// to hand them over. Scratches, dents and dirt stay as shades of the metal. Runs away from the game's thread.
/// </summary>
public static class FinishPaint
{
    /// <summary>What is normal for the paint: brightness, strength and sharpness of its shine.</summary>
    private readonly record struct Usual(float Light, float Shine, float Smooth);

    /// <param name="picture">Colour and, in alpha, strength of the shine: DXT5 with all smaller sizes.</param>
    /// <param name="gloss">How sharp the shine is: DXT1 with all smaller sizes, half as large.</param>
    /// <param name="mask">A byte for each point of the picture: the upper half how much paint is there, the lower how much ink.</param>
    public static (byte[] Picture, byte[] Gloss) Make(byte[] picture, byte[] gloss, byte[] mask, int size, int glossSize, Finish finish)
    {
        var paint = new List<(int Size, byte[] Mask)>();
        for (int s = size; s >= 1; s /= 2) paint.Add((s, s == size ? mask : Half(paint[^1].Mask, s * 2)));
        byte[] For(int s) => paint.Find(p => p.Size == s).Mask;
        Usual usual = Measure(picture, gloss, For(Math.Min(256, glossSize)), size, glossSize, Math.Min(256, glossSize));

        var metal = new byte[picture.Length];
        for (int s = size, at = 0; s >= 1; s /= 2) at += Level(picture, metal, at, s, 16, For(s), finish, usual);
        var sharp = new byte[gloss.Length];
        for (int s = glossSize, at = 0; s >= 1; s /= 2) at += Level(gloss, sharp, at, s, 8, For(s), finish, usual);
        return (metal, sharp);
    }

    private static byte[] Half(byte[] of, int size)
    {
        int half = size / 2;
        var small = new byte[half * half];
        for (int y = 0; y < half; y++)
        for (int x = 0; x < half; x++)
        {
            int i = y * 2 * size + x * 2, a = of[i], b = of[i + 1], c = of[i + size], d = of[i + size + 1];
            int high = (a >> 4) + (b >> 4) + (c >> 4) + (d >> 4), low = (a & 15) + (b & 15) + (c & 15) + (d & 15);
            small[y * half + x] = (byte)((high + 2) / 4 << 4 | (low + 2) / 4);
        }
        return small;
    }

    private static int Offset(int size, int to, int block)
    {
        int at = 0;
        for (int s = size; s > to; s /= 2) at += Math.Max(1, s / 4) * Math.Max(1, s / 4) * block;
        return at;
    }

    private static Usual Measure(byte[] picture, byte[] gloss, byte[] mask, int size, int glossSize, int side)
    {
        var texel = new Vector4[16];
        double light = 0, shine = 0, smooth = 0;
        int count = 0, colour = Offset(size, side, 16), sharp = Offset(glossSize, side, 8), across = side / 4;
        for (int b = 0; b < across * across; b++)
        {
            int x = b % across * 4, y = b / across * 4;
            for (int i = 0; i < 16; i++) if (mask[(y + i / 4) * side + x + i % 4] != 0xF0) goto next;
            Read(picture, colour + b * 16, 16, texel);
            foreach (Vector4 t in texel) (light, shine) = (light + Light(t), shine + t.W);
            Read(gloss, sharp + b * 8, 8, texel);
            foreach (Vector4 t in texel) smooth += t.X;
            count += 16;
            next: ;
        }
        return count == 0 ? new Usual(0.3f, 0.25f, 0.4f) : new Usual((float)(light / count), (float)(shine / count), (float)(smooth / count));
    }

    private static float Light(Vector4 c) => c.X * 0.3f + c.Y * 0.59f + c.Z * 0.11f;

    private static int Level(byte[] from, byte[] to, int at, int size, int block, byte[] mask, Finish finish, Usual usual)
    {
        int across = Math.Max(1, size / 4);
        void Row(int row)
        {
            var texel = new Vector4[16];
            for (int column = 0; column < across; column++)
            {
                int start = at + (row * across + column) * block, most = 0;
                for (int i = 0; i < 16; i++) most |= mask[Math.Min(size - 1, row * 4 + i / 4) * size + Math.Min(size - 1, column * 4 + i % 4)] & 0xF0;
                if (most == 0 && block == 8) { Buffer.BlockCopy(from, start, to, start, block); continue; }
                Read(from, start, block, texel);
                for (int i = 0; i < 16; i++)
                {
                    int m = mask[Math.Min(size - 1, row * 4 + i / 4) * size + Math.Min(size - 1, column * 4 + i % 4)];
                    texel[i] = block == 16 ? Colour(texel[i], (m >> 4) / 15f, (m & 15) / 15f, finish, usual) : Sharp(texel[i], (m >> 4) / 15f, (m & 15) / 15f, finish, usual);
                }
                Write(to, start, block, texel);
            }
        }
        if (across < 32) for (int row = 0; row < across; row++) Row(row);
        else Parallel.For(0, across, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Math.Min(4, Environment.ProcessorCount / 2)) }, Row);
        return across * across * block;
    }

    private static Vector4 Colour(Vector4 was, float paint, float ink, Finish finish, Usual usual)
    {
        // The material's shine is four times as strong as for a painted case, see DeviceModel.
        Vector4 other = was with { W = was.W * 0.25f };
        if (paint <= 0f) return other;
        float shade = Math.Clamp(MathF.Pow(Light(was) / usual.Light, 0.45f), 0.55f, 1.08f), clean = Math.Clamp(0.62f + 0.38f * was.W / usual.Shine, 0.62f, 1.05f);
        float metal = Math.Clamp(0.92f * shade * clean, 0f, 1f);
        Vector4 bare = new(finish.Tint * (0.18f * shade), metal);
        Vector4 letter = finish.PaleInk ? new(0.62f, 0.62f, 0.60f, 0.12f) : new(0.045f, 0.040f, 0.035f, 0.12f);
        return Vector4.Lerp(other, Vector4.Lerp(bare, letter, ink), paint);
    }

    private static Vector4 Sharp(Vector4 was, float paint, float ink, Finish finish, Usual usual)
    {
        float smooth = Math.Clamp(finish.Smooth + (was.X - usual.Smooth) * 0.55f, 0.45f, 0.94f);
        smooth += (0.45f - smooth) * ink;
        return Vector4.Lerp(was, new Vector4(smooth, smooth, smooth, 1f), paint);
    }

    // ------------------------------------------------------------ four times four points, as the graphics card has them

    private static Vector4 Whole(int c) => new((c >> 11 & 31) / 31f, (c >> 5 & 63) / 63f, (c & 31) / 31f, 1f);

    public static void Read(byte[] data, int at, int block, Vector4[] texel)
    {
        int colour = at + block - 8, a = data[colour] | data[colour + 1] << 8, b = data[colour + 2] | data[colour + 3] << 8;
        uint bits = BitConverter.ToUInt32(data, colour + 4);
        Vector4 p = Whole(a), q = Whole(b), r = a > b || block == 16 ? (p * 2f + q) / 3f : (p + q) / 2f, s = a > b || block == 16 ? (p + q * 2f) / 3f : new Vector4(0f, 0f, 0f, 1f);
        for (int i = 0; i < 16; i++) texel[i] = (bits >> 2 * i & 3) switch { 0 => p, 1 => q, 2 => r, _ => s };
        if (block == 8) return;
        ulong places = BitConverter.ToUInt64(data, at) >> 16;
        int high = data[at], low = data[at + 1];
        for (int i = 0; i < 16; i++)
        {
            int k = (int)(places >> 3 * i & 7);
            float alpha = k == 0 ? high : k == 1 ? low : high > low ? ((8 - k) * high + (k - 1) * low) / 7f : k == 6 ? 0f : k == 7 ? 255f : ((6 - k) * high + (k - 1) * low) / 5f;
            texel[i].W = alpha / 255f;
        }
    }

    public static void Write(byte[] data, int at, int block, Vector4[] texel)
    {
        // The two ends of a line through the block's colours: along the direction in which they differ most.
        Vector3 least = new(9f), most = new(-9f), middle = Vector3.Zero;
        for (int i = 0; i < 16; i++)
        {
            Vector3 c = Xyz(texel[i]);
            (least, most, middle) = (Vector3.Min(least, c), Vector3.Max(most, c), middle + c / 16f);
        }
        Vector3 way = most - least;
        float xy = 0f, xz = 0f;
        for (int i = 0; i < 16; i++) { Vector3 d = Xyz(texel[i]) - middle; (xy, xz) = (xy + d.Y * d.X, xz + d.Y * d.Z); }
        if (xy < 0f) way.X = -way.X;
        if (xz < 0f) way.Z = -way.Z;
        float length = way.LengthSquared(), low = 9f, high = -9f;
        if (length > 1e-9f)
        {
            for (int i = 0; i < 16; i++) { float t = Vector3.Dot(Xyz(texel[i]) - middle, way) / length; (low, high) = (MathF.Min(low, t), MathF.Max(high, t)); }
            float inset = (high - low) / 24f;
            (low, high) = (low + inset, high - inset);
        }
        else (low, high) = (0f, 0f);
        int a = Pack(middle + way * high), b = Pack(middle + way * low);
        if (a < b) (a, b) = (b, a);
        Vector3 from = Xyz(Whole(a)), to = Xyz(Whole(b)), line = to - from;
        float whole = line.LengthSquared();
        uint bits = 0;
        if (a != b)
            for (int i = 0; i < 16; i++)
            {
                int k = Math.Clamp((int)(Vector3.Dot(Xyz(texel[i]) - from, line) / whole * 3f + 0.5f), 0, 3);
                bits |= (uint)(k switch { 0 => 0, 1 => 2, 2 => 3, _ => 1 }) << 2 * i;
            }
        int colour = at + block - 8;
        (data[colour], data[colour + 1], data[colour + 2], data[colour + 3]) = ((byte)a, (byte)(a >> 8), (byte)b, (byte)(b >> 8));
        for (int i = 0; i < 4; i++) data[colour + 4 + i] = (byte)(bits >> 8 * i);
        if (block == 8) return;

        int top = 0, bottom = 255;
        for (int i = 0; i < 16; i++) { int v = Byte(texel[i].W); (top, bottom) = (Math.Max(top, v), Math.Min(bottom, v)); }
        (data[at], data[at + 1]) = ((byte)top, (byte)bottom);
        ulong places = 0;
        if (top > bottom)
            for (int i = 0; i < 16; i++)
            {
                int k = Math.Clamp((int)((top - texel[i].W * 255f) / (top - bottom) * 7f + 0.5f), 0, 7);
                places |= (ulong)(k == 0 ? 0 : k == 7 ? 1 : k + 1) << 3 * i;
            }
        for (int i = 0; i < 6; i++) data[at + 2 + i] = (byte)(places >> 8 * i);
    }

    private static Vector3 Xyz(Vector4 v) => new(v.X, v.Y, v.Z);
    private static int Byte(float v) => Math.Clamp((int)(v * 255f + 0.5f), 0, 255);
    private static int Pack(Vector3 c) => Math.Clamp((int)(c.X * 31f + 0.5f), 0, 31) << 11 | Math.Clamp((int)(c.Y * 63f + 0.5f), 0, 63) << 5 | Math.Clamp((int)(c.Z * 31f + 0.5f), 0, 31);
}

/// <summary>
/// What metal and stones mirror: light from above, a horizon, a dark ground and some windows, all around the player. The game's own picture for that
/// has only the sky and is off inside. How bright it is follows the light around the player.
/// </summary>
public static class Mirrored
{
    /// <summary>Points along the side of a face, and what the brightest value stands for.</summary>
    public const int Size = 64;
    public const float Most = 2.5f;

    public enum Room { Plain, Rainbow, Sparks }

    /// <summary>How strong it is for a brightness in stops, see Surroundings. The game's colours are close to roots of light.</summary>
    public static float Strength(float stops) => Math.Clamp(MathF.Pow(2f, stops / 1.9f), 0.03f, 1f);

    /// <summary>The way a point of a face looks. Faces are +x, -x, +y, -y, +z, -z, rows from the top.</summary>
    public static Vector3 Way(int face, float across, float down) => Vector3.Normalize(face switch
    {
        0 => new Vector3(1f, -down, -across), 1 => new Vector3(-1f, -down, across), 2 => new Vector3(across, 1f, down),
        3 => new Vector3(across, -1f, -down), 4 => new Vector3(across, -down, 1f), _ => new Vector3(-across, -down, -1f),
    });

    /// <summary>One face, 0 to 1 for each colour.</summary>
    public static Vector3[] Face(Room room, int face)
    {
        var picture = new Vector3[Size * Size];
        (Vector3 Way, Vector3 Colour, float Wide)[] sparks = room == Room.Sparks ? Sparks() : [];
        for (int i = 0; i < picture.Length; i++)
        {
            Vector3 way = Way(face, (i % Size + 0.5f) / Size * 2f - 1f, (i / Size + 0.5f) / Size * 2f - 1f), light = Around(way);
            if (room == Room.Rainbow) light *= Hue(way);
            if (room == Room.Sparks)
            {
                light = light * 0.26f + new Vector3(0.03f);
                foreach ((Vector3 to, Vector3 colour, float wide) in sparks)
                {
                    float near = (Vector3.Dot(way, to) - wide) / (1f - wide);
                    if (near > 0f) light += colour * Math.Min(1f, near * 1.8f);
                }
            }
            picture[i] = Vector3.Clamp(light / Most, Vector3.Zero, Vector3.One);
        }
        return picture;
    }

    private static float Soft(float from, float to, float v) { v = Math.Clamp((v - from) / (to - from), 0f, 1f); return v * v * (3f - 2f * v); }

    private static Vector3 Around(Vector3 way)
    {
        float up = way.Y, turn = MathF.Atan2(way.X, way.Z);
        Vector3 sky = Vector3.Lerp(new Vector3(0.78f, 0.80f, 0.80f), new Vector3(0.40f, 0.45f, 0.52f), Soft(0f, 0.8f, up)), ground = Vector3.Lerp(new Vector3(0.20f, 0.18f, 0.15f), new Vector3(0.09f, 0.08f, 0.07f), Soft(0f, 0.7f, -up));
        // Trees and houses stand uneven against the sky.
        float edge = 0.05f + 0.05f * MathF.Sin(turn * 3f + 1f) + 0.035f * MathF.Sin(turn * 7f + 2.4f);
        Vector3 light = Vector3.Lerp(ground, sky, Soft(edge - 0.07f, edge + 0.07f, up));
        // Soft bands: a flat face mirrors only a small part of all this, and it is their gliding over it that looks like metal.
        light *= 0.70f + 0.44f * MathF.Sin(turn * 8f + up * 9f) * MathF.Sqrt(Math.Max(0f, 1f - up * up)) + 0.10f * MathF.Sin(turn * 19f - up * 13f);
        // Bright places, wide enough to run over the case as it turns.
        for (int k = 0; k < 5; k++)
        {
            float at = -2.5f + k * 1.2566f + 0.25f * MathF.Sin(k * 2.1f), high = 0.42f + 0.16f * MathF.Sin(k * 1.7f + 0.6f), beside = (float)Math.Abs(Math.IEEERemainder(turn - at, 2.0 * Math.PI));
            float on = (1f - Soft(0.16f, 0.32f, beside)) * (1f - Soft(0.10f, 0.24f, MathF.Abs(up - high)));
            light += (k % 2 == 0 ? new Vector3(1.15f, 1.06f, 0.92f) : new Vector3(0.82f, 0.90f, 1.02f)) * on;
        }
        return light;
    }

    /// <summary>All colours, one after the other, along bands that lie askew.</summary>
    private static Vector3 Hue(Vector3 way)
    {
        float at = way.Y * 1.5f + way.X * 0.9f + way.Z * 0.7f;
        Vector3 Wave(float t) => new(0.5f + 0.5f * MathF.Cos(6.2832f * t), 0.5f + 0.5f * MathF.Cos(6.2832f * (t - 0.36f)), 0.5f + 0.5f * MathF.Cos(6.2832f * (t - 0.66f)));
        return Wave(at) * 1.15f + new Vector3(0.12f, 0.08f, 0.16f);
    }

    /// <summary>Many small lights, white ones and ones in the colours a cut stone splits light into.</summary>
    private static (Vector3, Vector3, float)[] Sparks()
    {
        var random = new Random(5);
        var all = new (Vector3, Vector3, float)[190];
        for (int i = 0; i < all.Length; i++)
        {
            float up = 1f - 2f * (i + 0.5f) / all.Length, turn = i * 2.39996f, flat = MathF.Sqrt(1f - up * up);
            Vector3 colour = random.Next(5) switch { 0 => new(1.9f, 0.55f, 0.35f), 1 => new(0.35f, 0.85f, 2.1f), _ => new(2.3f, 2.3f, 2.3f) };
            all[i] = (new Vector3(flat * MathF.Cos(turn), up, flat * MathF.Sin(turn)), colour * (0.5f + 0.5f * random.NextSingle()), MathF.Cos((4f + 5f * random.NextSingle()) * MathF.PI / 180f));
        }
        return all;
    }
}

/// <summary>A stone in the case.</summary>
public readonly record struct StoneSeat(Vector3 At, Vector3 Normal, float Radius);

/// <summary>Cut stones, each in a small ring of metal, as one mesh for all of them, and the picture for it.</summary>
public static class Stones
{
    /// <summary>Points along the side of the picture. Its left half is the stone from above, its right half the metal of the ring.</summary>
    public const int Wide = 128, High = 64;
    private const int Sides = 8;
    private const float Table = 0.56f, Tall = 0.42f, RingTall = 0.17f, RingOut = 1.14f;

    /// <summary>What light a stone gives back, and what it is made of.</summary>
    public static (Vector3 Shine, Vector3 Body) Of(PdaStones stones) => stones switch
    {
        PdaStones.Ruby => (new(1.00f, 0.13f, 0.20f), new(0.50f, 0.02f, 0.05f)), PdaStones.Emerald => (new(0.20f, 1.00f, 0.48f), new(0.02f, 0.38f, 0.14f)),
        PdaStones.Sapphire => (new(0.24f, 0.44f, 1.00f), new(0.03f, 0.09f, 0.55f)), PdaStones.Amethyst => (new(0.74f, 0.36f, 1.00f), new(0.26f, 0.06f, 0.44f)),
        PdaStones.BlackDiamond => (new(0.42f, 0.43f, 0.47f), new(0.03f, 0.03f, 0.035f)), _ => (new(1f, 1f, 1f), new(0.36f, 0.39f, 0.43f)),
    };

    /// <summary>Eight numbers for each point as in a model's file: position, normal, place in the picture. Every facet is flat.</summary>
    public static (float[] Points, int[] Corners) Mesh(IReadOnlyList<StoneSeat> seats)
    {
        var points = new List<float>();
        var corners = new List<int>();
        var random = new Random(3);
        foreach (StoneSeat seat in seats)
        {
            Vector3 up = Vector3.Normalize(seat.Normal), side = Vector3.Normalize(Vector3.Cross(MathF.Abs(up.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX, up)), along = Vector3.Cross(up, side);
            float r = seat.Radius, turned = random.NextSingle() * MathF.PI / 4f;
            // Every stone sits a little askew, so that they do not all flash at the same time.
            Vector3 lean = side * (random.NextSingle() - 0.5f) * 0.10f + along * (random.NextSingle() - 0.5f) * 0.10f;
            Vector3 Round(float angle, float radius, float height) => side * (MathF.Cos(angle) * radius) + along * (MathF.Sin(angle) * radius) + (up + lean * radius / r) * height;
            Vector3 At(float angle, float radius, float height) => seat.At + Round(angle + turned, radius * r, height * r);
            Vector2 In(float angle, float radius) => new(0.25f + 0.24f * radius * MathF.Cos(angle), 0.5f + 0.48f * radius * MathF.Sin(angle));

            void Flat(Vector3[] at, Vector2[] place, Vector3 out_)
            {
                Vector3 normal = Vector3.Normalize(Vector3.Cross(at[1] - at[0], at[2] - at[0]));
                bool back = Vector3.Dot(normal, out_) < 0f;
                if (back) normal = -normal;
                int first = points.Count / 8;
                for (int i = 0; i < at.Length; i++) points.AddRange([at[i].X, at[i].Y, at[i].Z, normal.X, normal.Y, normal.Z, place[i].X, place[i].Y]);
                for (int i = 1; i + 1 < at.Length; i++)
                {
                    corners.Add(first);
                    corners.Add(first + (back ? i + 1 : i));
                    corners.Add(first + (back ? i : i + 1));
                }
            }

            const float step = 2f * MathF.PI / Sides;
            var top = new Vector3[Sides];
            var topIn = new Vector2[Sides];
            for (int k = 0; k < Sides; k++) (top[k], topIn[k]) = (At(k * step, Table, Tall), In(k * step, Table));
            Flat(top, topIn, up);
            for (int k = 0; k < Sides; k++)
            {
                float a = k * step, b = a + step, middle = a + step / 2f;
                Vector3 away = Round(middle + turned, r, 0f) + up * r;
                // A triangle at the table, and two at the edge. The small ones have one facet there: nobody sees more.
                if (r < 0.001f) Flat([At(a, Table, Tall), At(a, 0.98f, 0.12f), At(b, 0.98f, 0.12f), At(b, Table, Tall)], [In(a, Table), In(a, 1f), In(b, 1f), In(b, Table)], away);
                else
                {
                    Flat([At(a, Table, Tall), At(middle, 0.80f, 0.29f), At(b, Table, Tall)], [In(a, Table), In(middle, 0.80f), In(b, Table)], away);
                    Flat([At(a, Table, Tall), At(a, 0.98f, 0.12f), At(middle, 0.98f, 0.12f), At(middle, 0.80f, 0.29f)], [In(a, Table), In(a, 1f), In(middle, 1f), In(middle, 0.80f)], away);
                    Flat([At(b, Table, Tall), At(middle, 0.80f, 0.29f), At(middle, 0.98f, 0.12f), At(b, 0.98f, 0.12f)], [In(b, Table), In(middle, 0.80f), In(middle, 1f), In(b, 1f)], away);
                }
                // The ring around it, down into the case.
                Vector2 ring = new(0.75f, 0.5f);
                Flat([At(a, 0.96f, RingTall), At(b, 0.96f, RingTall), At(b, RingOut, -0.25f), At(a, RingOut, -0.25f)], [ring, ring, ring, ring], away);
            }
        }
        return (points.ToArray(), corners.ToArray());
    }

    /// <summary>
    /// Colour with the strength of the shine in alpha, and the way each point faces, as the game's shaders read it. The facets on the far side are seen
    /// through the stone: each mirrors another part of what is around it, and that is what glitters.
    /// </summary>
    public static (byte[] Colour, byte[] Facing) Picture(PdaStones stones)
    {
        (_, Vector3 body) = Of(stones);
        byte[] colour = new byte[Wide * High * 4], facing = new byte[Wide * High * 4];
        for (int i = 0; i < Wide * High; i++)
        {
            float x = (i % Wide + 0.5f) / High, y = (i / Wide + 0.5f) / High;
            Vector3 paint = new(0.55f), way = Vector3.UnitZ;
            float shine = 0.30f;
            if (x < 1f)
            {
                float across = (x - 0.5f) / 0.48f, up = (y - 0.5f) / 0.48f, far = MathF.Sqrt(across * across + up * up), turn = MathF.Atan2(up, across) / (2f * MathF.PI) + 1f;
                // Eight long facets that meet in the middle, and between them, further out, sixteen short ones.
                float eighth = turn * 8f, half = MathF.Abs(eighth - MathF.Floor(eighth) - 0.5f) * 2f;
                bool outer = far > 0.38f + 0.34f * (1f - half);
                int which = outer ? 8 + (int)MathF.Floor(turn * 16f) % 16 : (int)MathF.Floor(eighth) % 8;
                float angle = outer ? (MathF.Floor(turn * 16f) + 0.5f) / 16f : (MathF.Floor(eighth) + 0.5f) / 8f;
                float tilt = outer ? (which % 2 == 0 ? 0.62f : 0.36f) : which % 2 == 0 ? 0.48f : 0.30f;
                angle = angle * 2f * MathF.PI + (which * 7 % 5 - 2) * 0.09f;
                way = Vector3.Normalize(new Vector3(-MathF.Cos(angle) * tilt, -MathF.Sin(angle) * tilt, 1f));
                float light = which * 5 % 7 / 6f;
                (paint, shine) = (body * (0.35f + 0.85f * light), 0.55f + 0.45f * (which * 3 % 5 / 4f));
            }
            int p = i * 4;
            (colour[p], colour[p + 1], colour[p + 2], colour[p + 3]) = (Byte(paint.X), Byte(paint.Y), Byte(paint.Z), Byte(shine));
            // x is in alpha and y in green.
            (facing[p], facing[p + 1], facing[p + 2], facing[p + 3]) = (255, Byte(way.Y * 0.5f + 0.5f), 255, Byte(way.X * 0.5f + 0.5f));
        }
        return (colour, facing);
        static byte Byte(float v) => (byte)Math.Clamp((int)(v * 255f + 0.5f), 0, 255);
    }
}
