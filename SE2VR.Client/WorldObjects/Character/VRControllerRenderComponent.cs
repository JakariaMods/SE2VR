using Keen.Game2.Client.GameSystems;
using Keen.Game2.Client.GameSystems.Render;
using Keen.VRage.Animation.Client;
using Keen.VRage.Core;
using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Builders;
using Keen.VRage.DCS.Components;
using Keen.VRage.Game.Client.Render;
using Keen.VRage.Game.Components.Models;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Reflection.DependencyInjections;
using SE2VR.Client.Configurations;
using SE2VR.Client.GameSystems;
using SE2VR.Simulation.WorldObjects.Characters;

namespace SE2VR.Client.WorldObjects.Character;

/// <summary>
/// <see cref="VRControllerRenderComponent"/>
/// </summary>
public partial class VRControllerRenderDefinition : Definition
{
    /// <summary>
    /// Model rendered at the tracked left controller
    /// TODO #45
    /// </summary>
    public ModelComponentDefinition LeftControllerModel { get; private set; }

    /// <summary>
    /// Model rendered at the tracked right controller
    /// TODO #45
    /// </summary>
    public ModelComponentDefinition RightControllerModel { get; private set; }

    /// <summary>
    /// Whether the controllers are rendered regardless of <see cref="OpenVROptions.ShowControllers"/>. 
    /// Used on spectator entities.
    /// </summary>
    public bool AlwaysVisible { get; private set; }
}

/// <summary>
/// Component on the character/spectator input handler that renders the VR controller models at the tracked hands.
/// </summary>
public partial class VRControllerRenderComponent : Component, IInSceneListener
{
    [During(typeof(RigUpdateSystem.InverseKinematicsPostRagdollWindow))]
    [After(typeof(OpenVRSessionComponent.ToolUpdateSystem.TrackingDataUpdate))]
    private class ControllersUpdateJob : JobGroup;

    [Definition]
    private readonly VRControllerRenderDefinition _definition;

    [Service]
    private readonly IEntitySpawner _spawner;

    [Service]
    private readonly IOptions _options;

    [Component]
    private readonly EntityAdapterComponent _adapter;

    [Configuration]
    private readonly VRToolsConfiguration _tools;

    private bool _enabled;

    private Entity? _rightController;
    private Entity? _leftController;

    void IInSceneListener.OnAddedToScene()
    {
        _enabled = _definition.AlwaysVisible || _options.GetOrCreatePart<OpenVROptions>().ShowControllers;

        if (!_enabled)
            return;

        //TODO #45 differentiate the model based on the controller type
        _rightController = CreateModelEntity(_definition.RightControllerModel);
        _leftController = CreateModelEntity(_definition.LeftControllerModel);
    }

    void IInSceneListener.OnBeforeRemovedFromScene()
    {
        CloseModelEntity(ref _rightController);
        CloseModelEntity(ref _leftController);
    }

    private Entity CreateModelEntity(ModelComponentDefinition model)
    {
        //Would be nice to expose PrefabDefinition instead of ModelComponentDefinition, but I'm lazy.
        //If we do that, we can introduce more complex animation/behavior for the controller model
        var eob = EntityBuilder.ForScene(Entity.Scene)
            .WithComponent((typeof(WorldTransformComponent), new WorldTransformComponentObjectBuilder()))
            .WithComponent((typeof(ModelComponent), model))
            .WithComponent(typeof(ModelRenderComponent))
            .WithComponent(typeof(RootEntityRenderComponent))
            .CompileObjectBuilder();

        return _spawner.SpawnEntity(eob);
    }

    private void CloseModelEntity(ref Entity? controller)
    {
        if (controller == null)
            return;

        this.GetSession().MarkEntityForClose(controller);
        controller = null;
    }

    [DoNotPause]
    [ControllersUpdateJob]
    private void Tick()
    {
        if (!_enabled || !_adapter.ObservedEntity.Data.TryGet(out VRTrackingData tracking))
            return;

        var wt = _adapter.ObservedEntity.Data.GetWorldTransform();

        if (tracking.LeftTracked)
            _leftController?.Data.SetWorldTransform(wt * (tracking.LeftHand * RelativeTransform.Inverse(_tools.LeftControllerGrip)));

        if (tracking.RightTracked)
            _rightController?.Data.SetWorldTransform(wt * (tracking.RightHand * RelativeTransform.Inverse(_tools.RightControllerGrip)));
    }
}
