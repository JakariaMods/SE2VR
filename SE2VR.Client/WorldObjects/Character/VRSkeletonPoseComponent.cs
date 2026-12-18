using Keen.Game2.Client.WorldObjects.Character;
using Keen.Game2.Simulation.WorldObjects.Shared;
using Keen.VRage.Animation.Client.Animator;
using Keen.VRage.Animation.Client.Data;
using Keen.VRage.Animation.Client.IK;
using Keen.VRage.Core;
using Keen.VRage.Core.EngineComponents;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Annotations;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Diagnostics;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Reflection.DependencyInjections;
using SE2VR.Client.Configurations;
using SE2VR.Client.GameSystems;
using SE2VR.Simulation.WorldObjects.Characters;
using static SE2VR.Client.Configurations.VRSkeletonPoseConfiguration;

namespace SE2VR.Client.WorldObjects.Character;

/// <summary>
/// Component on the character that animates the character based on the current <see cref="VRTrackingData"/>
/// </summary>
public partial class VRSkeletonPoseComponent : GameComponent
{
    [Configuration]
    private readonly VRSkeletonPoseConfiguration _config;

    [Configuration]
    private readonly VRToolsConfiguration _tools;

    [Configuration]
    private readonly VRCharacterConfiguration _character;

    [Service]
    private readonly IOptions _options;

    [Component(CharacterFirstPersonFixedCameraAnimatorStrategyComponent.THIRD_PERSON_ANIMATOR_TAG)]
    private readonly IRiggedAnimator _animator;

    [Component]
    private readonly SeatableComponent _seatable;

    private PoseContainer _defaultPose;
    private RelativeTransform _eyeToHead;
    private float _armLength;
    private float _legLength;
    private Vector3 _bodyForwardWorld = Vector3.Forward;

    private int _camera;
    private int _head;
    private int _neck;
    private int _spine;
    private int _pelvis;
    private int _leftAnkle;
    private int _rightAnkle;
    private (int ShoulderBlade, int Shoulder, int Elbow, int Wrist, int Forearm) _leftArm;
    private (int ShoulderBlade, int Shoulder, int Elbow, int Wrist, int Forearm) _rightArm;
    private (int Bone, Finger Finger, Vector3 Axis, float CurlAngle)[] _leftFingerJoints;
    private (int Bone, Finger Finger, Vector3 Axis, float CurlAngle)[] _rightFingerJoints;

