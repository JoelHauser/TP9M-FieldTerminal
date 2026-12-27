using System;

namespace FieldTerminal.Core;

/// <summary>What falls on the PDA right now, in the PDA's own directions.</summary>
/// <param name="Falls">0 nothing, 1 as hard as it gets.</param>
/// <param name="Snow">Flakes instead of drops.</param>
/// <param name="DownX">Which way water runs on the glass: 0, -1 is straight down, 0, 0 is a PDA that lies flat. Longer than 1 while it is shaken.</param>
public readonly record struct Weather(float Falls, bool Snow, float DownX, float DownY);

/// <summary>A drop or a flake on the glass, in metres from its middle.</summary>
/// <param name="Ice">1: a flake, 0: water, between: melting.</param>
/// <param name="Speed">How fast it runs down, in metres a second.</param>
/// <param name="Turn">A random number from 0 to 1 of its own.</param>
public record struct Bead(float X, float Y, float R, float Ice, float Speed, float Turn, float Age)
{
    public readonly bool IsThere => R > 0f;
}

/// <summary>
/// Rain and snow on the screen. Drops land, join, get heavy and run down in jerks, and leave a thin trail. A hard rain has bigger drops, a tilt or a jolt changes where they run. Flakes lie for
/// a few seconds, slide off when it is shaken, melt on the warm glass and become drops. Under a roof all of it dries.
/// </summary>
public sealed class WetGlass(int most, float halfWide, float halfHigh, int seed = 0)
{
    private const float Heavy = 0.0019f, Most = 0.0036f, Trail = 0.00055f, Step = 1f / 30f;
    /// <summary>So long a drop is flat and wide after it has hit the glass, in seconds.</summary>
    public const float Splash = 0.16f;
    private readonly Random _random = seed == 0 ? new() : new(seed);
    private readonly float[] _left = new float[most]; // how far each has run since it last left a trace
    private float _falling, _time;

    public Bead[] Beads { get; } = new Bead[most];
    /// <summary>Those that look different since the last time this was cleared.</summary>
    public bool[] Changed { get; } = new bool[most];
    /// <summary>0 to 1: how much of the screen is hard to read.</summary>
    public float Cover { get; private set; }
    public bool IsDry { get; private set; } = true;

    public void Update(in Weather weather, float seconds)
    {
        if (IsDry && weather.Falls <= 0f) return;
        // The same at every frame rate, and never a long catching up.
        _time = Math.Min(_time + seconds, 3f * Step);
        for (; _time >= Step; _time -= Step) Tick(weather);
    }

    private void Tick(in Weather weather)
    {
        _falling += weather.Falls * (weather.Snow ? 3.5f : 8f) * Step;
        for (; _falling >= 1f; _falling--) Land(weather);

        float slope = MathF.Min(1.6f, MathF.Sqrt(weather.DownX * weather.DownX + weather.DownY * weather.DownY)), dries = (weather.Falls > 0f ? 0.000006f : 0.000022f) * Step, area = 0f;
        bool any = false;
        for (int i = 0; i < Beads.Length; i++)
        {
            ref Bead b = ref Beads[i];
            if (!b.IsThere) continue;
            any = true;
            b.Age += Step;
            if (b.Age < Splash + 2f * Step) Changed[i] = true;
            if (b.Ice > 0f)
            {
                if (b.Age > 2.5f + 4f * b.Turn) { b.Ice = MathF.Max(0f, b.Ice - Step / 2.2f); Changed[i] = true; if (b.Ice <= 0f) { b.R *= 0.7f; Join(i); } }
                area += b.R * b.R * 1.1f;
                // It holds on until a jolt, each one a little differently.
                b.Speed = slope > 1.15f + 0.25f * b.Turn ? MathF.Min(0.12f, b.Speed + 0.9f * slope * Step) : MathF.Max(0f, b.Speed - 0.5f * Step);
                if (b.Speed > 0f)
                {
                    b.X += weather.DownX / MathF.Max(slope, 0.01f) * b.Speed * Step;
                    b.Y += weather.DownY / MathF.Max(slope, 0.01f) * b.Speed * Step;
                    Changed[i] = true;
                    if (MathF.Abs(b.X) > halfWide - b.R || MathF.Abs(b.Y) > halfHigh - b.R) Remove(i);
                }
                continue;
            }
            float was = b.R;
            b.R -= dries;
            if (b.R < 0.00028f) { Remove(i); continue; }
            if ((int)(was * 60000f) != (int)(b.R * 60000f)) Changed[i] = true;
            Run(i, weather, slope);
            area += b.R * b.R;
        }
        IsDry = !any;
        Cover = Math.Clamp(area * MathF.PI / (4f * halfWide * halfHigh) / 0.035f, 0f, 1f);
    }

