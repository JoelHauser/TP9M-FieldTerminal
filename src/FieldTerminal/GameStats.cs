using Comfort.Common;
using EFT;
using EFT.Counters;
using EFT.HandBook;
using EFT.InventoryLogic;
using EFT.UI;
using FieldTerminal.Core;
using UnityEngine;

namespace FieldTerminal;

/// <summary>
/// Collects the numbers of this raid from the game: what the player carries is worth, and what the game itself counts.
/// Items are priced a few per frame, once at the start of the raid and then only while the page is shown.
/// </summary>
internal sealed class GameStats(Player player)
{
    private const double MostMilliseconds = 0.4;

    private readonly SinceStart _headshots = new(), _shots = new(), _hits = new(), _damage = new();
    private readonly Dictionary<string, double> _prices = [];
    private readonly System.Diagnostics.Stopwatch _watch = new();
    private readonly List<Kill> _kills = [];
    private readonly List<Valued> _valued = [];
    private Il2CppSystem.Collections.Generic.List<Item>? _items;
    private int _next, _victims, _oldVictims = -1;
    private float _nextCount, _nextItems;
    private bool _reportedError;
    private double? _startValue;
    private double _value, _bestValue, _walked;
    private string _best = "";
    private Vector3? _lastPlace;

    public StatsPage Page { get; private set; } = new(0, 0, "", 0, [], 0, 0, 0, 0, 0);

    /// <param name="shown">The page is in view, so the worth of the items is kept up to date.</param>
    public void Step(bool shown)
    {
        try
        {
            Walk();
            if (shown || _startValue == null) CountItems();
            if (Time.time < _nextCount) return;
            _nextCount = Time.time + 1f;
            Count();
        }
        catch (Exception e)
        {
            _nextCount = _nextItems = Time.time + 5f;
            _items = null;
            if (!_reportedError) Plugin.Logger.LogWarning($"Raid statistics could not be read: {e}");
            _reportedError = true;
        }
    }

    private void Walk()
    {
        Vector3 place = player.Position;
        if (_lastPlace is { } last)
        {
            float step = new Vector2(place.x - last.x, place.z - last.z).magnitude;
            if (step < 2f) _walked += step; // more than that in one frame is being moved, not walking
        }
        _lastPlace = place;
    }

    private void Count()
    {
        ProfileStats stats = player.Profile.EftStats;
        CountersCollection counters = stats.SessionCounters;
        int headshots = (int)_headshots.Read(counters.Get(PredefinedCounters.HeadShots)), shots = (int)_shots.Read(counters.Get(PredefinedCounters.AmmoUsed)),
            hits = (int)_hits.Read(counters.Get(PredefinedCounters.HitCount));
        double damage = _damage.Read(counters.Get(PredefinedCounters.CauseBodyDamage));

        // The list can still hold the last raid at the very start, until the game clears it.
        var victims = stats.Victims;
        int count = victims?.Count ?? 0;
        if (_oldVictims < 0) _oldVictims = _victims = count;
        if (count < _victims) { _oldVictims = _victims = 0; _kills.Clear(); }
        for (; _victims < count; _victims++) _kills.Add(Read(victims![_victims]));

        Page = new StatsPage(_value, _value - (_startValue ?? _value), _best, _bestValue, _kills.ToArray(), headshots, shots, hits, damage, _walked);
    }

    private static Kill Read(VictimStats v)
    {
        KillKind kind = RaidStats.Kind(v.Side.ToString(), v.Role.ToString(), WildSpawnTypeExtension.IsBoss(v.Role), WildSpawnTypeExtension.IsFollower(v.Role));
        // Only players and bosses have a name that means something.
        string name = kind is KillKind.Pmc or KillKind.Boss ? TaskPage.Plain(Text(v.Name)) : "", weapon = Text(v.Weapon);
        if (weapon.Length > 24 && !weapon.Contains(' ')) weapon = ""; // still an id: the game has no name for it
        Plugin.Logger.LogInfo($"Kill: {kind}, role {v.Role}, side {v.Side}, {weapon}, {v.Distance:F0} m, {v.BodyPart}");
        return new Kill(kind, name, TaskPage.Plain(weapon), v.Distance, v.BodyPart == EBodyPart.Head);
    }

    private static string Text(string? key) => string.IsNullOrEmpty(key) ? "" : LocalizationExtensions.Localized(key, EStringCase.None) ?? key;

    private void CountItems()
    {
        if (_items == null)
        {
            if (Time.time < _nextItems) return;
            Handbook? book = Book();
            if (book == null) { _nextItems = Time.time + 2f; return; }
            _items = new Il2CppSystem.Collections.Generic.List<Item>();
            player.Inventory.GetPlayerItemsNonAlloc(_items, EPlayerItems.Equipment);
            _valued.Clear();
            _next = 0;
        }
        _watch.Restart();
        while (_next < _items.Count)
        {
            Item item = _items[_next++];
            if (item != null && Price(item) is > 0 and var price) _valued.Add(new Valued(item.Id, Owner(item), price * Math.Max(1, item.StackObjectsCount)));
            if (_watch.Elapsed.TotalMilliseconds > MostMilliseconds) return;
        }

        (_value, string best, _bestValue) = RaidStats.Worth(_valued);
        _best = "";
        for (int i = 0; i < _items.Count && best.Length > 0; i++)
            if (_items[i]?.Id == best) { _best = TaskPage.Plain(Text(_items[i].Name)); break; }
        if (_startValue == null)
        {
            _startValue = _value;
            Plugin.Logger.LogInfo($"Carried at the start: {_items.Count} items, worth {_value:F0}, most valuable {_best} {_bestValue:F0}");
        }
        _items = null;
        _nextItems = Time.time + 2f;
        _nextCount = 0f;
    }

    private static Handbook? Book() => Singleton<Handbook>.Instance ?? ItemUiContext.Instance?.Handbook;

    private double Price(Item item)
    {
        string id = item.StringTemplateId;
        if (_prices.TryGetValue(id, out double price)) return price;
        try { price = Book()!.GetBasePrice(item.TemplateId); }
        catch (Exception) { price = 0; } // pockets and the like are not in the handbook
        return _prices[id] = price;
    }

    /// <summary>What an attachment, a plate or a cartridge belongs to. Things lying in a bag or rig belong to themselves.</summary>
    private static string Owner(Item item)
    {
        for (int depth = 0; depth < 12; depth++)
        {
            ItemAddress? place = item.Parent;
            if (place == null || place.TryCast<GridItemAddress>() != null) break;
            Item? parent = place.Container?.ParentItem;
            if (parent == null || parent.TryCast<InventoryEquipment>() != null) break;
            // Special slots and the like sit in the pockets, which are not worth anything themselves.
            if (parent.Parent?.Container?.ID == "Pockets") break;
            item = parent;
        }
        return item.Id;
    }
}
