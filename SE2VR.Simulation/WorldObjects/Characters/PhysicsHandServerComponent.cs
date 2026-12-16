using Keen.Game2.Client.UI.TerminalScreen.Inventory;
using Keen.Game2.Simulation;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.Replication;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.FloatingObjects;
using Keen.Game2.Simulation.WorldObjects.Shared;
using Keen.Game2.Simulation.WorldObjects.Shared.Movement;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.Core.Game.RuntimeSystems.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Multiplayer;
using Keen.VRage.Multiplayer.NetworkStories;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Data;
using Keen.VRage.Physics.Queries;

namespace SE2VR.Simulation.WorldObjects.Characters;

/// <summary>
/// Server component on the character that lets a VR player grab and move any physical object with the hands in <see cref="VRTrackingData"/>.
/// </summary>
[ServerOnly]
public partial class PhysicsHandServerComponent : GameComponent
{
    [After(typeof(ThrustComponent.OnComputeThrust))]
    [Before(typeof(Physics))]
    private class PhysicsHandsJob : JobGroup;

    [Component]
    private readonly SeatableComponent _seatable;

    [Service]
    private readonly IPhysics _physics;

    [Service]
    private readonly IGameServer _gameServer;

    [Service]
    private readonly IdentitiesSessionComponent _identities;

    [Configuration]
    private readonly PhysicsHandsConfiguration _config;

    [Configuration]
    private readonly ToolsConfiguration _tools;

    private (Entity Entity, RelativeTransform Offset)? _left;
    private (Entity Entity, RelativeTransform Offset)? _right;
    private VRTrackingData _previous;
    private bool _tracking;

    [DoesNotHave(typeof(DisabledTag))]
    [PhysicsHandsJob]
    private void UpdateHands(in VRTrackingData hands)
    {
        if (!_tracking)
        {
            _previous = hands;
            _tracking = true;
        }

        var tools = Entity.TryGet<ToolsComponent>();
        float toolMass = tools?.CurrentToolItem is { } tool ? (float)tool.MassPerUnit : 0;

        if (hands.LeftTracked)
        {
            float leftMass = hands.TwoHanded ? toolMass / 2 : 0;
            leftMass += _config.HandMass;
            UpdateHand(hands, ref _left, _right, hands.LeftHand, hands.LeftGrab, _previous.LeftGrab, leftMass);
        }

        if (hands.RightTracked)
        {
            float rightMass = hands.TwoHanded ? toolMass / 2 : toolMass;
            rightMass += _config.HandMass;
            bool rightGrab = hands.RightGrab && tools?.LocalTool == null;
            UpdateHand(hands, ref _right, _left, hands.RightHand, rightGrab, _previous.RightGrab, rightMass);
        }

        _previous = hands;
    }

    [PhysicsHandsJob]
    [OnRemoved(typeof(VRTrackingData))]
    private void OnHandsRemoved()
    {
        _left = null;
        _right = null;
        _previous = default;
        _tracking = false;
    }

    private void UpdateHand(in VRTrackingData hands, ref (Entity Entity, RelativeTransform Offset)? held, (Entity Entity, RelativeTransform Offset)? otherHeld, RelativeTransform handTransform, bool grab, bool wasGrabbing, float mass)
    {
        WorldTransform wt = Entity.Data.GetWorldTransform() * handTransform;
        if (held is { } current && (!grab || current.Entity == _seatable.CurrentSeat?.Parent || !Session.IsEntityInScene(current.Entity) || Vector3D.Distance(current.Entity.Data.GetWorldTransform().Position, (wt * current.Offset).Position) > _config.MaxGrabDistance))
        {
            held = null;

            if (otherHeld?.Entity != current.Entity && current.Entity.TryGet<FloatingObjectComponent>() != null && Session.IsEntityInScene(current.Entity) && IsTransformBehindHead(hands, handTransform))
            {
                _gameServer.PickupFloatingObject(current.Entity, Entity);

                if (_identities.TryGetClientFromEntity(Entity) is { } client)
                    OnPickup(Session, client).SkipWait();
            }
        }

        if (grab && !wasGrabbing && held == null)
            held = TryGrab(wt);

        if (held is { } grabbed)
            UpdateGrabbedObject(grabbed, wt, mass);
    }

