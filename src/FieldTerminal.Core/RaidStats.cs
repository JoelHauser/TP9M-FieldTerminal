using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace FieldTerminal.Core;

public enum KillKind { Scav, Pmc, Boss, Sniper, Guard, Raider, Rogue, Cultist, Other }

/// <param name="Name">Empty when only the kind is worth showing.</param>
/// <param name="Metres">How far away.</param>
public sealed record Kill(KillKind Kind, string Name, string Weapon, float Metres, bool Head);

/// <param name="Owner">The item this one is attached to or loaded in, or its own id.</param>
/// <param name="Price">Of the whole stack.</param>
/// <param name="Stacks">Money and ammo: these get split and merged, so they are told apart by their number and not by their id.</param>
public readonly record struct Valued(string Id, string Owner, double Price, string Template = "", int Amount = 1, bool Stacks = false);

/// <summary>What the player had when the raid started, to tell it from what was found.</summary>
public sealed class Brought
{
    private readonly HashSet<string> _ids = [];
    private readonly Dictionary<string, int> _amounts = [];

    public Brought(IEnumerable<Valued> items)
    {
        foreach (Valued item in items)
            if (item.Stacks) _amounts[item.Template] = _amounts.GetValueOrDefault(item.Template) + item.Amount;
            else _ids.Add(item.Id);
    }

    public List<Valued> Found(IReadOnlyCollection<Valued> now)
    {
        // Something found and put on a brought weapon counts by itself.
        List<Valued> found = now.Where(i => !i.Stacks && !_ids.Contains(i.Id)).Select(i => _ids.Contains(i.Owner) ? i with { Owner = i.Id } : i).ToList();
        foreach (var stacks in now.Where(i => i.Stacks && i.Amount > 0).GroupBy(i => i.Template))
        {
            int amount = stacks.Sum(i => i.Amount), more = amount - _amounts.GetValueOrDefault(stacks.Key);
            if (more > 0) found.Add(new Valued(stacks.First().Id, stacks.First().Id, stacks.Sum(i => i.Price) / amount * more, stacks.Key, more, true));
        }
        return found;
    }
}

/// <summary>Everything on the stats page.</summary>
public sealed record StatsPage
{
    public double Value { get; init; }
    public double Gained { get; init; }
    /// <summary>The most valuable thing found in this raid.</summary>
    public string BestName { get; init; } = "";
    public double BestValue { get; init; }
    public IReadOnlyList<Kill> Kills { get; init; } = [];
    public int Headshots { get; init; }
    public int Shots { get; init; }
    public int Hits { get; init; }
    public double Damage { get; init; }
    public double ArmorDamage { get; init; }
    public double Health { get; init; }
    public double MostHealth { get; init; }
    public double HealthLost { get; init; }
    public double Healed { get; init; }
    public double Energy { get; init; }
    public double Water { get; init; }
    public int Fractures { get; init; }
    public int Medicines { get; init; }
    public int Meals { get; init; }
    public int Bodies { get; init; }
    public int Containers { get; init; }
    public int Safes { get; init; }
    public int Items { get; init; }
    public double Cash { get; init; }
    public double Walked { get; init; }
    public double Weight { get; init; }
    public double Experience { get; init; }
    public double Seconds { get; init; }
}

public static class RaidStats
{
    public static KillKind Kind(string side, string role, bool boss, bool guard)
    {
        bool Is(string part) => role.Contains(part, StringComparison.OrdinalIgnoreCase);
        if (side is "Bear" or "Usec" || Is("pmcBEAR") || Is("pmcUSEC")) return KillKind.Pmc;
        if (Is("sectant") || Is("sectact")) return KillKind.Cultist; // the game has it spelled both ways
        if (Is("exUsec")) return KillKind.Rogue;
        if (Is("pmcBot")) return KillKind.Raider;
        if (Is("marksman")) return KillKind.Sniper;
        // By name too: the game does not count every guard of a boss as one.
        if (guard || role.StartsWith("follower", StringComparison.Ordinal) || role == "bossBoarSniper") return KillKind.Guard;
        if (boss || role.StartsWith("boss", StringComparison.Ordinal)) return KillKind.Boss;
        return Is("assault") && !Is("infected") ? KillKind.Scav : KillKind.Other;
    }

