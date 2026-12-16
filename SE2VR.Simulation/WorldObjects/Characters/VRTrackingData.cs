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
    /// <summary>
    /// Pose of the head relative to the body (vertical position and pitch). 
    /// When body-hmd sync is disabled, the head is relative to the play space instead
    /// </summary>
    public RelativeTransform Head;

    /// <summary>
    /// Pose of the body relative to the play space (horizontal position and yaw). 
    /// Only used when body-hmd sync is enabled
    /// </summary>
    public RelativeTransform Body;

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
