using System.IO.Compression;
using FieldTerminal.Core;


internal static class CameraTests
{
    private static void True(bool value, string what) { if (!value) throw new Exception($"not true: {what}"); }
    private static void Same<T>(T expected, T actual) { if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"expected {expected}, got {actual}"); }

    private static ushort Half(float v)
    {
        if (v <= 0f) return 0;
        int power = (int)MathF.Floor(MathF.Log(v) / MathF.Log(2f));
        return power < -14 ? (ushort)(v / 5.9604645E-08f) : (ushort)(power + 15 << 10 | (int)((v / MathF.Pow(2f, power) - 1f) * 1024f));
    }

    private static byte[] Seen(int wide, int high, Func<int, int, float> light)
    {
        var all = new byte[wide * high * 8];
        for (int y = 0, i = 0; y < high; y++)
        for (int x = 0; x < wide; x++)
        for (int c = 0; c < 4; c++) { ushort h = Half(c == 3 ? 0f : light(x, y)); all[i++] = (byte)h; all[i++] = (byte)(h >> 8); }
        return all;
    }

    public static void Run(Action<string, Action> test)
    {
        test("the hand beside the gun turns without a jolt, at any frame rate", () =>
        {
            foreach (float speed in new[] { 60f, 120f, 200f, 350f, -120f, -200f })
            {
                float end = 0f;
                foreach (int rate in new[] { 30, 60, 144 })
                {
                    var trail = new TurnTrail();
                    float before = 0f, slip = 0f, most = 0f, dt = 1f / rate;
                    for (float t = 0f; t < 3f; t += dt)
                    {
                        float view = t < 1f ? speed : 0f;
                        trail.Update(view, 0f, dt);
                        float world = (trail.Yaw - before) / dt + view; // the hand's own speed
                        if (t > 0f && MathF.Abs(speed) <= 200f && rate == 60) most = MathF.Max(most, MathF.Abs(world - slip) / dt);
                        (before, slip) = (trail.Yaw, world);
                        True(trail.Yaw <= TurnTrail.Right * 1.26f && trail.Yaw >= -TurnTrail.Left * 1.26f, $"{speed}: {trail.Yaw} degrees off");
                        if (rate == 60 && MathF.Abs(t - 1.1f) < dt / 2f) end = trail.Yaw;
                    }
                    True(MathF.Abs(trail.Yaw) < 0.05f, $"does not come to rest, {trail.Yaw}");
                    True(most < 3400f, $"{speed}: a jolt of {most} degrees/s2");
                }
                True(MathF.Sign(end) == MathF.Sign(speed), $"{speed}: it stops dead, {end}");
            }
        });
        test("half numbers", () =>
        {
            foreach (float v in new[] { 0f, 0.0001f, 0.05f, 0.5f, 1f, 3.7f, 900f }) True(MathF.Abs(HalfNumber.Of(Half(v)) - v) <= v * 0.002f + 1e-7f, $"{v} is {HalfNumber.Of(Half(v))}");
            True(HalfNumber.Of(0xBC00) == -1f && float.IsNaN(HalfNumber.Of(0x7E00)) && float.IsPositiveInfinity(HalfNumber.Of(0x7C00)), "the odd ones");
        });
        test("the light around the player: sun, shade, clouds, dusk, night, rooms", () =>
        {
            float sun = Surroundings.Stops(0.7f, 0f, 1f, true, false), shade = Surroundings.Stops(0.7f, 0f, 0.6f, false, false), grey = Surroundings.Stops(0.7f, 1f, 1f, false, false), dusk = Surroundings.Stops(0f, 0f, 1f, false, false),
                night = Surroundings.Stops(-0.5f, 0f, 1f, false, false), window = Surroundings.Stops(0.7f, 0f, 0.2f, false, true), room = Surroundings.Stops(0.7f, 0f, 0f, false, true), dark = Surroundings.Stops(-0.5f, 0f, 0f, false, true);
            float[] order = [sun, shade, window, room]; for (int i = 1; i < order.Length; i++) True(order[i] < order[i - 1] - 0.3f, $"{i}: {string.Join(" ", order)}");
            True(grey < sun - 0.8f && grey > window && dusk < shade && night < dusk && dark >= room - 0.01f, $"{dusk} {night} {dark}");
            True(ScreenGlow.Part(sun) > 0.98f && ScreenGlow.Part(night) < 0.02f && ScreenGlow.Part(room) is > 0.1f and < 0.4f, "from one end of the screen's range to the other");
            for (float s = -1f, before = -99f; s <= 1f; s += 0.01f) { float now = Surroundings.Stops(s, 0.3f, 1f, false, false); True(now >= before - 0.04f && now - before < (before < -90f ? 999f : 1.2f), $"{s}: {before} to {now}"); before = now; }
        });
        test("put away beside the gun, the whole way down is made free first", () =>
        {
            var room = new GunClearance();
            // Nothing is in the way where it is held, but on its way down there is the gun.
            GunClearance.Ball[] gun = [new(new(-0.02f, -0.30f, 0.30f), 0.04f)];
            System.Numerics.Vector3 held = new(-0.087f, -0.125f, 0.328f), size = new(0.13f, 0.08f, 0.02f);
            for (int i = 0; i < 60; i++) room.Update(gun, 1, held, System.Numerics.Quaternion.Identity, size, false, 1f, 1f / 60f);
            True(MathF.Abs(room.Now) < 0.001f, $"held it stays, {room.Now}");
            for (int i = 0; i < 30; i++) room.Update(gun, 1, held, System.Numerics.Quaternion.Identity, size, false, 1f, 1f / 60f, held with { Y = -0.44f }, System.Numerics.Quaternion.Identity);
            True(held.X + room.Now + size.X / 2f < -0.06f && room.Now >= -GunClearance.MostDown, $"to the left by {room.Now}");
        });
        test("flash: off, on, and by itself only in the dark", () =>
        {
            True(!Darkroom.Flashes(PdaFlash.Off, null) && !Darkroom.Flashes(PdaFlash.Off, -9f) && Darkroom.Flashes(PdaFlash.On, 0f), "off and on");
            True(Darkroom.Flashes(PdaFlash.Automatic, -6f) && Darkroom.Flashes(PdaFlash.Automatic, null) && !Darkroom.Flashes(PdaFlash.Automatic, -2f), "automatic");
        });
        test("a bright sky above dark ground keeps its tones", () =>
        {
            byte[] seen = Seen(48, 32, (_, y) => y >= 18 ? 0.8f : 0.04f), photo = Darkroom.Develop(seen, 48, 32)!;
            True(photo[0] is > 200 and < 250, $"the sky is {photo[0]}"); True(photo[photo.Length - 1] > 25, $"the ground is {photo[photo.Length - 1]}");
            True(Darkroom.Exposure(Seen(48, 32, (_, _) => 0.125f), 48 * 32) is { } e && MathF.Abs(e / Darkroom.Exposure(-3f) - 1f) < 0.01f, "an even picture keeps the usual exposure");
        });
        test("photos are neither black nor white, by day and by night, and stand upright", () =>
        {
            foreach (float light in new[] { 0.002f, 0.02f, 0.3f, 3f })
            {
                // Bright above, dark below. The lowest row comes first.
                byte[] photo = Darkroom.Develop(Seen(48, 32, (_, y) => light * (y >= 16 ? 2f : 0.5f)), 48, 32)!;
                True(photo[0] > photo[photo.Length - 1], $"{light} is upside down"); if (light >= 0.02f) True(photo.Average(b => (int)b) is > 60 and < 215, $"{light}: {photo.Average(b => (int)b)}");
            }
            True(Darkroom.Develop(Seen(48, 32, (_, _) => 0f), 48, 32) == null, "nothing seen at all");
            for (float x = 0f, before = -1f; x < 4f; x += 0.01f) { float y = Darkroom.Curve(x); True(y >= before && y is >= 0f and <= 1f, $"curve at {x}"); before = y; }
        });
        test("the file is a right PNG, and never takes the place of another", () =>
        {
            const int wide = 31, high = 17;
            var photo = new byte[wide * high * 3];
            new Random(4).NextBytes(photo);
            for (int i = 0; i < photo.Length / 2; i++) photo[i] = (byte)(i / 9);
            using var file = new MemoryStream();
            Darkroom.WritePng(file, photo, wide, high);
            byte[] all = file.ToArray();
            int Read(int at) => all[at] << 24 | all[at + 1] << 16 | all[at + 2] << 8 | all[at + 3];
            Same(wide, Read(16)); Same(high, Read(20)); int length = Read(33); True(all[37] == 'I' && all[38] == 'D', "the data comes next");
            using var unpacked = new MemoryStream();
            using (var inflate = new DeflateStream(new MemoryStream(all, 43, length - 6), CompressionMode.Decompress)) inflate.CopyTo(unpacked);
            byte[] lines = unpacked.ToArray(), back = new byte[photo.Length];
            Same(high * (wide * 3 + 1), lines.Length);
            for (int y = 0; y < high; y++)
            for (int x = 0; x < wide * 3; x++)
            {
                int i = y * wide * 3 + x;
                back[i] = (byte)(lines[y * (wide * 3 + 1) + 1 + x] + (lines[y * (wide * 3 + 1)] == 2 ? y > 0 ? back[i - wide * 3] : 0 : x >= 3 ? back[i - 3] : 0));
            }
            True(back.SequenceEqual(photo), "the same points come out");
            string folder = Path.Combine(Path.GetTempPath(), "fieldterminal-" + Guid.NewGuid().ToString("N"));
            try
            {
                var when = new DateTime(2026, 12, 27, 18, 5, 33);
                Same("2026-12-27_18-05-33_Streets-of-Tarkov.png", Path.GetFileName(Darkroom.Save(photo, wide, high, folder, when, "Streets of Tarkov")));
                Same("2026-12-27_18-05-33_Streets-of-Tarkov_2.png", Path.GetFileName(Darkroom.Save(photo, wide, high, folder, when, "Streets of Tarkov")));
                Same("2026-12-27_18-05-33.png", Darkroom.Name(when, "/:*?"));
            }
            finally { Directory.Delete(folder, true); }
        });
        test("a film: the pace, the order and the file", () =>
        {
            foreach (int rate in new[] { 60, 90, 120 })
            foreach (int frames in new[] { 47, 144, 240 })
            {
                var pace = new FilmPace(rate);
                long before = -1;
                int kept = 0;
                for (int i = 0; i < frames * 10; i++) if (pace.At(100.0 + i / (double)frames) is { } at) { True(at > before, "never back"); before = at; kept++; }
                True(Math.Abs(before - 10 * rate) <= rate / frames + 2, $"ten seconds are {before} places at {rate}");
                True(kept >= 10 * Math.Min(rate, frames) * 0.97f, $"{kept} pictures at {rate} from {frames}");
            }
            string? keep = Environment.GetEnvironmentVariable("FT_FILM");
            string folder = keep ?? Path.Combine(Path.GetTempPath(), "fieldterminal-" + Guid.NewGuid().ToString("N"));
            const int wide = 800, high = 600;
            try
            {
                string path = Path.Combine(folder, "film.avi");
                var film = new FilmMaker(path, wide, high, 60);
                uint Small(float v, int fine) { if (v < 6.2E-05f) return 0; int power = (int)MathF.Floor(MathF.Log(v) / MathF.Log(2f)); return (uint)(power + 15 << fine | (int)((v / MathF.Pow(2f, power) - 1f) * (1 << fine))); }
                int given = 0;
                for (int i = 0; i < 60; i++)
                {
                    if (i % 10 == 7) continue; // the game was late
                    byte[]? room;
                    while ((room = film.Room()) == null) Thread.Sleep(1);
                    for (int y = 0, to = 0; y < high; y++)
                    for (int x = 0; x < wide; x++)
                    {
                        bool ball = (x - 100 - i * 10) * (x - 100 - i * 10) + (y - 450) * (y - 450) < 2500; // high up, it goes to the right
                        float r = ball ? 1.2f : x / 800f, g = ball ? 0.05f : y / 600f, b = ball ? 0.02f : 0.2f;
                        uint point = Small(r, 6) | Small(g, 6) << 11 | Small(b, 5) << 22;
                        for (int k = 0; k < 4; k++) room[to++] = (byte)(point >> 8 * k);
                    }
                    film.Add(i);
                    given++;
                }
                var waited = System.Diagnostics.Stopwatch.StartNew();
                film.Wait(300); // not ended yet, so nothing comes
                True(waited.ElapsedMilliseconds is >= 280 and < 550, $"one wait for all of them together, not one for each: {waited.ElapsedMilliseconds} ms");
                film.End();
                film.Wait(20000);
                True(film.IsOver && film.Error == null, $"it ends well, {film.Error}");
                Same(given, film.Pictures);
                byte[] file = File.ReadAllBytes(path);
                int At(int i) => BitConverter.ToInt32(file, i);
                string Word(int i) => System.Text.Encoding.ASCII.GetString(file, i, 4);
                Same(file.Length - 8, At(4));
                Same(60, At(48));
                int movie = 12 + 8 + At(16);
                True(Word(movie) == "LIST" && Word(movie + 8) == "movi", "the pictures are where they belong");
                int list = movie + 8 + At(movie + 4);
                True(Word(list) == "idx1" && At(list + 4) == 60 * 16, "the list");
                for (int i = 0; i < 60; i++)
                {
                    int entry = list + 8 + i * 16, at = movie + 8 + At(entry + 8), length = At(entry + 12);
                    True(Word(at) == "00dc" && At(at + 4) == length, $"picture {i}");
                    if (i % 10 == 7) Same(0, length); else True(file[at + 8] == 0xFF && file[at + 9] == 0xD8 && file[at + 6 + length] == 0xFF && file[at + 7 + length] == 0xD9, $"picture {i} is whole");
                }
            }
            finally { if (keep == null && Directory.Exists(folder)) Directory.Delete(folder, true); }
        });
    }
}