    public static string Name(KillKind kind, bool one) => kind switch
    {
        KillKind.Scav => one ? "Scav" : "Scavs",
        KillKind.Pmc => one ? "PMC" : "PMCs",
        KillKind.Boss => one ? "Boss" : "Bosses",
        KillKind.Sniper => one ? "Sniper scav" : "Sniper scavs",
        KillKind.Guard => one ? "Boss guard" : "Boss guards",
        KillKind.Raider => one ? "Raider" : "Raiders",
        KillKind.Rogue => one ? "Rogue" : "Rogues",
        KillKind.Cultist => one ? "Cultist" : "Cultists",
        _ => one ? "Other" : "Others",
    };

    /// <summary>Scavs, PMCs and bosses always, the others once there is one.</summary>
    public static List<(KillKind Kind, int Count)> Rows(IReadOnlyList<Kill> kills) =>
        Enum.GetValues<KillKind>().Select(k => (k, kills.Count(x => x.Kind == k))).Where(r => r.k <= KillKind.Boss || r.Item2 > 0).ToList();

    /// <summary>The worth of everything, and the item worth most together with what is on and in it.</summary>
    public static (double Total, string Best, double BestValue) Worth(IEnumerable<Valued> items)
    {
        var owners = new Dictionary<string, double>();
        foreach (Valued item in items) owners[item.Owner] = owners.GetValueOrDefault(item.Owner) + item.Price;
        if (owners.Count == 0) return (0, "", 0);
        var best = owners.MaxBy(o => o.Value);
        return best.Value > 0 ? (owners.Values.Sum(), best.Key, best.Value) : (0, "", 0);
    }

    /// <summary>The groups of numbers under the big ones, in the order they are shown.</summary>
    public static List<(string Title, List<(string Name, string Value)> Rows)> Groups(StatsPage p)
    {
        float longest = p.Kills.Count == 0 ? 0f : p.Kills.Max(k => k.Metres);
        return
        [
            ("Kills", Rows(p.Kills).Select(r => (Name(r.Kind, false), Number(r.Count))).ToList()),
            ("Combat", [("Accuracy", Accuracy(p.Shots, p.Hits)), ("Headshots", Number(p.Headshots)), ("Shots fired", Number(p.Shots)), ("Hits", Number(p.Hits)),
                ("Damage dealt", Number(p.Damage)), ("Armor damage", Number(p.ArmorDamage)), ("Longest kill", longest > 0f ? Distance(longest) : "-")]),
            ("Body", [("Health", $"{Number(p.Health)} / {Number(p.MostHealth)}"), ("Health lost", Number(p.HealthLost)), ("Energy", Number(p.Energy)),
                ("Hydration", Number(p.Water)), ("Healed", Number(p.Healed)), ("Fractures", Number(p.Fractures)), ("Medicine used", Number(p.Medicines)), ("Food and drink", Number(p.Meals))]),
            ("Looting", [("Items found", Number(p.Items)), ("Bodies", Number(p.Bodies)), ("Containers", Number(p.Containers)), ("Safes", Number(p.Safes)), ("Cash found", Number(p.Cash))]),
            ("Raid", [("Time", Time(p.Seconds)), ("Distance", Distance(p.Walked)), ("Weight", p.Weight.ToString("0.0", CultureInfo.InvariantCulture) + " kg"), ("Experience", Number(p.Experience))]),
        ];
    }

    public static string Time(double seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

    public static string Number(double value) => Math.Round(value).ToString("#,0", CultureInfo.InvariantCulture);

    public static string Change(double value) => (Math.Round(value) >= 0 ? "+" : "-") + Number(Math.Abs(value));

    public static string Accuracy(int shots, int hits) => shots <= 0 ? "-" : $"{Math.Min(100, (int)Math.Round(100.0 * hits / shots))}%";

    public static string Distance(double metres) => metres < 1000 ? $"{Number(metres)} m" : (metres / 1000).ToString("0.0", CultureInfo.InvariantCulture) + " km";

    public static string Details(Kill kill)
    {
        var parts = new List<string>();
        if (kill.Weapon.Length > 0) parts.Add(kill.Weapon);
        if (kill.Metres > 0f) parts.Add($"{Math.Max(1, (int)Math.Round(kill.Metres))} m");
        if (kill.Head) parts.Add("headshot");
        return string.Join(", ", parts);
    }
}

/// <summary>A game counter seen from the start of the raid. The game may still clear it after the first look.</summary>
public sealed class SinceStart
{
    private double? _start;
    private double _last;

    public double Read(double now)
    {
        if (_start == null) _start = now;
        else if (now < _last) _start = 0;
        _last = now;
        return now - _start.Value;
    }
}
