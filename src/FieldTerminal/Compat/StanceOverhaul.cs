using System.Linq.Expressions;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using EFT.Animations;
using HarmonyLib;

namespace FieldTerminal.Compat;

/// <summary>
/// Stance Overhaul holds a pistol in front of the chest with the muzzle up, which is where the PDA is in one-handed mode. As long as the
/// PDA is there, the gun goes to the place it has without that mod. Only its place: what a stance does to speed, stamina and
/// aiming stays, and the other mod's own springs move the gun there and back.
/// </summary>
internal static class StanceOverhaul
{
    public const string Id = "com.fontaine.spt-stance-overhaul";

    private static Action? _level;

    public static void Patch(Harmony harmony)
    {
        if (!Chainloader.PluginInfos.TryGetValue(Id, out PluginInfo? mod)) return;
        try
        {
            if (mod.Instance == null) return; // it did not start
            Assembly its = mod.Instance.GetType().Assembly;
            _level = Level(its);
            harmony.Patch(BaseOffset(its), postfix: new HarmonyMethod(typeof(StanceOverhaul), nameof(NoOffset)));
            harmony.Patch(AccessTools.Method(typeof(ProceduralWeaponAnimation), nameof(ProceduralWeaponAnimation.ZeroAdjustments)),
                postfix: new HarmonyMethod(typeof(StanceOverhaul), nameof(AfterStance)) { priority = Priority.Last });
            Plugin.Logger.LogInfo($"Stance Overhaul {mod.Metadata.Version} found: beside the PDA a pistol is held to the side");
        }
        catch (Exception e)
        {
            _level = null;
            Plugin.Logger.LogWarning($"Stance Overhaul has changed, so in one hand the pistol and the PDA can be in each other's way: {e.Message}");
        }
    }

    /// <summary>The offset every pistol has, whatever the stance.</summary>
    internal static MethodInfo BaseOffset(Assembly its) =>
        its.GetType("StanceOverhaul.SubSystem.Animator.WeaponOffsetAnimator", true)!.GetProperty("BaseWeaponOffsetPosition")?.GetMethod ?? throw new MissingMemberException("BaseWeaponOffsetPosition");

    /// <summary>Makes what lets all four of its springs go to rest. Patrol is left alone: it points the gun away from the PDA.</summary>
    internal static Action Level(Assembly its)
    {
        Type stances = its.GetType("StanceOverhaul.Enums.EStanceType", true)!;
        FieldInfo kept = its.GetType("StanceOverhaul.Plugin", true)!.GetField("StanceControllerInstance") ?? throw new MissingFieldException("StanceControllerInstance");
        ParameterExpression now = Expression.Variable(kept.FieldType);
        IEnumerable<Expression> rest = new[] { "StancePositionSpring", "StanceRotationSpring", "OffsetPositionSpring", "OffsetRotationSpring" }
            .Select(spring => Expression.Assign(Expression.Property(Expression.Property(now, spring), "Zero"), Expression.Default(typeof(UnityEngine.Vector3))));
        Expression isPatrol = Expression.Equal(Expression.Convert(Expression.Property(now, "CurrentStanceType"), typeof(int)), Expression.Constant(Convert.ToInt32(Enum.Parse(stances, "PatrolStance"))));
        Expression isReady = Expression.AndAlso(Expression.ReferenceNotEqual(now, Expression.Constant(null)), Expression.Property(now, "AwakeRan"));
        return Expression.Lambda<Action>(Expression.Block(new[] { now }, Expression.Assign(now, Expression.Field(null, kept)),
            Expression.IfThen(Expression.AndAlso(isReady, Expression.Not(isPatrol)), Expression.Block(rest)))).Compile();
    }

    private static void NoOffset(ref UnityEngine.Vector3 __result)
    {
        if (_level != null && PdaController.Instance is { IsBesideGun: true }) __result = default;
    }

    // Runs for everybody who holds a weapon, after Stance Overhaul has said where the player's is to go.
    private static void AfterStance(ProceduralWeaponAnimation __instance)
    {
        if (_level == null || PdaController.Instance is not { IsBesideGun: true } pda || !pda.IsOwn(__instance)) return;
        try { _level(); }
        catch (Exception e)
        {
            _level = null;
            Plugin.Logger.LogWarning($"The pistol could not be moved aside for the PDA: {e}");
        }
    }
}
