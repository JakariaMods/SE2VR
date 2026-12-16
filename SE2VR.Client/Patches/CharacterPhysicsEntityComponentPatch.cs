using System.Reflection;
using HarmonyLib;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.VRage.Physics.Colliders;
using Keen.VRage.Physics.Components;
using SE2VR.Simulation.WorldObjects.Characters;

namespace SE2VR.Client.Patches;

/// <summary>
/// Patch that swaps colliders of a character when possessed by a VR player
/// </summary>
[HarmonyPatch(typeof(CharacterPhysicsEntityComponent), "UpdateCharacterCollider")]
public static class CharacterPhysicsEntityComponentPatch
{
    private static readonly AccessTools.FieldRef<CharacterPhysicsEntityComponent, IPhysicsCollider?> _customCollider = AccessTools.FieldRefAccess<CharacterPhysicsEntityComponent, IPhysicsCollider?>("_customCollider");
    private static readonly AccessTools.FieldRef<CharacterPhysicsEntityComponent, bool> _useEmptyCollider = AccessTools.FieldRefAccess<CharacterPhysicsEntityComponent, bool>("_setEmptyCollider");
    private static readonly Action<RigidBodyComponent, IPhysicsCollider> _setCollider = AccessTools.MethodDelegate<Action<RigidBodyComponent, IPhysicsCollider>>(AccessTools.Method(typeof(RigidBodyComponent), "SetCollider"));
    private static readonly Action<CharacterPhysicsEntityComponent, IPhysicsCollider> _setColliderProperty = AccessTools.MethodDelegate<Action<CharacterPhysicsEntityComponent, IPhysicsCollider>>(AccessTools.PropertySetter(typeof(CharacterPhysicsEntityComponent), nameof(CharacterPhysicsEntityComponent.Collider)));

    public static bool Prefix(CharacterPhysicsEntityComponent __instance)
    {
        if (GetVRColliders(__instance) is not { } vr || _useEmptyCollider(__instance) || _customCollider(__instance) != null)
            return true; //Don't overwrite vanilla empty/custom collider

        var collider = __instance.Data.Has<CharacterCrouchTag>() ? vr.Crouching : vr.Standing;
        _setColliderProperty(__instance, collider);
        _setCollider(__instance, collider);
        return false;
    }

    internal static VRColliderComponent? GetVRColliders(CharacterPhysicsEntityComponent physics)
    {
        return physics.Data.Has<VRTrackingData>() ? physics.Entity.TryGet<VRColliderComponent>() : null;
    }
}

/// <summary>
/// Patch that checks whether a VR player can stand up using <see cref="VRColliderComponent.StandUpCheck"/>
/// </summary>
[HarmonyPatch]
public static class CharacterPhysicsEntityComponentStandUpPatch
{
    public static MethodBase TargetMethod() => AccessTools.PropertyGetter(typeof(CharacterPhysicsEntityComponent), "StandUpCheckCollider");

    public static void Postfix(CharacterPhysicsEntityComponent __instance, ref IPhysicsCollider __result)
    {
        if (CharacterPhysicsEntityComponentPatch.GetVRColliders(__instance) is { } vr)
            __result = vr.StandUpCheck;
    }
}
