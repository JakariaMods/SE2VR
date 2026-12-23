using Keen.Game2.Client.GameSystems.Interaction;
using Keen.Game2.Client.WorldObjects.CubeBlocks.Cockpit;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.Pilotable;
using Keen.VRage.Core.Model;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Threading;

namespace SE2VR.Client.GameSystems.Interaction;

/// <summary>
/// Use action for exiting a seat
/// </summary>
public class UseExitSeatAction(ModelDummy dummy, Entity entity, Entity interactor, UseActionDefinition definition) : UseAction(dummy, entity, interactor, definition)
{
    public override bool CanActivate
    {
        get => _canActivate && Entity.TryGet<SeatComponent>()?.Pilot == Interactor;
        protected set => _canActivate = value;
    }

    public override void InteractPrimaryStart()
    {
        Entity.FirstOrDefault<IPilotable>()?.TryUnpilotAsync().SkipWait();
    }
}