    /// <summary>Too heavy for the glass to hold: it goes down, now faster, now slower.</summary>
    private void Run(int i, in Weather weather, float slope)
    {
        ref Bead b = ref Beads[i];
        float load = b.R * MathF.Sqrt(slope) / Heavy;
        if (load <= (b.Speed > 0f ? 0.82f : 1f)) { if (b.Speed > 0f) Changed[i] = true; b.Speed = 0f; return; }
        float wanted = 0.020f * load * load * (0.35f + 1.3f * MathF.Pow(MathF.Sin(b.Age * (2.1f + b.Turn) + 9f * b.Turn), 2f));
        b.Speed += (wanted - b.Speed) * 0.2f;
        float way = b.Speed * Step;
        b.X += (weather.DownX / MathF.Max(slope, 0.01f) + 0.18f * MathF.Sin(b.Age * 3f + 20f * b.Turn)) * way;
        b.Y += weather.DownY / MathF.Max(slope, 0.01f) * way;
        Changed[i] = true;
        if (MathF.Abs(b.X) > halfWide - b.R || MathF.Abs(b.Y) > halfHigh - b.R) { Remove(i); return; }
        _left[i] += way;
        if (_left[i] > 0.004f + 0.004f * b.Turn)
        {
            _left[i] = 0f;
            b.R -= 0.00004f;
            Put(new Bead(b.X, b.Y + b.R * 1.6f * -MathF.Sign(weather.DownY), Trail, 0f, 0f, _random.NextSingle(), 0f));
        }
        Join(i);
    }

    private void Land(in Weather weather)
    {
        bool snow = weather.Snow;
        float r = (0.75f + 0.35f * weather.Falls) * (snow ? 0.0011f + 0.0012f * _random.NextSingle() : 0.0005f + 0.0015f * MathF.Pow(_random.NextSingle(), 2.2f));
        float x = (2f * _random.NextSingle() - 1f) * (halfWide - 2f * r), y = (2f * _random.NextSingle() - 1f) * (halfHigh - 2f * r);
        if (!snow && Feed(x, y, r)) return;
        int at = Put(new Bead(x, y, r, snow ? 1f : 0f, 0f, _random.NextSingle(), 0f));
        if (snow || at < 0) return;
        Join(at);
        // A big one bursts: a few specks around it.
        if (r < 0.0013f) return;
        for (int k = 0; k < 3; k++)
        {
            float turn = 6.28f * _random.NextSingle(), far = r * (1.7f + 1.6f * _random.NextSingle()), sx = x + MathF.Cos(turn) * far, sy = y + MathF.Sin(turn) * far, speck = Trail * (0.7f + 0.5f * _random.NextSingle());
            if (MathF.Abs(sx) < halfWide - speck && MathF.Abs(sy) < halfHigh - speck) Put(new Bead(sx, sy, speck, 0f, 0f, _random.NextSingle(), 0f));
        }
    }

    /// <summary>Every place is taken: it falls into the nearest drop, which grows.</summary>
    private bool Feed(float x, float y, float r)
    {
        int at = -1;
        float near = float.MaxValue;
        for (int i = 0; i < Beads.Length; i++)
        {
            if (!Beads[i].IsThere) return false;
            float far = (Beads[i].X - x) * (Beads[i].X - x) + (Beads[i].Y - y) * (Beads[i].Y - y);
            if (Beads[i].Ice <= 0f && far < near) (at, near) = (i, far);
        }
        if (at < 0) return false;
        ref Bead b = ref Beads[at];
        b.R = MathF.Min(MathF.Cbrt(b.R * b.R * b.R + r * r * r), Most);
        Changed[at] = true;
        return true;
    }

    /// <summary>Into a free place, or that of the smallest one.</summary>
    private int Put(Bead bead)
    {
        int at = -1;
        for (int i = 0; i < Beads.Length; i++)
        {
            if (!Beads[i].IsThere) { at = i; break; }
            if (Beads[i].Speed <= 0f && Beads[i].Ice <= 0f && (at < 0 || Beads[i].R < Beads[at].R)) at = i;
        }
        if (at < 0) return -1;
        (Beads[at], Changed[at], _left[at]) = (bead, true, 0f);
        return at;
    }

