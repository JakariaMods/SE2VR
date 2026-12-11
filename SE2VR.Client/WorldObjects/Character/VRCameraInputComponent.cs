using Keen.Game2.Client.GameSystems;
using Keen.Game2.Client.GameSystems.CameraSystems.Modes;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Simulation.WorldObjects.Movement;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Reflection.DependencyInjections;
using SE2VR.Client.GameSystems;

namespace SE2VR.Client.WorldObjects.Character;

/// <summary>
/// Component on the character/spectator input handler that forces third person mode
/// </summary>
public partial class VRCameraInputComponent : Component
{
    [Component]
    private readonly EntityAdapterComponent _adapter;

    [Service]
    private readonly ClientPlayersSessionComponent _players;

    [DoNotPause]
    [VRUpdateSystem.InteractionUpdate]
    private void Tick()
    {
        var body = _adapter.ObservedEntity;
        body.Data.TryRemove<LookOffsetData>();

        //Force third person
        var cameraSystem = _players.LocalPlayerController?.CameraSystem;
        if (cameraSystem?.ActiveCameraController?.TryGet<FirstPersonCameraComponent>() != null && cameraSystem.ActiveCameraModeIndex is { } modeIndex)
        {
            if (!cameraSystem.TrySetCameraModeForEntity(body, modeIndex + 1, default) && modeIndex != 0)
                cameraSystem.TrySetCameraModeForEntity(body, 0, default);
        }
    }
}