    [Init]
    protected void Init()
    {
        var skeleton = _animator.Skeleton;
        _defaultPose = new PoseContainer(skeleton);

        _camera = skeleton.GetBone(_config.CameraBone).Index;
        _head = skeleton.GetBone(_config.HeadBone).Index;
        _neck = _defaultPose.GetParentIndex(_head);
        _spine = skeleton.GetBone(_config.SpineBone).Index;
        _pelvis = skeleton.GetBone(_config.PelvisBone).Index;
        _leftAnkle = skeleton.GetBone(_config.LeftAnkleBone).Index;
        _rightAnkle = skeleton.GetBone(_config.RightAnkleBone).Index;
        _leftArm = GetArmBones(_config.LeftHand);
        _rightArm = GetArmBones(_config.RightHand);

        //Rescale arms
        float armMultiplier = _options.GetOrCreatePart<OpenVROptions>().ArmLengthMultiplier;
        ScaleBone(_leftArm.Elbow, armMultiplier);
        ScaleBone(_leftArm.Forearm, armMultiplier);
        ScaleBone(_leftArm.Wrist, armMultiplier);
        ScaleBone(_rightArm.Elbow, armMultiplier);
        ScaleBone(_rightArm.Forearm, armMultiplier);
        ScaleBone(_rightArm.Wrist, armMultiplier);

        _armLength = _defaultPose.GetRelative(_leftArm.Wrist).Position.Length() + _defaultPose.GetRelative(_leftArm.Elbow).Position.Length();
        _legLength = _defaultPose.GetRelative(_leftAnkle).Position.Length() + _defaultPose.GetRelative(_defaultPose.GetParentIndex(_leftAnkle)).Position.Length();

        Assert.False(_armLength == 0);
        Assert.False(_legLength == 0);

        var eyeOffset = (_defaultPose.GetRelative(skeleton.GetBone(_config.LeftEyeBone).Index).Position + _defaultPose.GetRelative(skeleton.GetBone(_config.RightEyeBone).Index).Position) / 2;
        RelativeTransform defaultHead = _defaultPose.GetAbsolute(_head);
        _eyeToHead = new RelativeTransform(-(defaultHead.Orientation * eyeOffset), defaultHead.Orientation);

        _leftFingerJoints = CreateFingerJoints(_config.LeftHand, sign: 1);
        _rightFingerJoints = CreateFingerJoints(_config.RightHand, sign: -1);

        (int ShoulderBlade, int Shoulder, int Elbow, int Wrist, int Forearm) GetArmBones(Hand hand)
        {
            int wrist = skeleton.GetBone(hand.WristBone).Index;
            int forearm = skeleton.GetBone(hand.ForearmBone).Index;
            int elbow = _defaultPose.GetParentIndex(wrist);
            int shoulder = _defaultPose.GetParentIndex(elbow);
            int shoulderBlade = _defaultPose.GetParentIndex(shoulder);
            return (shoulderBlade, shoulder, elbow, wrist, forearm);
        }

        void ScaleBone(int bone, float multiplier)
        {
            var transform = _defaultPose.GetRelative(bone);
            transform.Position *= multiplier;
            _defaultPose.SetRelative(bone, transform);
        }

        // Derive the curl axis of every finger joint from the default/rest pose
        (int Bone, Finger Finger, Vector3 Axis, float CurlAngle)[] CreateFingerJoints
        (
            Hand hand,
            int sign
        )
        {
            var wrist = skeleton.GetBone(hand.WristBone);

            var index = hand.GetKnuckle(skeleton, Finger.Index);
            var middle = hand.GetKnuckle(skeleton, Finger.Middle);
            var pinky = hand.GetKnuckle(skeleton, Finger.Pinky);

            var forward = Vector3.Normalize(_defaultPose.GetAbsolute(middle.Index).Translation - _defaultPose.GetAbsolute(wrist.Index).Translation);
            var across = Vector3.Normalize(_defaultPose.GetAbsolute(index.Index).Translation - _defaultPose.GetAbsolute(pinky.Index).Translation);
            var palm = Vector3.Normalize(Vector3.Cross(forward, across)) * sign;

            var joints = new List<(int Bone, Finger Finger, Vector3 Axis, float CurlAngle)>();
            foreach (var finger in hand.Fingers)
            {
                var bend = (palm * MathF.Cos(finger.CurlDirection)) - (across * MathF.Sin(finger.CurlDirection));

                for (int joint = 0; joint < finger.Joints.Length; joint++)
                {
                    var bone = skeleton.GetBone(finger.Joints[joint].Bone);
                    var next = skeleton.GetBone(joint + 1 < finger.Joints.Length ? finger.Joints[joint + 1].Bone : finger.TipBone);
                    var direction = Vector3.Normalize(_defaultPose.GetAbsolute(next.Index).Translation - _defaultPose.GetAbsolute(bone.Index).Translation);

                    var axis = Vector3.Normalize(Vector3.Cross(direction, bend));
                    var parentOrientation = Quaternion.CreateFromRotationMatrix(_defaultPose.GetAbsolute(bone.Parent));
                    joints.Add((bone.Index, finger.Finger, Quaternion.Conjugate(parentOrientation) * axis, finger.Joints[joint].CurlAngle));
                }
            }

            return joints.ToArray();
        }
    }

    [DoNotPause]
    [VRUpdateSystem.SkeletonUpdate]
    private void Tick(in VRTrackingData tracking, in WorldTransform wt)
    {
        var pose = _animator.GetPose();

        using (pose.EnterSpanReadRelative(out _)) { } //Force update of relative poses

        if (tracking.HeadTracked)
        {
            PoseBody(pose, tracking.Head, wt);
        }

        if (tracking.LeftTracked)
        {
            var controller = tracking.LeftHand * RelativeTransform.Inverse(_tools.LeftControllerGrip);
            PoseArm(pose, _leftArm, Vector3.Left, controller * _config.LeftHand.WristOffset);
            PoseFingers(pose, _leftFingerJoints, tracking.LeftFingers);
        }

        if (tracking.RightTracked)
        {
            var controller = tracking.RightHand * RelativeTransform.Inverse(_tools.RightControllerGrip);
            PoseArm(pose, _rightArm, Vector3.Right, controller * _config.RightHand.WristOffset);
            PoseFingers(pose, _rightFingerJoints, tracking.RightFingers);
        }

        pose.Pipeline.MarkChanged(PoseStage.PostRagdollIK);
    }