    /// <summary>Water that touches water becomes one drop, and takes along flakes that it meets.</summary>
    private void Join(int i)
    {
        for (int k = 0; k < Beads.Length; k++)
        {
            if (k == i || !Beads[k].IsThere) continue;
            ref Bead a = ref Beads[i];
            Bead b = Beads[k];
            float x = a.X - b.X, y = a.Y - b.Y, touch = (a.R + b.R) * 0.9f;
            if (x * x + y * y > touch * touch || a.Speed <= 0f && b.Ice > 0f) continue;
            float mine = a.R * a.R * a.R, theirs = b.R * b.R * b.R * (b.Ice > 0f ? 0.3f : 1f), part = a.Speed > 0f ? 0f : theirs / (mine + theirs);
            a = a with { X = a.X - x * part, Y = a.Y - y * part, R = MathF.Min(MathF.Cbrt(mine + theirs), Most), Speed = MathF.Max(a.Speed, b.Speed) };
            Changed[i] = true;
            Remove(k);
        }
    }

    /// <summary>A glove lies here and takes what is under it along. A few traces stay behind.</summary>
    /// <param name="glove">In metres from the middle of the glass.</param>
    public void Wipe(in Glove glove)
    {
        for (int i = 0; i < Beads.Length; i++)
        {
            ref Bead b = ref Beads[i];
            if (!b.IsThere || !glove.Covers(b.X, b.Y) || b.R <= Trail && b.Ice <= 0f && b.Turn < 0.25f) continue;
            if (b.Turn < 0.25f && MathF.Abs(b.Y) > halfHigh * 0.35f) (b, Changed[i]) = (b with { R = Trail * (0.6f + b.Turn), Ice = 0f, Speed = 0f }, true);
            else Remove(i);
        }
    }

    public void Clear()
    {
        for (int i = 0; i < Beads.Length; i++) if (Beads[i].IsThere) Remove(i);
        (Cover, IsDry) = (0f, true);
    }

    private void Remove(int i) => (Beads[i], Changed[i]) = (default, true);
}

/// <summary>Drops and flakes on the case. They stay where they land, and it gets wet and shiny under them.</summary>
public sealed class WetCase(int spots, int seed = 0)
{
    private readonly Random _random = seed == 0 ? new() : new(seed);
    private float _falling, _next;

    /// <summary>How big it is, 0 to 1, and how much of it is still snow.</summary>
    public (float Size, float Ice)[] Spots { get; } = new (float, float)[spots];
    public bool[] Changed { get; } = new bool[spots];
    /// <summary>0 dry, 1 wet all over.</summary>
    public float Wet { get; private set; }
    public bool IsDry { get; private set; } = true;

    public void Update(in Weather weather, float seconds)
    {
        if (IsDry && weather.Falls <= 0f) return;
        Wet = Math.Clamp(Wet + seconds * (weather.Falls > 0f ? weather.Falls * (weather.Snow ? 0.25f : 1f) / 40f : -1f / 90f), 0f, 1f);
        _falling = Math.Min(_falling + weather.Falls * (weather.Snow ? 3f : 5f) * seconds, 3f);
        for (; _falling >= 1f; _falling--)
        {
            int i = _random.Next(Spots.Length);
            Spots[i] = Spots[i].Size <= 0f ? (0.35f + 0.4f * _random.NextSingle(), weather.Snow ? 1f : 0f) : (Math.Min(1f, Spots[i].Size + 0.15f), Spots[i].Ice);
            Changed[i] = true;
        }
        // They change slowly, so a few times a second is enough.
        if ((_next -= seconds) > 0f) return;
        const float step = 0.2f;
        _next = step;
        bool any = Wet > 0f;
        for (int i = 0; i < Spots.Length; i++)
        {
            (float size, float ice) = Spots[i];
            if (size <= 0f) continue;
            any = true;
            // The case is colder than the glass, so snow stays longer.
            if (ice > 0f) ice = Math.Max(0f, ice - step / 14f);
            else size -= step / (weather.Falls > 0f ? 60f : 28f);
            Spots[i] = size <= 0.12f ? default : (size, ice);
            Changed[i] = true;
        }
        IsDry = !any;
    }

    public void Clear()
    {
        for (int i = 0; i < Spots.Length; i++) if (Spots[i].Size > 0f) (Spots[i], Changed[i]) = (default, true);
        (Wet, IsDry) = (0f, true);
    }
}
