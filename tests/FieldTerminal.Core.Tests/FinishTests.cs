using System.IO.Compression;
using System.Numerics;
using FieldTerminal.Core;

/// <summary>Cases of metal, what they mirror, and the stones in them.</summary>
internal static class FinishTests
{
    private static void True(bool value, string what) { if (!value) throw new Exception($"not true: {what}"); }
    private static void Same<T>(T expected, T actual) { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"expected {expected}, got {actual}"); }
    private static readonly (string Folder, string Picture, string Mesh, PdaUnit Unit)[] Devices = [("build", "T_PDA", "pda", PdaUnit.FieldPda), ("build_rugged", "T_Rugged", "rugged", PdaUnit.RuggedTablet), ("build_console", "T_Console", "console", PdaUnit.HandheldConsole)];

    private static string Models()
    {
        string at = AppContext.BaseDirectory;
        while (!Directory.Exists(Path.Combine(at, "assets", "model"))) at = Path.GetDirectoryName(at.TrimEnd(Path.DirectorySeparatorChar)) ?? throw new DirectoryNotFoundException("assets");
        return Path.Combine(at, "assets", "model");
    }

    private static StoneSeat[] Seats(string file)
    {
        using var r = new BinaryReader(File.OpenRead(file));
        var seats = new StoneSeat[r.ReadInt32()];
        Vector3 Three() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        for (int i = 0; i < seats.Length; i++) seats[i] = new StoneSeat(Three(), Three(), r.ReadSingle());
        return seats;
    }

    public static void Run(Action<string, Action> test)
    {
        test("four times four points come back from the graphics card's format as they went in", () =>
        {
            var random = new Random(4); var texel = new Vector4[16]; var back = new Vector4[16]; var data = new byte[16];
            for (int n = 0; n < 400; n++)
            {
                Vector4 a = new(random.NextSingle(), random.NextSingle(), random.NextSingle(), random.NextSingle()), b = new(random.NextSingle(), random.NextSingle(), random.NextSingle(), random.NextSingle());
                for (int i = 0; i < 16; i++) texel[i] = Vector4.Lerp(a, b, i / 15f);
                foreach (int block in (int[])[8, 16])
                {
                    FinishPaint.Write(data, 0, block, texel); FinishPaint.Read(data, 0, block, back);
                    float far = 0f; for (int i = 0; i < 16; i++) { Vector4 d = Vector4.Abs(back[i] - texel[i]); far = Math.Max(far, Math.Max(d.X, Math.Max(d.Y, d.Z))); if (block == 16) True(d.W < 0.08f, $"alpha {d.W}"); }
                    True(far < 0.26f, $"{block}: {far} away");
                }
            }
        });
        test("a case of metal is metal where paint was, and everything else stays", () =>
        {
            const int size = 256;
            byte[] picture = new byte[Sizes(size, 16)], gloss = new byte[Sizes(size / 2, 8)], mask = new byte[size * size]; // with all smaller sizes
            var grey = Enumerable.Repeat(new Vector4(0.3f, 0.3f, 0.3f, 0.24f), 16).ToArray(); for (int i = 0; i < picture.Length; i += 16) FinishPaint.Write(picture, i, 16, grey);
            var dull = Enumerable.Repeat(new Vector4(0.4f, 0.4f, 0.4f, 1f), 16).ToArray(); for (int i = 0; i < gloss.Length; i += 8) FinishPaint.Write(gloss, i, 8, dull);
            for (int y = 0; y < size; y++) for (int x = 0; x < size / 2; x++) mask[y * size + x] = (byte)(x is >= 40 and < 60 && y is >= 40 and < 60 ? 0xFF : 0xF0);
            foreach (PdaCase paint in Enum.GetValues<PdaCase>())
            {
                if (Finish.Of(paint) is not { } finish) continue;
                (byte[] metal, byte[] sharp) = FinishPaint.Make(picture, gloss, mask, size, size / 2, finish); Same(picture.Length, metal.Length); Same(gloss.Length, sharp.Length);
                Vector4 At(byte[] d, int s, int block, int x, int y) { var t = new Vector4[16]; FinishPaint.Read(d, (y / 4 * (s / 4) + x / 4) * block, block, t); return t[y % 4 * 4 + x % 4]; }
                Vector4 bare = At(metal, size, 16, 20, 20), ink = At(metal, size, 16, 50, 50), other = At(metal, size, 16, 200, 20);
                True(bare.W > 0.85f && ink.W < 0.2f && Math.Abs(other.W - 0.06f) < 0.01f && Math.Abs(other.X - 0.3f) < 0.03f, $"{paint}: {bare} {ink} {other}");
                True(At(sharp, size / 2, 8, 10, 10).X > 0.75f && Math.Abs(At(sharp, size / 2, 8, 100, 10).X - 0.4f) < 0.03f, $"{paint} gloss");
                True(Math.Abs(Light(ink) - Light(bare)) > 0.05f || finish.PaleInk && Light(ink) > 0.4f || Light(finish.Tint) > 0.3f, $"{paint}: letters cannot be read");
            }
            static int Sizes(int size, int block) { int all = 0; for (int s = size; s >= 1; s /= 2) all += Math.Max(1, s / 4) * Math.Max(1, s / 4) * block; return all; }
            static float Light(object of) => of is Vector4 v ? (v.X + v.Y + v.Z) / 3f : of is Vector3 w ? (w.X + w.Y + w.Z) / 3f : 0f;
        });
        test("the mirrored room has no seams, and is dark in the dark", () =>
        {
            for (int face = 0; face < 6; face++) for (int other = 0; other < 6; other++)
                if (face != other && face / 2 == other / 2) True(Vector3.Dot(Mirrored.Way(face, 0f, 0f), Mirrored.Way(other, 0f, 0f)) < -0.99f, "opposite faces");
            // The four corners of every face are shared by three faces.
            var corners = Enumerable.Range(0, 6).SelectMany(f => new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) }.Select(c => Mirrored.Way(f, c.Item1, c.Item2))).Select(v => (MathF.Round(v.X, 3), MathF.Round(v.Y, 3), MathF.Round(v.Z, 3))).GroupBy(v => v).ToArray();
            True(corners.Length == 8 && corners.All(c => c.Count() == 3), "corners");
            foreach (var room in Enum.GetValues<Mirrored.Room>()) { Vector3[] all = Mirrored.Face(room, 5); True(all.All(c => c.X is >= 0f and <= 1f && c.Y is >= 0f and <= 1f && c.Z is >= 0f and <= 1f) && all.Max(c => c.Y) > 2f * all.Average(c => c.Y), $"{room}"); }
            True(Mirrored.Strength(-1.4f) > 0.55f && Mirrored.Strength(-4.6f) < 0.25f && Mirrored.Strength(-7f) < 0.1f && Mirrored.Strength(-7f) > 0f, "brightness");
        });
        test("stones sit on the case beside the screen and the buttons, and fit into one mesh", () =>
        {
            foreach (var (folder, picture, mesh, kind) in Devices)
            {
                StoneSeat[] seats = Seats(Path.Combine(Models(), folder, mesh + ".stones")); DeviceUnit unit = DeviceUnit.Of(kind); True(seats.Length > 150, $"{mesh}: {seats.Length}");
                foreach (StoneSeat s in seats)
                {
                    True(!unit.Screen.Covers(s.At.X, s.At.Y, s.Radius * 0.9f), $"{mesh}: on the screen {s}"); True(s.Normal.Z < -0.8f && Math.Abs(s.At.X) < unit.Width / 2f && Math.Abs(s.At.Y) < unit.Height / 2f, $"{mesh}: {s}");
                }
                for (int i = 0; i < seats.Length; i++) for (int j = 0; j < i; j++) True(Vector3.Distance(seats[i].At, seats[j].At) > (seats[i].Radius + seats[j].Radius) * 1.05f, $"{mesh}: two in one place");
                (float[] points, int[] corners) = Stones.Mesh(seats); int count = points.Length / 8; True(count < 65535 && corners.All(c => c >= 0 && c < count), $"{mesh}: {count} points");
                Vector3 P(int i) => new(points[i * 8], points[i * 8 + 1], points[i * 8 + 2]); Vector3 N(int i) => new(points[i * 8 + 3], points[i * 8 + 4], points[i * 8 + 5]);
                // Clockwise from outside, as the game wants it: the cross product points out.
                for (int c = 0; c < corners.Length; c += 3) { Vector3 cross = Vector3.Cross(P(corners[c + 1]) - P(corners[c]), P(corners[c + 2]) - P(corners[c])); True(Vector3.Dot(cross, N(corners[c])) > 0f && N(corners[c]).Z < 0.3f, $"{mesh}: a facet looks inwards, {N(corners[c])}"); }
            }
        });
        test("every device has the picture of where its paint is", () =>
        {
            foreach (var (folder, picture, _, _) in Devices)
            {
                using var unpacked = new DeflateStream(File.OpenRead(Path.Combine(Models(), folder, picture + ".mask")), CompressionMode.Decompress); using var whole = new MemoryStream(); unpacked.CopyTo(whole); byte[] mask = whole.ToArray();
                Same(2048 * 2048, mask.Length); float paint = mask.Count(b => b >> 4 == 15) / (float)mask.Length, ink = mask.Count(b => (b & 15) > 7) / (float)mask.Length; True(paint is > 0.25f and < 0.8f && ink is > 0.0005f and < 0.03f, $"{picture}: {paint} {ink}");
            }
        });
        test("cases and stones have names one can read", () => { Same("Rose gold", Themes.Words("RoseGold")); Same("Gold", Themes.Words("Gold")); Same("Black diamond", Themes.Words(PdaStones.BlackDiamond.ToString())); });
    }
}
