using Keen.Game2.Client.GameSystems;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Client.WorldObjects.Tools;
using Keen.Game2.Simulation.WorldObjects.Weapons;
using Keen.VRage.Core.Game.GameSystems.GameTimes;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Reflection.DependencyInjections;
using SE2VR.Client.Configurations;
using SE2VR.Client.GameSystems;
using SE2VR.Client.Patches;
using SE2VR.Simulation.WorldObjects.Characters;
using Valve.VR;

namespace SE2VR.Client.WorldObjects.Character;

/// <summary>
/// Component on the character input handler that rotates the hands when a gun is fired (instead of the body/camera in vanilla)
/// </summary>
public partial class VRRecoilComponent : Component, IInSceneListener
{
    [Configuration]
    private readonly VRRecoilConfiguration _config;

    [Service]
    private readonly HapticsSessionComponent _haptics;

    [Service]
    private readonly IGameTime _gameTime;

    [Service]
    private readonly ClientPlayersSessionComponent _players;

    [Component]
    private readonly EntityAdapterComponent _adapter;

    private Vector2 _pendingRecoil;
    private float _recoilSecondsRemaining;
    private Vector2 _currentRecoil;

    private GunToolControllableComponent? _currentGun;
    private bool _aimDownSightsApplied;

    void IInSceneListener.OnAddedToScene()
    {
        CharacterMovementControlComponentPatch.OnRecoil += OnRecoil;
    }

    void IInSceneListener.OnBeforeRemovedFromScene()
    {
        CharacterMovementControlComponentPatch.OnRecoil -= OnRecoil;
    }

    private void OnRecoil(Entity source, RecoilKick kick, RecoilPatternDefinition pattern)
    {
        if (source != _currentGun?.Entity)
            return;

        var angles = new Vector2(kick.PitchRadians, kick.YawRadians);
        _pendingRecoil += angles * _config.RecoilMultiplier;
        _recoilSecondsRemaining = pattern.KickApplySeconds;

        float amplitude = Math.Clamp(angles.Length() * pattern.ShakePowerPerRadian, 0f, 1f);

        if (_adapter.ObservedEntity.Data.TryGet(out VRTrackingData tracking) && tracking.TwoHanded)
        {
            amplitude /= 2;
            _haptics.Vibrate(ETrackedControllerRole.LeftHand, amplitude);
        }

        _haptics.Vibrate(ETrackedControllerRole.RightHand, amplitude);
    }

    [OpenVRSessionComponent.ToolUpdateSystem.RecoilUpdate]
    private void Update()
    {
        float deltaSeconds = (float)_gameTime.DeltaTime.TotalSeconds;

        if (_recoilSecondsRemaining > 0)
        {
            float progress = Math.Min(deltaSeconds / _recoilSecondsRemaining, 1f);
            _currentRecoil += _pendingRecoil * progress;
            _pendingRecoil -= _pendingRecoil * progress;
            _recoilSecondsRemaining -= deltaSeconds;
        }

        _currentRecoil *= MathF.Exp(-_config.RecoveryRate * deltaSeconds);
    }

    [OpenVRSessionComponent.ToolUpdateSystem.RecoilUpdate]
    private void UpdateGun()
    {
        //Component on gun input handler would be better TODO #31
        var gun = _players.LocalPlayerController.GetTopControllable<ToolControllableComponent>()?.Entity.TryGet<GunToolControllableComponent>();

        if (_currentGun != gun)
        {
            _currentGun = gun;
            _aimDownSightsApplied = false;
        }

        if (_currentGun == null)
            return;

        if (_adapter.ObservedEntity.Data.TryGet(out VRTrackingData tracking) && tracking.TwoHanded)
        {
            if (!_currentGun.IsAimingDownSights())
                _currentGun.RequestAimDownSights(true);

            _aimDownSightsApplied = true;
        }
        else if (_aimDownSightsApplied)
        {
            _currentGun.RequestAimDownSights(false);
            _aimDownSightsApplied = false;
        }
    }

    /// <summary>
    /// Rotation of the recoil, pitching up and yawing right relative to <paramref name="aim"/>
    /// </summary>
    public Quaternion GetRotation(Quaternion aim)
    {
        var yaw = Quaternion.CreateFromAxisAngle(aim.GetUp(), -_currentRecoil.Y);
        var pitch = Quaternion.CreateFromAxisAngle(aim.GetRight(), _currentRecoil.X);
        return yaw * pitch;
    }
}
