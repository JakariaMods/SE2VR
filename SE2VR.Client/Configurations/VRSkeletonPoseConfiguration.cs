using System.Collections.Immutable;
using Keen.VRage.Animation.Client.Resources;
using Keen.VRage.Core;
using Keen.VRage.Game.Components.Models;
using Keen.VRage.Library.Definitions;
using Keen.VRage.Library.Serialization;
using Keen.VRage.Library.Serialization.Validation;
using Keen.VRage.Library.Units;
using Keen.VRage.Library.Utils;

namespace SE2VR.Client.Configurations;

/// <summary>
/// Configuration for animating the body of VR players
/// </summary>
public partial class VRSkeletonPoseConfiguration : Configuration
{
    /// <summary>
    /// Bone the camera is attached to for positioning the head lights
    /// </summary>
    [ModelBone]
    public StringId CameraBone { get; private set; } = "HeadBoneParent";

    /// <summary>
    /// Bone of the head
    /// </summary>
    [ModelBone]
    public StringId HeadBone { get; private set; } = "Head1_M";

    /// <summary>
    /// Used with <see cref="RightEyeBone"/> to find the point between the eyes
    /// </summary>
    [ModelBone]
    public StringId LeftEyeBone { get; private set; } = "Eye_L";

    /// <summary>
    /// Used with <see cref="LeftEyeBone"/> to find the point between the eyes
    /// </summary>
    [ModelBone]
    public StringId RightEyeBone { get; private set; } = "Eye_R";

    /// <summary>
    /// Lowest bone of the spine
    /// </summary>
    [ModelBone]
    public StringId SpineBone { get; private set; } = "Spine1_M";

    /// <summary>
    /// Bone that moves the entire body
    /// </summary>
    [ModelBone]
    public StringId PelvisBone { get; private set; } = "Root_M";

    /// <summary>
    /// End of the left leg
    /// </summary>
    [ModelBone]
    public StringId LeftAnkleBone { get; private set; } = "Ankle_L";

    /// <summary>
    /// End of the right leg
    /// </summary>
    [ModelBone]
    public StringId RightAnkleBone { get; private set; } = "Ankle_R";

    /// <summary>
    /// Bones and offsets of the left hand
    /// </summary>
    public Hand LeftHand { get; private set; }

    /// <summary>
    /// Bones and offsets of the right hand
    /// </summary>
    public Hand RightHand { get; private set; }

    /// <summary>
    /// How much of the head's rotation is applied to the neck
    /// </summary>
    [Range<float>(0, 1)]
    public float NeckRotationRatio { get; private set; } = 0.4f;

    /// <summary>
    /// How much of the wrist roll is applied to the middle of the forearm
    /// </summary>
    [Range<float>(0, 1)]
    public float ForearmRotationRatio { get; private set; } = 0.75f;

    /// <summary>
    /// How far the shoulder can move before the arm stretches
    /// </summary>
    [Length]
    public float ShoulderRange { get; private set; } = 0.25f;

    /// <summary>
    /// How far the body moves back when looking down
    /// </summary>
    [Length]
    public float LookDownOffset { get; private set; } = 0.1f;

    /// <summary/>
    [Serialize]
    public partial struct Hand
    {
        /// <summary>
        /// Transform of the wrist bone relative to the tracked (raw) controller pose
        /// </summary>
        public RelativeTransformWithEulerHint WristOffset;

        /// <summary>
        /// Bone that is moved to the tracked controller
        /// </summary>
        [ModelBone]
        public StringId WristBone;

        /// <summary>
        /// Forearm twist bone that follows the wrist
        /// </summary>
        [ModelBone]
        public StringId ForearmBone;

        /// <summary>
        /// Fingers that are curled by the tracked finger curl. The index, middle and pinky fingers are required to determine the palm direction
        /// </summary>
        public ImmutableArray<FingerBones> Fingers;

        public SkeletonBone GetKnuckle(Skeleton skeleton, Finger finger)
        {
            foreach (var bones in Fingers)
            {
                if (bones.Finger == finger && bones.Joints.Length > 0)
                    return skeleton.GetBone(bones.Joints[0].Bone);
            }

            throw new Exception($"{finger} finger is not configured");
        }
    }

    /// <summary/>
    [Serialize]
    public partial struct FingerBones
    {
        public Finger Finger;

        /// <summary>
        /// Direction that the finger curls in
        /// </summary>
        [Angle]
        public float CurlDirection;

        /// <summary>
        /// Joints of the finger, ordered from the knuckle to the tip
        /// </summary>
        public ImmutableArray<FingerJoint> Joints;

        /// <summary>
        /// Bone at the tip of the finger, used for the direction of the last joint
        /// </summary>
        [ModelBone]
        public StringId TipBone;
    }

    /// <summary/>
    [Serialize]
    public partial struct FingerJoint
    {
        [ModelBone]
        public StringId Bone;

        /// <summary>
        /// Rotation of the joint when the finger is fully curled
        /// </summary>
        [Angle]
        public float CurlAngle;
    }

    /// <summary>
    /// Digits of a hand
    /// </summary>
    public enum Finger
    {
        Thumb = 0,
        Index = 1,
        Middle = 2,
        Ring = 3,
        Pinky = 4
    }
}
