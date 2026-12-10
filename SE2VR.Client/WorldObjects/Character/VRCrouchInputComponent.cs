using Keen.Game2.Client.GameSystems;
using Keen.Game2.Client.WorldObjects.Character;
using Keen.Game2.Simulation;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Reflection.DependencyInjections;
using SE2VR.Simulation.WorldObjects.Characters;

namespace SE2VR.Client.WorldObjects.Character;

/// <summary>
/// Component on the character input handler for automatically making the player crouch when the tracked head height (<see cref="VRTrackingData.Head"/>) is beneath <see cref="OpenVROptions.CrouchHeight"/>
/// </summary>
public partial class VRCrouchInputComponent : Component
{
    [Before(typeof(FrameUpdateSystem.VRageInputJob))]
    private partial class VRCrouchDetection : JobGroup;

    [Service]
    private readonly IOptions _options;

    [Component]
    private readonly EntityAdapterComponent _adapter;

    private OpenVROptions _vrOptions;

    [Init]
    protected void Init()
    {
        _vrOptions = _options.GetOrCreatePart<OpenVROptions>();
    }

    [SparseUpdate(UpdateTime.UPDATE_STEPS_PER_SECOND)]
    [VRCrouchDetection]
    private void DetectCrouching()
    {
        //TODO instead of sparse update, have the client be in the different state for X amount of time until the input is pressed
        if (_vrOptions.CrouchHeight <= 0 || !_adapter.ObservedEntity.Data.TryGet(out VRTrackingData tracking) || !tracking.HeadTracked || _adapter.ObservedEntity.TryGet<CharacterMovementControlComponent>() is not { } character)
            return;

        if (tracking.Head.Position.Y < _vrOptions.CrouchHeight)
        {
            if (!character.Entity.IsCrouched())
                character.RequestCrouchToggle();
        }
        else
        {
            if (character.Entity.IsCrouched())
                character.RequestCrouchToggle();
        }
    }
}
