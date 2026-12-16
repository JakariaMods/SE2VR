using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.Library.Reflection.DependencyInjections;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Colliders;

namespace SE2VR.Simulation.WorldObjects.Characters;

/// <summary>
/// Component on character for swapping the collider with a smaller one when possessed by a VR player
/// </summary>
public partial class VRColliderComponent : GameComponent
{
    [Configuration]
    private readonly VRCharacterConfiguration _config;

    [Service]
    private readonly IPhysics _physics;

    public IPhysicsCollider Standing { get; private set; } = null!;
    public IPhysicsCollider Crouching { get; private set; } = null!;
    public IPhysicsCollider StandUpCheck { get; private set; } = null!;

    [Init]
    protected void Init()
    {
        Standing = _config.Physics.AllocateStandingCollider(_physics);
        Crouching = _config.Physics.AllocateCrouchingCollider(_physics);
        StandUpCheck = _config.Physics.AllocateStandUpCollider(_physics, 0.05f);
    }

    [Destructor]
    protected void Destroy()
    {
        Standing.Dispose();
        Crouching.Dispose();
        StandUpCheck.Dispose();
    }

    [OnAdded(typeof(VRTrackingData))]
    [OnRemoved(typeof(VRTrackingData))]
    private void OnVRPossessionChanged()
    {
        Data.Set(new CharacterPhysicsEntityComponent.CharacterColliderChangeRequest());
    }
}
