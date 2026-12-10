using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Game.Systems;

namespace SE2VR.Simulation.Core;

/// <summary>
/// Component on simulation side for registering jobs of <see cref="SE2VR.Simulation"/>
/// </summary>
public partial class VREngineSimulationComponent : EngineComponent, ISessionConfigurator
{
    void ISessionConfigurator.ConfigureSession(SessionBuilder sessionBuilder)
    {
        sessionBuilder.SceneBuilder.AddJobsFromAssembly(typeof(VREngineSimulationComponent).Assembly);
        Logging.Info($"Registered jobs for {nameof(SE2VR)}.{nameof(Simulation)}");
    }
}
