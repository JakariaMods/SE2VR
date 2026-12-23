using Keen.Game2.Simulation;
using Keen.Game2.Simulation.WorldObjects.Shared.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.Physics.Character;
using Keen.VRage.Physics.Data;

namespace SE2VR.Simulation.WorldObjects.Characters;

/// <summary>
/// Component on the character that adjusts the transform based on how much <see cref="VRTrackingData.Body"/> changes
/// Runs on both server and client.
/// </summary>
public partial class VRBodySyncComponent : GameComponent
{
    [After(typeof(ThrustComponent.OnComputeThrust.OnApplyLinearImpulse))]
    [Before(typeof(Physics))]
    private class BodySyncUpdate : JobGroup;

    [BodySyncUpdate]
    [DoesNotHave(typeof(TransformDriven))]
    private void ApplySimulated(in VRTrackingData tracking, Optional<VRBodySyncData> applied, Writable<WorldTransform> wt, Writable<SoftTransform> swt)
    {
        if (TryGetDelta(tracking, applied, out var delta))
        {
            var target = new WorldTransform(wt.Value.Position, swt.Value.Value.Orientation) * delta;
            wt.WritableValue = target;
            swt.WritableValue.Value = target;
        }

        Data.Set(new VRBodySyncData { Body = tracking.Body });
    }

    [BodySyncUpdate]
    [MustHave(typeof(TransformDriven))]
    private void ApplyTransformDriven(in VRTrackingData tracking, Optional<VRBodySyncData> applied, Writable<WorldTransform> wt)
    {
        if (TryGetDelta(tracking, applied, out var delta))
            wt.WritableValue = wt.Value * delta;

        Data.Set(new VRBodySyncData { Body = tracking.Body });
    }

    [BodySyncUpdate]
    [DoesNotHave(typeof(TransformDriven))]
    [DoesNotHave(typeof(SoftTransform))]
    private void ApplyUnsimulated(in VRTrackingData tracking, Optional<VRBodySyncData> applied, Writable<WorldTransform> wt)
    {
        if (TryGetDelta(tracking, applied, out var delta))
            wt.WritableValue = wt.Value * delta;

        Data.Set(new VRBodySyncData { Body = tracking.Body });
    }

    private static bool TryGetDelta(in VRTrackingData tracking, Optional<VRBodySyncData> applied, out RelativeTransform delta)
    {
        if (!applied.HasValue || applied.Value.Body.Equals(tracking.Body))
        {
            delta = RelativeTransform.Identity;
            return false;
        }

        delta = RelativeTransform.Inverse(applied.Value.Body) * tracking.Body;
        return true;
    }
}

/// <summary>
/// Cache of the last <see cref="VRTrackingData.Body"/> that was applied
/// </summary>
public struct VRBodySyncData
{
    public RelativeTransform Body;
}
