using FieldTerminal.Core;

internal static class RaidTests
{
    private static void Eq<T>(T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"expected {expected}, got {actual}");
    }

    private static Kill K(KillKind kind) => new(kind, "", "", 0f, false);

    private class Old { public string Show(string a, int b) => a + b; }
    private enum Kinds { Main, Mini }
    private class Base { private readonly int _hidden = 7; public int Seen => _hidden; }
    private sealed class Newer : Base
    {
        public string Show(string a, int b, bool c = false) => a + b + c;
        public string Show(int b) => "wrong" + b;
        public string Kind(Kinds kind) => kind.ToString();
    }
    private sealed class Wheel { public void Turn() { } }
    private sealed class Middle(Outer outer) { public Outer Back = outer; private readonly object _renamed = new Wheel(); public bool Used => _renamed != null; }
    private sealed class Outer { private readonly Middle _middle; public Outer() => _middle = new Middle(this); public bool Used => _middle != null; }

    public static void Run(Action<string, Action> test)
    {
        test("pages go one by one and stop at the ends", () =>
        {
            Eq(PdaPage.Tasks, PdaPages.Beside(PdaPage.Map, 1)); Eq(PdaPage.Notices, PdaPages.Beside(PdaPage.Tasks, 1));
            Eq(PdaPage.Stats, PdaPages.Beside(PdaPage.Stats, 1)); Eq(PdaPage.Map, PdaPages.Beside(PdaPage.Map, -1));
            Eq(PdaPage.Map, PdaPages.After(PdaPage.Stats));
        });
        test("what was done before the raid is no news", () =>
        {
            var n = new RaidNotices();
            Eq(false, n.IsNews("a", true)); Eq(false, n.IsNews("b", false)); n.EndFirstLook();
            Eq(false, n.IsNews("a", true)); Eq(true, n.IsNews("b", true)); Eq(false, n.IsNews("b", true));
        });
        test("an objective that is undone and done again is shown once", () =>
        {
            var n = new RaidNotices(); n.IsNews("a", false); n.EndFirstLook();
            Eq(true, n.IsNews("a", true)); Eq(false, n.IsNews("a", false)); Eq(false, n.IsNews("a", true));
        });
        test("a task that starts in the raid brings no old news, an achievement does", () =>
        {
            var n = new RaidNotices(); n.EndFirstLook();
            Eq(false, n.IsNews("objective", true)); Eq(true, n.IsNews("achievement", true, newMeansDone: true));
        });
        test("newest notice first, unread until looked at", () =>
        {
            var n = new RaidNotices();
            n.Add(new Notice(NoticeKind.Subtask, "1", "", "", "", 1f)); n.Add(new Notice(NoticeKind.Achievement, "2", "", "", "", 2f));
            Eq("2", n.All[0].Id); Eq(2, n.Unread); n.MarkRead(); Eq(0, n.Unread); Eq(2, n.All.Count);
        });
        test("time of a notice", () => { Eq("Just now", RaidNotices.Ago(59f)); Eq("1 min ago", RaidNotices.Ago(60f)); Eq("12 min ago", RaidNotices.Ago(779f)); });
        test("kinds of enemies", () =>
        {
            Eq(KillKind.Pmc, RaidStats.Kind("Bear", "pmcBEAR", false, false)); Eq(KillKind.Pmc, RaidStats.Kind("Savage", "pmcUSEC", false, false));
            Eq(KillKind.Scav, RaidStats.Kind("Savage", "assault", false, false)); Eq(KillKind.Scav, RaidStats.Kind("Savage", "cursedAssault", false, false));
            Eq(KillKind.Sniper, RaidStats.Kind("Savage", "marksman", false, false)); Eq(KillKind.Boss, RaidStats.Kind("Savage", "bossKilla", true, false));
            Eq(KillKind.Guard, RaidStats.Kind("Savage", "followerGluharAssault", false, true)); Eq(KillKind.Guard, RaidStats.Kind("Savage", "bossBoarSniper", true, false));
            Eq(KillKind.Raider, RaidStats.Kind("Savage", "pmcBot", false, false)); Eq(KillKind.Rogue, RaidStats.Kind("Savage", "exUsec", false, false));
            Eq(KillKind.Cultist, RaidStats.Kind("Savage", "sectantPriest", true, false)); Eq(KillKind.Other, RaidStats.Kind("Savage", "infectedAssault", false, false));
        });
        test("kill rows: three always, others when there are some", () =>
        {
            Eq("Scav0 Pmc0 Boss0", Row([])); Eq("Scav2 Pmc0 Boss0 Rogue1", Row([K(KillKind.Scav), K(KillKind.Rogue), K(KillKind.Scav)]));
            static string Row(Kill[] kills) => string.Join(" ", RaidStats.Rows(kills).Select(r => $"{r.Kind}{r.Count}"));
        });
        test("worth: attachments count with their weapon", () =>
        {
            Eq((900.0, "gun", 600.0), RaidStats.Worth([new("gun", "gun", 200), new("sight", "gun", 400), new("card", "card", 300)]));
            Eq((0.0, "", 0.0), RaidStats.Worth([])); Eq((0.0, "", 0.0), RaidStats.Worth([new("x", "x", 0)]));
        });
        test("numbers on the stats page", () =>
        {
            Eq("1,234,567", RaidStats.Number(1234567.4)); Eq("+0", RaidStats.Change(-0.2)); Eq("-1,500", RaidStats.Change(-1500)); Eq("+20", RaidStats.Change(20));
            Eq("-", RaidStats.Accuracy(0, 0)); Eq("33%", RaidStats.Accuracy(3, 1)); Eq("100%", RaidStats.Accuracy(1, 8)); // buckshot hits more than once
            Eq("999 m", RaidStats.Distance(999)); Eq("1.5 km", RaidStats.Distance(1540));
            Eq("MP-133, 1 m, headshot", RaidStats.Details(new(KillKind.Scav, "", "MP-133", 0.3f, true))); Eq("", RaidStats.Details(K(KillKind.Scav)));
        });
        test("groups of numbers", () =>
        {
            var groups = RaidStats.Groups(new StatsPage { Kills = [new(KillKind.Boss, "", "", 86f, true)], Shots = 10, Hits = 4, Health = 440, MostHealth = 440, Seconds = 605, Weight = 31.25 });
            Eq("Kills Combat Body Looting Raid", string.Join(" ", groups.Select(g => g.Title)));
            string all = string.Join(";", groups.SelectMany(g => g.Rows).Select(r => $"{r.Name}={r.Value}")) + ";";
            foreach (string part in new[] { "Bosses=1;", "Accuracy=40%;", "Longest kill=86 m;", "Health=440 / 440;", "Time=10:05;" })
                if (!all.Contains(part)) throw new Exception($"{part} is not in {all}");
        });
        test("another mod is used by name, also when a function got more parameters", () =>
        {
            Eq("a5", LooseCall.Invoke(new Old(), "Show", "a", 5)); Eq("a5False", LooseCall.Invoke(new Newer(), "Show", "a", 5)); Eq("Mini", LooseCall.Invoke(new Newer(), "Kind", "mini"));
            Eq(7, LooseCall.Get(new Newer(), "_hidden")); Eq(true, LooseCall.Has(new Old(), "Show"));
            try { LooseCall.Invoke(new Old(), "Gone"); } catch (MissingMethodException) { return; }
            throw new Exception("a missing function has to be an error");
        });
        test("a part of another mod is found by what it can do", () =>
        {
            object? part = LooseCall.FindPart(new Outer(), p => LooseCall.Has(p, "Turn"), t => t.IsNested);
            Eq(typeof(Wheel), part?.GetType()); Eq(null, LooseCall.FindPart(new Outer(), p => LooseCall.Has(p, "Fly"), t => t.IsNested));
        });
        test("counters start at the raid, also when the game clears them later", () =>
        {
            var c = new SinceStart(); Eq(0.0, c.Read(5)); Eq(2.0, c.Read(7)); Eq(1.0, c.Read(1)); Eq(4.0, c.Read(4));
            var z = new SinceStart(); Eq(0.0, z.Read(0)); Eq(3.0, z.Read(3));
        });
    }
}
