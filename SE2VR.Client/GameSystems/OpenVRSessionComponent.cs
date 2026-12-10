using System.Reflection;
using Keen.Game2.Client.GameSystems.BlockPlacement;
using Keen.Game2.Client.GameSystems.CameraSystems;
using Keen.Game2.Client.GameSystems.CameraSystems.Helpers;
using Keen.Game2.Client.GameSystems.CameraSystems.Modes;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Client.WorldObjects.Spectators;
using Keen.Game2.Client.WorldObjects.Tools;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.Game2.Simulation.WorldObjects.Shared;
using Keen.VRage.Animation.Client;
using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.GameSystems.OWT;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Render.Options;
using SE2VR.Client.Core.Render;
using SE2VR.Client.Input;
using SE2VR.Simulation;

namespace SE2VR.Client.GameSystems;

/// <summary>
/// Component that is responsible for updating the <see cref="OpenVREngineComponent"/>
/// TODO #31 refactor more
/// </summary>
public partial class OpenVRSessionComponent : SessionComponent, IInSceneListener
{
    /// <summary>
    /// Update order of VR interaction/hands/tools/etc
    /// </summary>
    public partial class ToolUpdateSystem : JobSystem
    {
        /// <summary>
        /// Tick/reset recoil
        /// </summary>
        [During(typeof(RigUpdateSystem.InverseKinematicsPostRagdollWindow))]
        public class RecoilUpdate : JobGroup;

        /// <summary>
        /// Update positions of tools/hands/interaction origins
        /// </summary>
        [During(typeof(RigUpdateSystem.InverseKinematicsPostRagdollWindow))]
        public class InteractionUpdate : JobGroup;

        /// <summary>
        /// Write latest tracking data to the local player's character
        /// </summary>
        [During(typeof(RigUpdateSystem.InverseKinematicsPostRagdollWindow))]
        [After(typeof(OpenVRInputEngineComponent.OpenVRInput))]
        [After(typeof(InteractionUpdate))]
        [Before(typeof(OnDataReplication))]
        public class TrackingDataUpdate : JobGroup;

        /// <summary>
        /// Update skeleton
        /// </summary>
        [During(typeof(RigUpdateSystem.InverseKinematicsPostRagdollWindow))]
        [After(typeof(TrackingDataUpdate))]
        public class ArmsUpdate : JobGroup;

        /// <summary>
        /// Overwrites the transform of the held tool (after bone rigging has updated it)
        /// </summary>
        [After(typeof(BoneParentedPositionBaseComponent.TransformationUpdateJob))]
        [Before(typeof(TransformsFinalized))]
        [Before(typeof(RenderSubmissionBegin))]
        public class ToolTransformUpdate : JobGroup;
    }

    [Service]
    private readonly IOptions _options;

    [Service]
    private readonly ClientPlayersSessionComponent _players;

    [Service]
    private readonly VRRenderEngineComponent _render;

    private OpenVROptions _settings;

    private bool _originalAutoRotation;

    [Init]
    protected new void Init()
    {
        base.Init();

        _settings = _options.GetOrCreatePart<OpenVROptions>();

        //The player should rotate their hand to rotate the block preview
        _originalAutoRotation = _options.GetOrCreatePart<BlockPlacerOptions>().AutoRotation;
        Logging.Info($"Loaded into world with resolution of {_options.GetOrCreatePart<RenderDisplayOptionsPart>().Resolution}");
    }

    [Destructor]
    protected void Destroy()
    {
        _options.GetOrCreatePart<BlockPlacerOptions>().AutoRotation = _originalAutoRotation;
    }

    void IInSceneListener.OnBeforeRemovedFromScene()
    {
        //TODO #31
        _render.Camera = null;
        _render.Body = null;
    }

    [DoNotPause]
    [ToolUpdateSystem.InteractionUpdate]
    private void Tick()
    {
        if (_players.LocalPlayerController?.GetBottomControllable()?.Entity is not { } body || (body.TryGet<CharacterComponent>() == null && body.TryGet<SpectatorComponent>() == null))
            return;

        body.Data.TryRemove<LookOffsetData>();

        var camera = Session.GetEntitiesOfType<CameraComponent>().Single().Get<CameraComponent>();
        //TODO #31
        _render.Camera = camera;
        _render.Body = body;

        //TODO #31 track on character/spectator input handler itself
        if (body.TryGet<SeatableComponent>()?.CurrentSeat is { } seat) //Maybe offset by different seat types
        {
            //_standingHeight
            _settings.WorldOffset.Y = -1.25f; //TODO move to configuration
        }
        else
        {
            _settings.WorldOffset.Y = 0;
        }

        //TODO Maybe move to render comp
        var system = (CameraSystemComponent)_players.LocalPlayerController.CameraSystem;
        if (system.ActiveCameraController?.TryGet<FirstPersonCameraComponent>() is not null)
        {
            var activeCameraField = typeof(CameraSystemComponent).GetField("_activeCamera", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var activeCamera = activeCameraField.GetValue(system) as CameraControllerHelper;
            activeCamera?.ToggleNextCameraMode();
        }
    }
}
