using Keen.VRage.Core;
using Keen.VRage.Library.Serialization;
using Keen.VRage.Multiplayer.Annotations;

namespace SE2VR.Simulation.WorldObjects.Characters;

/// <summary>
/// Data that is used to sync VR transforms to server
/// </summary>
[SyncFromClients]
[Serialize]
[ReplicateWithBundle]
public partial struct VRTrackingData
{
    public RelativeTransform Head;
    public bool HeadTracked;

    public RelativeTransform LeftHand;
    public bool LeftTracked;
    public bool LeftGrab;
    public VRFingerCurls LeftFingers;

    public RelativeTransform RightHand;
    public bool RightTracked;
    public bool RightGrab;
    public VRFingerCurls RightFingers;

    public bool TwoHanded;
}
