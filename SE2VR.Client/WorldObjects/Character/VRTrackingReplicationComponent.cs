using Keen.Game2.Simulation.Replication;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Multiplayer.Sessions;
using SE2VR.Simulation.WorldObjects.Characters;

namespace SE2VR.Client.WorldObjects.Character;

/// <summary>
/// Component on the character entity that syncs <see cref="VRTrackingData"/> to the server
/// </summary>
public partial class VRTrackingReplicationComponent : GameComponent
{
    [OnDataReplication.ClientToServer]
    [DoesNotHave(typeof(NoAutoSync))]
    [OnAdded(typeof(VRTrackingData))]
    [OnChanged(typeof(VRTrackingData))]
    private static void SyncHandData(Entity entity, in VRTrackingData hands, IDataReplication replication)
    {
        replication.Override(entity, hands);
    }

    [OnDataReplication.ClientToServer]
    [DoesNotHave(typeof(NoAutoSync))]
    [OnRemoved(typeof(VRTrackingData))]
    private static void RemoveHandData(Entity entity, IDataReplication replication)
    {
        replication.Remove<VRTrackingData>(entity);
    }
}