    private void UpdateGrabbedObject((Entity Entity, RelativeTransform Offset) held, WorldTransform handTransform, float handMass)
    {
        var body = held.Entity.Data;
        if (!body.TryGet(out RigidBodyMassProperties mass) || !body.TryGet(out RigidBodyData velocity))
            return;

        var centerOfMass = new RelativeTransform(mass.CenterOfMass, Quaternion.Identity);
        var current = body.GetWorldTransform() * centerOfMass;
        var target = handTransform * held.Offset * centerOfMass;

        var characterVelocity = Entity.Data.TryGet(out RigidBodyData characterBody) ? characterBody.LinearVelocity : Vector3.Zero;

        var (linear, angular) = GetVelocityTo(current, target, characterVelocity);
        float strength = Math.Clamp(handMass * _config.GrabStrength / mass.Mass, 0, 1);

        body.Set(new RigidBodyData(Vector3.Lerp(velocity.LinearVelocity, linear, strength), Vector3.Lerp(velocity.AngularVelocity, angular, strength)));
    }

    private (Vector3 Linear, Vector3 Angular) GetVelocityTo(WorldTransform current, WorldTransform target, Vector3 characterVelocity)
    {
        var linear = Vector3.ClampToSphere((Vector3)(target.Position - current.Position) / _physics.StepDelta, _config.MaxLinearSpeed) + characterVelocity;
        var delta = Quaternion.Normalize(target.Orientation * Quaternion.Conjugate(current.Orientation));

        delta.GetAxisAngle(out var axis, out float angle);

        if (angle > MathF.PI)
            angle -= MathF.PI * 2;

        var angular = Vector3.ClampToSphere(axis * (angle / _physics.StepDelta), _config.MaxAngularSpeed);
        return (linear, angular);
    }

    /// <summary>
    /// Gets the closest grabbable object, null if none
    /// TODO do it on clientside so that we can highlight grabbale objects too
    /// </summary>
    private (Entity Entity, RelativeTransform Offset)? TryGrab(WorldTransform handTransform)
    {
        using var hits = new Buffer<NearestQueryHit>();
        using (var query = new PointQueryArgs(handTransform.Position, _config.GrabRadius))
            _physics.QueryPoint(hits, query, CollisionPreset.Bodies);

        Entity? closest = null;
        double closestDistance = double.MaxValue;
        foreach (var hit in hits)
        {
            if (hit.SeparatingDistance >= closestDistance)
                continue;

            if (Entity.TryGetFromDataEntity(new DEntityContext(Session.Scene, hit.Body)) is not { } entity)
                continue;

            if (entity == _seatable.CurrentSeat?.Parent || entity.TryGet<CharacterComponent>() != null || !entity.Data.Has<DynamicTag>() || !entity.Data.Has<RigidBodyMassProperties>())
                continue;

            closest = entity;
            closestDistance = hit.SeparatingDistance;
        }

        if (closest == null)
            return null;

        return (closest, (RelativeTransform)WorldTransform.GetRelativeTransform(closest.Data.GetWorldTransform(), handTransform));
    }

    private static async NetworkStory OnPickup(Session session, ClientId client)
    {
        await MoveTo.Client(client);
        session.Get<IInventoryEffects>().PickupItem();
    }

    private static bool IsTransformBehindHead(in VRTrackingData hands, RelativeTransform handTransform)
    {
        if (!hands.HeadTracked)
            return false;

        var facing = Vector3.Cross(Vector3.Up, hands.Head.Orientation.GetRight());
        return Vector3.Dot(facing, handTransform.Position - hands.Head.Position) < 0;
    }
}
