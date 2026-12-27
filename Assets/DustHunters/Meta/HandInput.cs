using DustHunters.Runtime;
using UnityEngine;

namespace DustHunters.Meta
{
    public sealed class HandInput
    {
        const float PinchPress = 0.85f;
        const float PinchRelease = 0.55f;
        static readonly Vector3 ControllerTip = new Vector3(0f, -0.012f, 0.045f);

        readonly OVRCameraRig _rig;
        readonly bool[] _pinching = new bool[XrPlatform.HandCount];
        OVRPlugin.HandState _state;

        public HandInput(OVRCameraRig rig) => _rig = rig;

        public static OVRInput.Controller ControllerOf(int hand) => hand == 0 ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;

        public bool TryGetController(int hand, out Pose world)
        {
            var controller = ControllerOf(hand);
            world = default;
            if (!OVRInput.IsControllerConnected(controller) || !OVRInput.GetControllerPositionValid(controller)) return false;
            var tracking = _rig.trackingSpace;
            world = new Pose(tracking.TransformPoint(OVRInput.GetLocalControllerPosition(controller)),
                tracking.rotation * OVRInput.GetLocalControllerRotation(controller));
            return true;
        }

        public PointerState Read(int hand)
        {
            if (TryGetController(hand, out var pose))
                return new PointerState
                {
                    Active = true,
                    Pressed = OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, ControllerOf(hand)) > 0.6f || OVRInput.Get(OVRInput.Button.One, ControllerOf(hand)),
                    Ray = new Ray(pose.position, pose.rotation * Vector3.forward),
                    Tip = pose.TransformPoint(ControllerTip),
                    Grip = pose
                };
            return ReadHand(hand);
        }

        PointerState ReadHand(int hand)
        {
            var tracked = OVRPlugin.GetHandState(OVRPlugin.Step.Render, hand == 0 ? OVRPlugin.Hand.HandLeft : OVRPlugin.Hand.HandRight, ref _state);
            const OVRPlugin.HandStatus required = OVRPlugin.HandStatus.HandTracked | OVRPlugin.HandStatus.InputStateValid;
            if (!tracked || (_state.Status & required) != required || (_state.Status & OVRPlugin.HandStatus.SystemGestureInProgress) != 0)
            {
                _pinching[hand] = false;
                return default;
            }
            var strength = _state.PinchStrength[(int)OVRPlugin.HandFinger.Index];
            _pinching[hand] = strength > (_pinching[hand] ? PinchRelease : PinchPress);
            var root = World(_state.RootPose.ToOVRPose());
            var aim = World(_state.PointerPose.ToOVRPose());
            return new PointerState
            {
                Active = true,
                IsHand = true,
                Pressed = _pinching[hand],
                Ray = new Ray(aim.position, aim.rotation * Vector3.forward),
                Tip = IndexTip(root, aim),
                Grip = root
            };
        }

        Vector3 IndexTip(Pose root, Pose aim)
        {
            const int tip = (int)OVRPlugin.BoneId.XRHand_IndexTip;
            if (OVRRuntimeSettings.Instance.HandSkeletonVersion != OVRHandSkeletonVersion.OpenXR || _state.BonePositions == null || _state.BonePositions.Length <= tip)
                return aim.position;
            return _rig.trackingSpace.TransformPoint(_state.BonePositions[tip].FromFlippedZVector3f());
        }

        Pose World(OVRPose pose) => new Pose(_rig.trackingSpace.TransformPoint(pose.position), _rig.trackingSpace.rotation * pose.orientation);
    }
}
