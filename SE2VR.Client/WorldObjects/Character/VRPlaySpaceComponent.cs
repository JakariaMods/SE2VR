using Keen.Game2.Client.GameSystems;
using Keen.Game2.Simulation.WorldObjects.Shared;
using Keen.VRage.Core;
using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Reflection.DependencyInjections;
using SE2VR.Client.Core;
using SE2VR.Client.Core.Render;
using SE2VR.Client.GameSystems;
using SE2VR.Simulation.WorldObjects.Characters;

namespace SE2VR.Client.WorldObjects.Character;

/// <summary>
/// Component on the character/spectator input handler that moves the playspace relative to the possessed entity
/// </summary>
public partial class VRPlaySpaceComponent : Component, IInSceneListener
{
    [Component]
    private readonly EntityAdapterComponent _adapter;

    [Service]
    private readonly OpenVREngineComponent _vr;

    [Service]
    private readonly VRRenderEngineComponent _render;

    [Service]
    private readonly IOptions _options;

    [Configuration]
    private readonly VRCharacterConfiguration _character;

    private OpenVROptions _vrOptions;

    /// <summary>
    /// Pose of the body relative to the play space
    /// </summary>
    public RelativeTransform Body { get; private set; } = RelativeTransform.Identity;

    /// <summary>
    /// Head pose relative to the body
    /// </summary>
    public RelativeTransform? Head { get; private set; }

    /// <summary>
    /// Left hand pose relative to the body
    /// </summary>
    public RelativeTransform? LeftHand { get; private set; }

    /// <summary>
    /// Right hand pose relative to the body
    /// </summary>
    public RelativeTransform? RightHand { get; private set; }

    [Init]
    protected void Init()
    {
        _vrOptions = _options.GetOrCreatePart<OpenVROptions>();
    }

    void IInSceneListener.OnBeforeRemovedFromScene()
    {
        _render.CameraOffset = RelativeTransform.Identity;
    }

    [DoNotPause]
    [VRUpdateSystem.PlaySpaceUpdate]
    private void Update()
    {
        var body = _adapter.ObservedEntity;
        bool seated = body.TryGet<SeatableComponent>()?.CurrentSeat != null;

        if (body.TryGet<VRBodySyncComponent>() == null)
        {
            Body = RelativeTransform.Identity;
        }
        else if (!seated && _vrOptions.BodySync && _vr.Head is { } head)
        {
            var facing = Vector3.Cross(Vector3.Up, head.Orientation.GetRight());
            var yaw = Quaternion.CreateFromAxisAngle(Vector3.Up, MathF.Atan2(-facing.X, -facing.Z));
            Body = new RelativeTransform(new Vector3(head.Position.X, 0, head.Position.Z) + Vector3.Transform(_character.BodyOffset, yaw), yaw);
        }

        var playSpace = new RelativeTransform(_vrOptions.WorldOffset) * RelativeTransform.Inverse(body.Data.TryGet(out VRBodySyncData applied) ? applied.Body : Body);

        Head = _vr.Head is { } headPose ? playSpace * headPose : null;
        LeftHand = _vr.LeftHand is { } leftPose ? playSpace * leftPose : null;
        RightHand = _vr.RightHand is { } rightPose ? playSpace * rightPose : null;
        _render.CameraOffset = _vrOptions.CameraMode ? Head ?? RelativeTransform.Identity : playSpace;
    }
}
