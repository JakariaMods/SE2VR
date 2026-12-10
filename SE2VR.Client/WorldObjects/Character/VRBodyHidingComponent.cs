using Keen.Game2.Client.GameSystems;
using Keen.Game2.Client.GameSystems.Render;
using Keen.Game2.Client.WorldObjects.Character;
using Keen.VRage.Animation.Client;
using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Reflection.DependencyInjections;
using SE2VR.Simulation;

namespace SE2VR.Client.WorldObjects.Character;

/// <summary>
/// Component on the character input handler that hides the body of the controlled character (except the hands)
/// </summary>
public partial class VRBodyHidingComponent : Component, IInSceneListener
{
    /// <summary>
    /// Preset that hides every body part except the gloves
    /// TODO move to configuration in content pipeline
    /// </summary>
    private static readonly Guid _hideBodyPresetId = new("92d3eaaf-4704-4915-bd02-13257b24ced4");

    /// <summary>
    /// Preset that hides every body part except the gloves and boots
    /// TODO move to configuration in content pipeline
    /// </summary>
    private static readonly Guid _hideBodyShowBootsPresetId = new("aa73f9ee-1ae0-4c4a-992c-20be087f95cd");

    [Service]
    private readonly IOptions _options;

    [Component]
    private readonly EntityAdapterComponent _adapter;

    private PresetIdTypeDefinition? _hideBodyPreset;

    [Init]
    protected void Init()
    {
        var hideBodyPresetId = _options.GetOrCreatePart<OpenVROptions>().ShowBoots ? _hideBodyShowBootsPresetId : _hideBodyPresetId;
        if (DefinitionManager.Instance.TryGetDefinition<PresetIdTypeDefinition>(hideBodyPresetId, out var hideBodyPreset))
            _hideBodyPreset = hideBodyPreset;
        else
            Logging.Error($"Body hiding preset {hideBodyPresetId} not found");
    }

    void IInSceneListener.OnBeforeRemovedFromScene()
    {
        if (_hideBodyPreset is null)
            return;

        foreach (var strategy in _adapter.ObservedEntity.All<CharacterRenderStrategyComponent>())
            strategy.UnhidePreset(_hideBodyPreset, this);
    }

    [DoNotPause]
    [RigUpdateSystem.InverseKinematicsPostRagdollWindow.Begin]
    private void Tick()
    {
        if (_hideBodyPreset is null)
            return;

        foreach (var strategy in _adapter.ObservedEntity.All<CharacterRenderStrategyComponent>())
            strategy.HidePreset(_hideBodyPreset, this);
    }
}
