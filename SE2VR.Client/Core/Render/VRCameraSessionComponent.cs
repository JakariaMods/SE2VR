using Keen.Game2.Client.GameSystems.CameraSystems;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Client.WorldObjects.Spectators;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.Shared;
using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Reflection.DependencyInjections;

namespace SE2VR.Client.Core.Render;

/// <summary>
/// Client session component that tracks which body to attach the camera to for <see cref="VRRenderEngineComponent"/>
/// </summary>
public partial class VRCameraSessionComponent : SessionComponent, IInSceneListener
{
    [Service]
    private readonly ClientPlayersSessionComponent _players;

    [Service]
    private readonly VRRenderEngineComponent _render;

    [Service]
    private readonly IOptions _options;

    private OpenVROptions _vrOptions;

    private PlayerControllerComponent? _localPlayerController;

    [Init]
    protected new void Init()
    {
        base.Init();

        _vrOptions = _options.GetOrCreatePart<OpenVROptions>();
    }

    void IInSceneListener.OnAddedToScene()
    {
        OnLocalPlayerChanged();
    }

    void IInSceneListener.OnBeforeRemovedFromScene()
    {
        _localPlayerController = null;
        _render.Camera = null;
        _render.Body = null;
    }

    [ClientPlayersSessionComponent.LocalPlayerChangedSignal]
    private void OnLocalPlayerChanged()
    {
        if (_localPlayerController != null)
            PlayerControllerComponent.PossessionStackChangedSignal.Unsubscribe(_localPlayerController.Entity, OnPossessionStackChanged);

        _localPlayerController = _players.LocalPlayerController;

        if (_localPlayerController != null)
            PlayerControllerComponent.PossessionStackChangedSignal.Subscribe(_localPlayerController.Entity, OnPossessionStackChanged);

        _render.Camera = _localPlayerController?.CameraSystem.RenderCameraEntity.Get<CameraComponent>();

        UpdateBody();
    }

    private void OnPossessionStackChanged(Entity _)
    {
        UpdateBody();
    }

    private void UpdateBody()
    {
        if (_localPlayerController?.GetBottomControllable()?.Entity is { } body && (body.TryGet<CharacterComponent>() != null || body.TryGet<SpectatorComponent>() != null))
            _render.Body = body;
        else
            _render.Body = null;

        if (_render.Body?.TryGet<SeatableComponent>()?.CurrentSeat != null) //Maybe offset by different seat types
        {
            //_standingHeight
            _vrOptions.WorldOffset.Y = -1.25f; //TODO move to configuration
        }
        else
        {
            _vrOptions.WorldOffset.Y = 0;
        }
    }
}
