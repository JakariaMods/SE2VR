using Keen.Game2.Client.GameSystems;
using Keen.Game2.Client.GameSystems.BlockPlacement.BlockPlacer;
using Keen.Game2.Client.GameSystems.PlayerControl;
using Keen.Game2.Client.WorldObjects.Tools;
using Keen.VRage.Core;
using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Render;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Builders;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Components.Models;
using Keen.VRage.Library.Diagnostics;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Reflection.DependencyInjections;
using SE2VR.Client.Configurations;
using SE2VR.Client.Core;
using SE2VR.Client.GameSystems;
using SE2VR.Client.Input;
using SE2VR.Client.Patches;
using SE2VR.Simulation.WorldObjects.Characters;

namespace SE2VR.Client.WorldObjects.Character;

/// <summary>
/// Component on the input handler of the possessed character/spectator that positions the held tool and the interaction origin from the tracked hands
/// </summary>
public partial class VRHandsComponent : Component, IInSceneListener
{
    [Component]
    private readonly EntityAdapterComponent _adapter;

    [Component(WeakDependency = true)]
    private readonly VRRecoilComponent? _recoil;

    [Service]
    private readonly IDebugDraw _debugDraw;

    [Service]
    private readonly IOptions _options;

    [Service]
    private readonly ClientPlayersSessionComponent _players;

    [Configuration]
    private readonly VRToolsConfiguration _tools;

    [Configuration]
    private readonly PhysicsHandsConfiguration _physicsHands;

    /// <summary>
    /// Child of the possessed entity placed at the interaction origin
    /// </summary>
    public Entity? InteractorEntity { get; private set; }

    private Entity? _heldTool;
    private RelativeTransform _heldToolTransform;

    /// <summary>
    /// The left hand is supporting the tool held by the right hand
    /// </summary>
    public bool TwoHanded { get; private set; }

    /// <summary>
    /// Controller pose the left hand is snapped to while <see cref="TwoHanded"/>
    /// </summary>
    public RelativeTransform? LeftHandOverride { get; private set; }

    /// <summary>
    /// Controller pose the right hand is snapped to while <see cref="TwoHanded"/>
    /// </summary>
    public RelativeTransform? RightHandOverride { get; private set; }

    private bool _leftGrabHeld;
    private Vector3 _leftGrabPoint;

    [Component]
    private readonly VRPlaySpaceComponent _playSpace;

    [Service]
    private readonly OpenVRInputEngineComponent _input;

    private OpenVROptions _settings;

    [Init]
    protected void Init()
    {
        _settings = _options.GetOrCreatePart<OpenVROptions>();
    }

    void IInSceneListener.OnAddedToScene()
    {
        var eob = EntityBuilder.ForScene(Entity.Scene)
            .WithName("ToolOrigin")
            .WithComponent((typeof(ChildTransformComponent), new ChildTransformComponentObjectBuilder()))
            .WithComponent((typeof(HierarchyComponent), new HierarchyComponentObjectBuilder(), [nameof(HierarchyComponent), "ToolOrigin"]))
            .CompileObjectBuilder();

        InteractorEntity = _adapter.ObservedEntity.Get<HierarchyComponent>().AddChild(eob);
    }

    void IInSceneListener.OnBeforeRemovedFromScene()
    {
        Assert.NotNull(InteractorEntity);
        _adapter.ObservedEntity.Get<HierarchyComponent>().RemoveChild(InteractorEntity);
        InteractorEntity = null;

        _heldTool = null;
        ClearOrigin();
    }

    [DoNotPause]
    [VRUpdateSystem.InteractionUpdate]
    private void Tick()
    {
        UpdateInteraction(_adapter.ObservedEntity.Data.GetWorldTransform(), _playSpace.RightHand, _playSpace.Head);
    }

    [DoNotPause]
    [VRUpdateSystem.ToolTransformUpdate]
    private void UpdateToolTransform()
    {
        _heldTool?.Data.Set(_heldToolTransform);
    }

