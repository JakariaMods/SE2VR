using Keen.Game2.Client.GameSystems;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Reflection.DependencyInjections;
using SE2VR.Client.Configurations;
using SE2VR.Client.Core;
using SE2VR.Client.GameSystems;
using SE2VR.Client.Input;
using SE2VR.Simulation.WorldObjects.Characters;

namespace SE2VR.Client.WorldObjects.Character;

/// <summary>
/// Component on the character/spectator input handler that writes the VR tracking and hand inputs to the possessed entity.
/// See <see cref="VRTrackingReplicationComponent"/>.
/// </summary>
public partial class VRTrackingInputComponent : Component, IInSceneListener
{
    [Configuration]
    private readonly VRToolsConfiguration _tools;

    [Component]
    private readonly EntityAdapterComponent _adapter;

    [Component]
    private readonly VRHandsComponent _hands;

    [Component]
    private readonly VRPlaySpaceComponent _playSpace;

    [Service]
    private readonly OpenVRInputEngineComponent _input;

    void IInSceneListener.OnBeforeRemovedFromScene()
    {
        _adapter.ObservedEntity.Data.TryRemove<VRTrackingData>(); //Clear on unpossess. TODO Server should be doing this too
    }

    [VRUpdateSystem.TrackingDataUpdate]
    private void WriteTrackingData()
    {
        var left = _hands.LeftHandOverride ?? _playSpace.LeftHand;
        var right = _hands.RightHandOverride ?? _playSpace.RightHand;

        _adapter.ObservedEntity.Data.Set(new VRTrackingData
        {
            Head = _playSpace.Head ?? RelativeTransform.Identity,
            Body = _playSpace.Body,
            HeadTracked = _playSpace.Head.HasValue,

            LeftHand = left.HasValue ? left.Value * _tools.LeftControllerGrip : RelativeTransform.Identity,
            LeftTracked = left.HasValue,
            LeftGrab = left.HasValue && _input.LeftGrab && !_hands.TwoHanded,
            LeftFingers = _input.LeftFingers,

            RightHand = right.HasValue ? right.Value * _tools.RightControllerGrip : RelativeTransform.Identity,
            RightTracked = right.HasValue,
            RightGrab = right.HasValue && _input.RightGrab,
            RightFingers = _input.RightFingers,

            TwoHanded = _hands.TwoHanded
        });
    }
}
