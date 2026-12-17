using Keen.Game2.Client.WorldObjects.Tools;
using Keen.VRage.Animation.Client;
using Keen.VRage.Core.Game.GameSystems.OWT;
using Keen.VRage.Core.Systems;
using Keen.VRage.DCS.Annotations;
using SE2VR.Client.Input;

namespace SE2VR.Client.GameSystems;

/// <summary>
/// Update order of VR interaction/hands/tools/etc
/// </summary>
public partial class VRUpdateSystem : JobSystem
{
    /// <summary>
    /// Update HMD-Body sync
    /// </summary>
    [During(typeof(RigUpdateSystem.InverseKinematicsPostRagdollWindow))]
    
    public class PlaySpaceUpdate : JobGroup;

    /// <summary>
    /// Tick/reset recoil
    /// </summary>
    [During(typeof(RigUpdateSystem.InverseKinematicsPostRagdollWindow))]
    [After(typeof(PlaySpaceUpdate))]
    public class RecoilUpdate : JobGroup;

    /// <summary>
    /// Update positions of tools/hands/interaction origins
    /// </summary>
    [During(typeof(RigUpdateSystem.InverseKinematicsPostRagdollWindow))]
    [After(typeof(PlaySpaceUpdate))]
    public class InteractionUpdate : JobGroup;

    /// <summary>
    /// Write latest tracking data to the local player's character
    /// </summary>
    [During(typeof(RigUpdateSystem.InverseKinematicsPostRagdollWindow))]
    [After(typeof(OpenVRInputEngineComponent.OpenVRInput))]
    [After(typeof(InteractionUpdate))]
    [Before(typeof(OnDataReplication))]
    public class TrackingDataUpdate : JobGroup;

    /// <summary>
    /// Update skeleton posing/IK
    /// </summary>
    [After(typeof(RigUpdateSystem.InverseKinematicsPostRagdollWindow))]
    [Before(typeof(RigUpdateSystem.RigPoseChangesDeadline))]
    [After(typeof(TrackingDataUpdate))]
    public class SkeletonUpdate : JobGroup;

    /// <summary>
    /// Overwrites the transform of the held tool (after bone rigging has updated it)
    /// </summary>
    [After(typeof(BoneParentedPositionBaseComponent.TransformationUpdateJob))]
    [Before(typeof(TransformsFinalized))]
    [Before(typeof(RenderSubmissionBegin))]
    public class ToolTransformUpdate : JobGroup;
}
