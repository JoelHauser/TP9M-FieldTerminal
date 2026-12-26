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
public readonly record struct Valued(string Id, string Owner, double Price);

/// <summary>Everything on the stats page.</summary>
public sealed record StatsPage(double Value, double Gained, string BestName, double BestValue, IReadOnlyList<Kill> Kills,
    int Headshots, int Shots, int Hits, double Damage, double Walked);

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
