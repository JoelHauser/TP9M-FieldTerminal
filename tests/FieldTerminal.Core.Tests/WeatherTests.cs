using System.Diagnostics;
using System.Numerics;
using FieldTerminal.Core;

/// <summary>What rain and snow do to a device, with the real shapes of all three.</summary>
internal static class WeatherTests
{
    private const float Dt = 1f / 30f;
    private static void True(bool ok, string message) { if (!ok) throw new Exception(message); }

    private static Relief Measure(PdaUnit kind)
    {
        DeviceUnit unit = DeviceUnit.Of(kind);
        string root = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(root, "assets", "model"))) root = Path.GetDirectoryName(root.TrimEnd('\\', '/')) ?? throw new Exception("no assets");
        using var reader = new BinaryReader(File.OpenRead(Directory.GetFiles(Path.Combine(root, "assets", "model"), unit.Mesh, SearchOption.AllDirectories)[0]));
        for (int left = reader.ReadInt32(); left > 0; left--)
        {
            string name = System.Text.Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
            var pivot = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            var points = new float[reader.ReadInt32() * 8];
            var corners = new int[reader.ReadInt32()];
            for (int i = 0; i < points.Length; i++) points[i] = reader.ReadSingle();
            for (int i = 0; i < corners.Length; i++) corners[i] = reader.ReadUInt16();
            if (name == "Body") return new Relief(points, corners, pivot, unit);
        }
        throw new Exception("no body");
    }

    /// <param name="back">How far the PDA leans back from upright, in degrees.</param>
    private static Weather Falling(float falls, bool snow, float back = 20f, float by = 1f)
    {
        var down = new Vector3(0f, -MathF.Cos(back * MathF.PI / 180f), MathF.Sin(back * MathF.PI / 180f));
        return new Weather(falls, snow, down.X * by, down.Y * by, down.Z * by, down);
    }

    private static void Run(Weathering w, Weather weather, float seconds) { for (float t = 0f; t < seconds; t += Dt) w.Update(weather, Dt); }
    private static float Snow(Weathering w, Func<int, bool> where) { float sum = 0f; for (int i = 0; i < w.Relief.Count; i++) if (where(i)) sum += w.Snow.Depth(i); return sum; }
    private static int Clockwise(Vector3[] at, Vector3[] normals, int[] corners, ref int wrong)
    {
        int seen = 0;
        for (int i = 0; i < corners.Length; i += 3)
        {
            Vector3 a = at[corners[i]], face = Vector3.Cross(at[corners[i + 1]] - a, at[corners[i + 2]] - a);
            if (face.Length() < 1e-12f) continue;
            seen++;
            if (Vector3.Dot(face, normals[corners[i]] + normals[corners[i + 1]] + normals[corners[i + 2]]) <= 0f) wrong++;
        }
        return seen;
    }

    public static void Run(Action<string, Action> test)
    {
        Relief pda = Measure(PdaUnit.FieldPda);
        Weathering Made(int seed = 5) => new(pda, WeatherLook.OnGlass, seed);
        bool Glass(int i) => pda.Kind[i] == Ground.Glass;
        bool Lower(int i) => Glass(i) && pda.At[i].Y < pda.Screen.Y - pda.Screen.Height / 2f + 0.008f;

        test("weather: every drop, flake, glint and the layer face the player, or the game does not draw them", () =>
        {
            foreach (bool snow in new[] { false, true })
            {
                Weathering w = Made(); var look = new WeatherLook(w, DeviceUnit.Pda); Run(w, Falling(1f, snow), 40f); look.Draw(Vector2.UnitY);
                foreach (ShapeList s in new[] { look.Drops, look.Mist, look.Marks, look.Beads, look.Flakes })
                {
                    int wrong = 0, seen = Clockwise(s.At, s.Normals, s.Corners(), ref wrong);
                    True(wrong <= seen / 200, $"{wrong} of {seen} are seen from behind"); True(seen > 0 == s.Count > 0, "count");
                }
                int bad = 0, all = snow ? Clockwise(w.Snow.At, w.Snow.Normals, pda.Corners(), ref bad) : 0; True(bad <= all / 25, $"layer: {bad} of {all}");
                True(snow ? look.Flakes.Count > 100 && w.Snow.HasLayer : look.Drops.Count > 60 && look.Mist.Count > 200 && look.Beads.Count > 60, "nothing there");
            }
        });
        test("weather: a drop shows the page upside down", () =>
        {
            var s = new ShapeList(1, 8, 2); s.Dome(0, Vector3.Zero, -Vector3.UnitZ, 0.001f, 1f, 0.5f, Vector2.UnitY, new(0.5f, 0.5f), new(6f, 9f), 2.6f);
            for (int i = 1; i < s.At.Length; i++) True(s.At[i].X * (s.Places[i].X - 0.5f) <= 1e-9f && s.At[i].Y * (s.Places[i].Y - 0.5f) <= 1e-9f && s.At[i].Z <= 0f, $"point {i}");
        });
        foreach (PdaUnit unit in Enum.GetValues<PdaUnit>())
            test($"weather, {unit}: the net fits the case and hides under it without snow", () =>
            {
                Relief r = Measure(unit); DeviceUnit u = DeviceUnit.Of(unit); int glass = r.Kind.Count(k => k == Ground.Glass), top = 0; float expected = u.Screen.Width * u.Screen.Height / (Relief.Cell * Relief.Cell);
                True(MathF.Abs(glass - expected) < 0.06f * expected, $"{glass} of {expected}"); True(r.Count < 65000 && r.Spots.Count > 120, $"{r.Count} {r.Spots.Count}");
                for (int i = 0; i < r.Count; i++)
                {
                    if (r.Kind[i] == Ground.Nothing) continue;
                    if (i >= r.Front * r.Columns) { top++; True(r.Low[i].Y < r.At[i].Y - 0.0009f, "top sticks out"); }
                    else True(r.Low[i].Z > r.At[i].Z + 0.0009f, $"front sticks out at {r.At[i]}");
                    True(MathF.Abs(r.Normal[i].Length() - 1f) < 0.01f, "normal");
                }
                True(top > 300, $"{top} on the top face");
            });
        test("snow: it builds up, in minutes when it is light and in about a minute when it is hard", () =>
        {
            float Until(float falls, float cover) { Weathering w = Made(); for (float t = 0f; t < 900f; t += Dt) { w.Update(Falling(falls, true), Dt); if (w.Cover >= cover) return t; } return 900f; }
            float hard = Until(1f, 0.5f), light = Until(0.35f, 0.38f); True(hard is > 35f and < 75f, $"hard {hard} s"); True(light is > 120f, $"light {light} s");
            Weathering w = Made(); float last = 0f; for (int i = 0; i < 6; i++) { Run(w, Falling(1f, true), 15f); float now = Snow(w, _ => true); True(now > last, "gets less"); last = now; }
        });
        test("snow: most lies on the top face, and it gathers at the lower edge of the glass", () =>
        {
            Weathering w = Made(); Run(w, Falling(1f, true), 45f); int front = pda.Front * pda.Columns;
            float Mean(Func<int, bool> of) => Snow(w, of) / Enumerable.Range(0, pda.Count).Count(of);
            float top = Mean(i => i >= front && pda.Kind[i] == Ground.Case), glass = Mean(Glass), low = Mean(Lower); True(top > 1.5f * glass, $"top {top}, glass {glass}"); True(low > 1.6f * glass, $"low {low}, glass {glass}");
        });
        test("snow: nothing falls on a glass that looks down, and more on one that looks up", () =>
        {
            float On(float back) { Weathering w = Made(); Run(w, Falling(1f, true, back), 20f); return Snow(w, Glass); }
            float under = On(-60f), upright = On(0f), flat = On(80f); True(under == 0f, $"under {under}"); True(flat > 1.6f * upright, $"{flat} {upright}");
        });
        test("snow: it holds while it is held still, and slides off in clumps when it is shaken", () =>
        {
            Weathering w = Made(); Run(w, Falling(1f, true, 60f), 60f); Weather still = Falling(0.0001f, true, 60f); float before = Snow(w, Glass); Run(w, still, 1f); float calm = Snow(w, Glass); True(calm > 0.97f * before, $"{before} to {calm}");
            Weather jolt = still with { DownX = 0.5f, DownY = -1.5f }; int most = 0; float lowest = 0f; for (int i = 0; i < 45; i++) { w.Update(jolt, Dt); most = Math.Max(most, w.Snow.Clumps.Count(c => c.IsThere)); foreach (Clump c in w.Snow.Clumps) if (c.IsThere) lowest = MathF.Min(lowest, c.SpeedY); }
            float after = Snow(w, Glass); True(after < 0.8f * calm, $"{calm} to {after}"); True(most > 5 && lowest < -0.02f, $"{most} clumps, {lowest}");
            Run(w, still, 6f); True(w.Snow.Clumps.Count(c => c.IsThere) < 4, "clumps stay on their way");
        });
        test("snow: under a roof it melts, leaves drops, and then it is dry", () =>
        {
            Weathering w = Made(); Run(w, Falling(1f, true), 45f); float cover = w.Cover; Run(w, Falling(0f, true), 25f); True(w.Snow.Cover < 0.6f * cover, $"{cover} to {w.Snow.Cover}"); True(w.Glass.Beads.Count(b => b.IsThere) > 5, "no water"); True(w.Case.Wet > 0f, "the case stays dry");
            Run(w, Falling(0f, true), 400f); True(w.IsClear && w.Cover == 0f && !w.Snow.HasLayer, $"{w.Glass.IsDry} {w.Case.IsDry} {w.Snow.IsClear}");
        });
        test("snow: a wipe clears the glass where the glove goes, and pushes a ridge to the left", () =>
        {
            foreach (WipeStyle style in Enum.GetValues<WipeStyle>())
            {
                Weathering w = Made(); Weather still = Falling(0f, true); Run(w, Falling(1f, true), 60f); float cover = w.Cover; var hands = new List<Glove>(); var m = new WipeMotion(1); m.Start(style);
                float[] was = Enumerable.Range(0, pda.Count).Select(w.Snow.Depth).ToArray();
                while (m.IsOn) { m.Update(Dt); if (m.Wiped is { } g) { hands.Add(g); w.Wipe(g); } w.Update(still, Dt); }
                bool Under(int i) => Glass(i) && hands.Any(h => h.Covers(pda.At[i].X, pda.At[i].Y)); float before = Enumerable.Range(0, pda.Count).Where(Under).Sum(i => was[i]), after = Snow(w, Under);
                True(after < 0.25f * before, $"{style}: {before} to {after}"); True(w.Cover < 0.62f * cover, $"{style}: {cover} to {w.Cover}");
                True(Enumerable.Range(0, pda.Count).Any(i => pda.Kind[i] != Ground.Nothing && !Under(i) && pda.At[i].X < 0f && w.Snow.Depth(i) > was[i] + 0.25f), $"{style}: no ridge, {Enumerable.Range(0, pda.Count).Where(i => pda.Kind[i] != Ground.Nothing && !Under(i) && pda.At[i].X < 0f).Max(i => w.Snow.Depth(i) - was[i])}");
                Run(w, still, 450f); True(w.IsClear, $"{style}: never dry again");
            }
        });
        test("rain: it gathers at the lower edge, spills over, and droplets fill the space between the drops", () =>
        {
            Weathering w = Made(); Run(w, Falling(1f, false), 60f); float low = -pda.Screen.Height / 2f; True(w.Glass.Beads.Count(b => b.IsThere && b.Y < low + 0.005f && b.R > 0.0012f) > 4, "no pool"); True(w.Glass.Mist.Count(m => m.R > 0f) > w.Glass.Mist.Length / 2, "no mist");
            Weather jolt = Falling(0f, false) with { DownY = -1.55f }; Run(w, jolt, 1.5f); True(w.Glass.Beads.Count(b => b.IsThere && b.Y < low + 0.005f && b.R > 0.0012f) < 4, "holds on when it is shaken");
            float C(float falls) { Weathering v = Made(); Run(v, Falling(falls, false), 60f); return v.Cover; }
            float hard = C(1f), light = C(0.25f); True(hard > 0.38f && light < 0.30f, $"{hard} {light}");
        });
        test("weather: put away it is clear at once, also half way through", () =>
        {
            foreach (bool snow in new[] { false, true }) { Weathering w = Made(); var look = new WeatherLook(w, DeviceUnit.Pda); Run(w, Falling(1f, snow), 41.3f); look.Draw(Vector2.UnitY); w.Clear(); look.Draw(Vector2.UnitY); True(w.IsClear && w.Cover == 0f && look.Drops.Count + look.Mist.Count + look.Marks.Count + look.Beads.Count + look.Flakes.Count == 0, "something stays"); True(w.Snow.At.SequenceEqual(pda.Low), "the layer stays"); }
        });
        test("weather: it costs little, and makes no garbage", () =>
        {
            foreach (bool snow in new[] { false, true })
            {
                Weathering w = Made(); var look = new WeatherLook(w, DeviceUnit.Pda); Weather hard = Falling(2f, snow); Run(w, hard, 20f); look.Draw(Vector2.UnitY); GC.Collect(); int garbage = GC.CollectionCount(0); long start = Stopwatch.GetTimestamp();
                for (int i = 0; i < 6000; i++) { w.Update(hard, 1f / 100f); look.Draw(Vector2.UnitY); }
                double each = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency / 6000; True(each < 0.25, $"{each:F3} ms a frame"); True(GC.CollectionCount(0) == garbage, "garbage");
            }
        });
    }
}