    private void PoseBody(PoseContainer.PoseReference pose, in RelativeTransform head, in WorldTransform wt)
    {
        var headTransform = head * _eyeToHead; //Head is ground truth

        var bodyForwardLocal = Vector3.Forward;
        if (_seatable.CurrentSeat == null)
        {
            var headForwardLocal = Vector3.Cross(Vector3.Up, head.Orientation.GetRight());
            bodyForwardLocal = Vector3.Normalize(Vector3.ProjectOnPlane(WorldTransform.TransformDirectionInv(_bodyForwardWorld, wt), Vector3.Up));

            if (!MathHelper.IsValid(bodyForwardLocal))
                bodyForwardLocal = headForwardLocal;

            var headDeviationLocal = Quaternion.CreateFromTwoVectors(bodyForwardLocal, headForwardLocal);
            headDeviationLocal.GetAxisAngle(out _, out float deviation);

            if (deviation > _character.MaxBodyDeviation)
            {
                float deviationRatio = _character.MaxBodyDeviation / deviation;
                bodyForwardLocal = Quaternion.Slerp(Quaternion.Identity, headDeviationLocal, 1 - deviationRatio) * bodyForwardLocal;
            }
        }

        _bodyForwardWorld = WorldTransform.TransformDirection(bodyForwardLocal, wt);
        var bodyTurnLocal = Quaternion.CreateFromTwoVectors(Vector3.Forward, bodyForwardLocal);

        pose.SetRelative(_neck, _defaultPose.GetRelative(_neck));

        RelativeTransform pelvis = pose.GetAbsolute(_pelvis);
        pelvis.Orientation = bodyTurnLocal * pelvis.Orientation;
        SetAbsolute(pose, _pelvis, pelvis);
        var bentNeck = headTransform.Orientation * Quaternion.Conjugate(_defaultPose.GetRelative(_head).Orientation);
        RelativeTransform straightNeck = pose.GetAbsolute(_neck);
        var neckOrientation = Quaternion.Normalize(Quaternion.Slerp(straightNeck.Orientation, bentNeck, _config.NeckRotationRatio));
        var neckTransform = new RelativeTransform(headTransform.Position - (neckOrientation * _defaultPose.GetRelative(_head).Position), neckOrientation);

        var bodyTarget = neckTransform.Position + GetLookDownOffset(head.Orientation);
        if (_seatable.CurrentSeat != null)
        {
            //Lean forward/back from the spine root
            RelativeTransform spine = pose.GetAbsolute(_spine);
            spine.Orientation = Quaternion.CreateFromTwoVectors(pose.GetAbsolute(_neck).Translation - spine.Position, bodyTarget - spine.Position) * spine.Orientation;
            SetAbsolute(pose, _spine, spine);
        }

        var bodyOffset = bodyTarget - pose.GetAbsolute(_neck).Translation;
        var footOffset = new Vector3(bodyOffset.X, 0, bodyOffset.Z);
        RelativeTransform leftAnkle = pose.GetAbsolute(_leftAnkle);
        RelativeTransform rightAnkle = pose.GetAbsolute(_rightAnkle);
        leftAnkle.Position += footOffset;
        rightAnkle.Position += footOffset;

        pelvis = pose.GetAbsolute(_pelvis);
        pelvis.Position += bodyOffset;

        SetAbsolute(pose, _pelvis, pelvis); //Order matters
        SetAbsolute(pose, _neck, neckTransform);
        SetAbsolute(pose, _head, headTransform);

        PoseLeg(pose, _leftAnkle, leftAnkle);
        PoseLeg(pose, _rightAnkle, rightAnkle);

        pose.SetAbsolute(_camera, head);
    }

    private void PoseLeg(PoseContainer.PoseReference pose, int ankle, in RelativeTransform target)
    {
        RelativeTransform defaultAnkle = _defaultPose.GetAbsolute(ankle);
        PoseLimb(pose, ankle, _legLength, target, bend: target.Orientation * Quaternion.Conjugate(defaultAnkle.Orientation) * Vector3.Forward);
    }

