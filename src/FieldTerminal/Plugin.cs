using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using FieldTerminal.Core;
using HarmonyLib;
using UnityEngine;

namespace FieldTerminal;

[BepInPlugin(Id, "Maximozev-FieldTerminal", "0.22.0")]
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
        Settings.KeepSaved();
        HasDynamicMaps = IL2CPPChainloader.Instance.Plugins.ContainsKey(DynamicMapsId);
        AddComponent<PdaController>();
        var harmony = new Harmony(Id);
        harmony.PatchAll(typeof(Plugin).Assembly);
        HandRequests.Patch(harmony);
        PdaMouse.Patch(harmony);
        Logger.LogInfo($"Loaded. Dynamic Maps found: {HasDynamicMaps}");
    }
}
