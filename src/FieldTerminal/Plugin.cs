using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using UnityEngine;

namespace FieldTerminal;

[BepInPlugin(Id, "TP-9M Field Terminal (PDA)", "0.9.1")]
[BepInDependency(DynamicMapsId, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BasePlugin
{
    public const string Id = "com.maximozev.fieldterminal";
    public const string DynamicMapsId = "com.mpstark.dynamicmaps";

    internal static ManualLogSource Logger = null!;
    internal static Settings Settings = null!;
    internal static bool HasDynamicMaps;

    public override void Load()
    {
        Logger = Log;
        Settings = new Settings(Config);
        HasDynamicMaps = IL2CPPChainloader.Instance.Plugins.ContainsKey(DynamicMapsId);
        AddComponent<PdaController>();
        var harmony = new Harmony(Id);
        harmony.PatchAll(typeof(Plugin).Assembly);
        HandRequests.Patch(harmony);
        Logger.LogInfo($"Loaded. Dynamic Maps found: {HasDynamicMaps}");
    }
}

internal sealed class Settings(ConfigFile c)
{
    // A letter, so it works on small keyboards without an F row and on any layout.
    public readonly ConfigEntry<KeyCode> Key = c.Bind("Keys", "PDA key", KeyCode.J, "Take the PDA out or put it away.");
    public readonly ConfigEntry<KeyCode> HandsModifier = c.Bind("Keys", "Hands modifier", KeyCode.LeftControl,
        "Hold this and press the PDA key to switch between two hands and one hand with a handgun.");
    public readonly ConfigEntry<KeyCode> TabModifier = c.Bind("Keys", "Tab modifier", KeyCode.LeftAlt,
        "Hold this and press the PDA key to switch between the map and the tasks. Needs both hands on the PDA.");
    public readonly ConfigEntry<bool> InvertScroll = c.Bind("Keys", "Invert scroll", false,
        "With both hands on the PDA the mouse wheel zooms the map and scrolls the tasks. This turns the direction around.");
    public readonly ConfigEntry<KeyCode> Up = c.Bind("Keys", "Previous task", KeyCode.UpArrow, "Needs both hands on the PDA.");
    public readonly ConfigEntry<KeyCode> Down = c.Bind("Keys", "Next task", KeyCode.DownArrow, "Needs both hands on the PDA.");
    public readonly ConfigEntry<KeyCode> Left = c.Bind("Keys", "Show map", KeyCode.LeftArrow, "Needs both hands on the PDA.");
    public readonly ConfigEntry<KeyCode> Right = c.Bind("Keys", "Show tasks", KeyCode.RightArrow, "Needs both hands on the PDA.");
    public readonly ConfigEntry<KeyCode> Select = c.Bind("Keys", "Unfold task", KeyCode.Return, "Shows or hides the description and progress of the picked task.");
    public readonly ConfigEntry<float> Brightness = c.Bind("Screen", "PDA screen brightness", 1f,
        new ConfigDescription("Takes effect the next time the PDA is taken out.", new AcceptableValueRange<float>(0.4f, 3f)));
    public readonly ConfigEntry<float> Volume = c.Bind("Sound", "PDA volume", 1f,
        new ConfigDescription("Volume of the PDA and pouch sounds. 0 is off.", new AcceptableValueRange<float>(0f, 1f)));
}