    private void PoseArm(PoseContainer.PoseReference pose, (int ShoulderBlade, int Shoulder, int Elbow, int Wrist, int Forearm) arm, Vector3 outward, in RelativeTransform wrist)
    {
        pose.SetRelative(arm.ShoulderBlade, _defaultPose.GetRelative(arm.ShoulderBlade));
        pose.SetRelative(arm.Shoulder, _defaultPose.GetRelative(arm.Shoulder));

        var shoulderToWrist = wrist.Position - pose.GetAbsolute(arm.Shoulder).Translation;
        RelativeTransform shoulderBladeTransform = pose.GetAbsolute(arm.ShoulderBlade);
        var outOfReach = shoulderToWrist - Vector3.ClampToSphere(shoulderToWrist, _armLength);
        shoulderBladeTransform.Position += Vector3.ClampToSphere(outOfReach, _config.ShoulderRange);
        SetAbsolute(pose, arm.ShoulderBlade, shoulderBladeTransform);

        PoseLimb(pose, arm.Wrist, _armLength, wrist, bend: Vector3.Down + outward);

        // Roll the forearm (partially) with the wrist
        RelativeTransform elbow = pose.GetAbsolute(arm.Elbow);
        var defaultWrist = _defaultPose.GetRelative(arm.Wrist);
        var straightElbow = wrist.Orientation * Quaternion.Conjugate(defaultWrist.Orientation);
        var rolledElbow = Quaternion.CreateFromTwoVectors(straightElbow * defaultWrist.Position, wrist.Position - elbow.Position) * straightElbow;
        elbow.Orientation = Quaternion.Normalize(Quaternion.Slerp(elbow.Orientation, rolledElbow, _config.ForearmRotationRatio));
        SetAbsolute(pose, arm.Forearm, elbow * _defaultPose.GetRelative(arm.Forearm));
    }

    /// <summary>
    /// Moves the end of an arm or leg to the target with IK
    /// </summary>
    private void PoseLimb(PoseContainer.PoseReference pose, int endBone, float limbLength, in RelativeTransform target, Vector3 bend)
    {
        int middle = _defaultPose.GetParentIndex(endBone);
        int root = _defaultPose.GetParentIndex(middle);
        pose.SetRelative(root, _defaultPose.GetRelative(root));

        var direction = target.Position - pose.GetAbsolute(root).Translation;
        float stretch = Math.Max(1, direction.Length() / limbLength);
        var middlePose = _defaultPose.GetRelative(middle);
        var endPose = _defaultPose.GetRelative(endBone);
        middlePose.Position *= stretch;
        endPose.Position *= stretch;
        pose.SetRelative(middle, middlePose);
        pose.SetRelative(endBone, endPose);

        var pole = Vector3.Normalize(Vector3.Cross(bend, direction));
        InverseKinematicsHelper.SolveTwoBonesIkPositionInPoseAndApply(pose, root, middle, endBone, target.Position, pole);
        SetAbsolute(pose, endBone, target);
    }

    private void SetAbsolute(PoseContainer.PoseReference pose, int bone, in RelativeTransform transform)
    {
        pose.SetRelative(bone, RelativeTransform.GetRelativeTransform(transform, pose.GetAbsolute(_defaultPose.GetParentIndex(bone))));
    }

    private Vector3 GetLookDownOffset(Quaternion head)
    {
        var backward = Vector3.Normalize(Vector3.Cross(head.GetRight(), Vector3.Up));
        float lookDownRatio = Math.Max(0, Vector3.Dot(head.GetForward(), Vector3.Down));
        return backward * (lookDownRatio * _config.LookDownOffset);
    }

    private void PoseFingers
    (
        PoseContainer.PoseReference pose,
        (int Bone, Finger Finger, Vector3 Axis, float CurlAngle)[] joints,
        VRFingerCurls curls
    )
    {
        if (!curls.Tracked)
            return;

        foreach (var joint in joints)
        {
            float fingerCurl = joint.Finger switch
            {
                Finger.Thumb => curls.Thumb,
                Finger.Index => curls.Index,
                Finger.Middle => curls.Middle,
                Finger.Ring => curls.Ring,
                _ => curls.Pinky
            };

            var curl = Quaternion.CreateFromAxisAngle(joint.Axis, Math.Clamp(fingerCurl, 0, 1) * joint.CurlAngle);
            var defaultBone = _defaultPose.GetRelative(joint.Bone);
            pose.SetRelative(joint.Bone, new RelativeTransform(defaultBone.Position, curl * defaultBone.Orientation));
        }
    }
}