    private void UpdateInteraction(WorldTransform wt, RelativeTransform? rightHand, RelativeTransform? head)
    {
        var tool = _players.LocalPlayerController.GetTopControllable<ToolControllableComponent>();

        bool wasTwoHanded = TwoHanded && tool?.Entity == _heldTool;
        TwoHanded = false;
        _heldTool = null;
        LeftHandOverride = null;
        RightHandOverride = null;

        bool leftGrab = _input.LeftGrab;
        bool leftGrabPressed = leftGrab && !_leftGrabHeld;
        _leftGrabHeld = leftGrab;

        if (InteractorEntity == null || (!rightHand.HasValue && !head.HasValue))
        {
            ClearOrigin();
            return;
        }

        RelativeTransform interactionRt;

        if (rightHand is { } right)
        {
            interactionRt = right * _tools.ControllerAim;

            if (tool != null && tool.Entity.TryGet<ModelComponent>() is { } model)
            {
                var toolRt = (RelativeTransform)WorldTransform.GetRelativeTransform(tool.Data.GetWorldTransform(), wt);

                if (model.TryGetDummy(_tools.HandDummy) is { } hand)
                {
                    toolRt = right * _tools.RightControllerGrip * RelativeTransform.Inverse(hand.Transform);

                    var pivot = (toolRt * hand.Transform).Position;
                    RelativeTransform leftGrip = _tools.LeftControllerGrip;
                    (RelativeTransform Transform, bool Fixed, RelativeTransform Controller)? leftSupport = null;

                    if (leftGrab && _playSpace.LeftHand is { } left && (model.TryGetDummy(_tools.SecondaryGripDummy) ?? model.TryGetDummy(_tools.FixedSecondaryGripDummy)) is { } support)
                    {
                        var supportPosition = (toolRt * support.Transform).Position;
                        var leftGripPosition = (left * leftGrip).Position;
                        bool grabbed = leftGrabPressed && Vector3.Distance(leftGripPosition, supportPosition) <= _physicsHands.GrabRadius;

                        if (grabbed)
                            _leftGrabPoint = RelativeTransform.TransformInv(leftGripPosition, toolRt);

                        if (wasTwoHanded || grabbed)
                        {
                            var grabPosition = RelativeTransform.Transform(_leftGrabPoint, toolRt);
                            var swing = Quaternion.CreateFromTwoVectors(grabPosition - pivot, leftGripPosition - pivot);

                            if (!MathHelper.IsValid(swing))
                                swing = Quaternion.Identity;

                            float aimRatio = Math.Min(Vector3.Distance(pivot, supportPosition) / _tools.MinTwoHandedAimDistance, 1);
                            swing = Quaternion.Slerp(Quaternion.Identity, swing, aimRatio);

                            toolRt = new RelativeTransform(pivot + swing * (toolRt.Position - pivot), swing * toolRt.Orientation);

                            TwoHanded = true;
                            leftSupport = (support.Transform, support.Type == _tools.FixedSecondaryGripDummy, left);
                        }
                    }

                    var aim = (model.TryGetDummy(_tools.BarrelDummy) is { } aimBarrel ? toolRt * aimBarrel.Transform : toolRt).Orientation;
                    var recoil = _recoil?.GetRotation(aim) ?? Quaternion.Identity;
                    toolRt = new RelativeTransform(pivot, recoil) * new RelativeTransform(-pivot) * toolRt;

                    //Repeat positioning to include recoil in left hand when two-anded
                    if (leftSupport is { } supportGrip)
                    {
                        var supportRt = toolRt * supportGrip.Transform;
                        var gripOrientation = supportGrip.Fixed ? supportRt.Orientation : GetSecondaryGripOrientation(supportRt.Orientation, (supportGrip.Controller * leftGrip).Orientation);
                        LeftHandOverride = new RelativeTransform(supportRt.Position, gripOrientation) * RelativeTransform.Inverse(leftGrip);
                    }

                    RightHandOverride = toolRt * hand.Transform * RelativeTransform.Inverse(_tools.RightControllerGrip);

                    _heldTool = tool.Entity;
                    _heldToolTransform = toolRt;
                }

                if (model.TryGetDummy(_tools.BarrelDummy) is { } barrel)
                    interactionRt = toolRt * barrel.Transform;
            }
            else if (_settings.PalmBuilding && _players.LocalPlayerController.GetTopControllable<BlockPlacerEntityComponent>() != null)
            {
                interactionRt = right * _tools.ControllerPalm;
            }
        }
        else
        {
            interactionRt = head!.Value;
        }

        WorldTransform interactionTransform = wt * interactionRt;
        InteractorEntity.Data.Set(interactionTransform);
        _debugDraw.DebugDraw.AddLine(interactionTransform.Position, interactionTransform.Position + (interactionTransform.Orientation.GetForward() * 100), ColorSRGB.White);

        CharacterApproximateToolOriginProviderComponent_WorldTransform_Patch.Origin = interactionTransform;
        CharacterDummyToolOriginProviderComponent_WorldTransform_Patch.Origin = interactionTransform;
        PlayerOriginProviderComponent_GetWorldTransform_Patch.Origin = interactionTransform;
        PlayerOriginProviderComponent_GetWorldTransform_Patch.Owner = _adapter.ObservedEntity.DEntity;
        GunToolComponent_GetProjectileTransform_Patch.Transform = interactionRt;
        GunToolComponent_GetProjectileVisualsTransform_Patch.Transform = interactionRt;
    }

    private static void ClearOrigin()
    {
        CharacterApproximateToolOriginProviderComponent_WorldTransform_Patch.Origin = null;
        CharacterDummyToolOriginProviderComponent_WorldTransform_Patch.Origin = null;
        PlayerOriginProviderComponent_GetWorldTransform_Patch.Origin = null;
        GunToolComponent_GetProjectileTransform_Patch.Transform = null;
        GunToolComponent_GetProjectileVisualsTransform_Patch.Transform = null;
    }

    private static Quaternion GetSecondaryGripOrientation(Quaternion support, Quaternion hand)
    {
        var handleAxis = support.GetUp();
        if (Vector3.Dot(hand.GetUp(), handleAxis) < 0)
            handleAxis = -handleAxis;

        var forward = Vector3.ProjectOnPlane(hand.GetForward(), handleAxis);
        if (forward.LengthSquared().IsZero())
            forward = Vector3.ProjectOnPlane(support.GetForward(), handleAxis);

        var orientation = Quaternion.CreateFromForwardUp(Vector3.Normalize(forward), handleAxis);
        return MathHelper.IsValid(orientation) ? orientation : support;
    }
}
