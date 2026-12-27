using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Bootstrap;
using FieldTerminal.Core;
using HarmonyLib;
using UnityEngine;

namespace FieldTerminal;

[BepInPlugin(Id, "Maximozev-FieldTerminal", "0.22.0")]
[BepInDependency(DynamicMapsId, BepInDependency.DependencyFlags.SoftDependency)]
public sealed partial class Plugin : BaseUnityPlugin
{
    public const string Id = "com.maximozev.fieldterminal";
    public const string DynamicMapsId = "com.mpstark.dynamicmaps";

    internal static new ManualLogSource Logger = null!;
    internal static Settings Settings = null!;
    internal static bool HasDynamicMaps;

    private void Awake()
    {
        Logger = base.Logger;
        Settings = new Settings(Config);
        Settings.KeepSaved();
        HasDynamicMaps = Chainloader.PluginInfos.ContainsKey(DynamicMapsId);
        var pda = gameObject.AddComponent<PdaController>();
        var harmony = new Harmony(Id);
        Undo(harmony, pda);
        harmony.PatchAll(typeof(Plugin).Assembly);
        HandRequests.Patch(harmony);
        PdaMouse.Patch(harmony);
        Logger.LogInfo($"Loaded. Dynamic Maps found: {HasDynamicMaps}");
    }
}
