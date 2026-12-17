using Keen.Game2.Client.GameSystems;
using Keen.Game2.Client.GameSystems.Render;
using Keen.Game2.Client.WorldObjects.Character;
using Keen.VRage.Animation.Client;
using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Collections.Readers;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Reflection.DependencyInjections;
using SE2VR.Simulation;

namespace SE2VR.Client.WorldObjects.Character;

/// <summary>
/// <see cref="VRBodyHidingComponent"/>
/// </summary>
public partial class VRBodyHidingDefinition : Definition
{
    /// <summary>
    /// Defines which body parts to hide for a given <see cref="BodyMode"/>
    /// </summary>
    public DictionaryReader<BodyMode, PresetIdTypeDefinition> HiddenPresets { get; private set; } = new Dictionary<BodyMode, PresetIdTypeDefinition>();
}

/// <summary>
/// Component on the character input handler that hides parts of the controlled character depending on the <see cref="BodyMode"/>
/// </summary>
public partial class VRBodyHidingComponent : Component, IInSceneListener
{
    [Service]
    private readonly IOptions _options;

    [Component]
    private readonly EntityAdapterComponent _adapter;

    [Definition]
    private readonly VRBodyHidingDefinition _definition;

    private PresetIdTypeDefinition? _hideBodyPreset;

    [Init]
    protected void Init()
    {
        var bodyMode = _options.GetOrCreatePart<OpenVROptions>().BodyMode;
        if (_definition.HiddenPresets.TryGetValue(bodyMode, out var hideBodyPreset))
            _hideBodyPreset = hideBodyPreset;
        else
            Logging.Error($"No body hiding preset for {bodyMode} on {_definition.DebugName}");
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
