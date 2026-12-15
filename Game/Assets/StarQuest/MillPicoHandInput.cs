#if UNITY_ANDROID && ENABLE_PICO_XR_SDK
using ByteDance.PICO.XR;
using UnityEngine;
using UnityEngine.XR;

namespace StarQuest
{
    internal partial struct MillPlayerInput
    {
        private struct Pinch
        {
            private bool ready;
            public bool Held { get; private set; }

            public bool Update(bool tracked, bool pinching, out bool released)
            {
                released = tracked && Held && !pinching;
                if (!tracked)
                    ready = false;
                else if (!pinching)
                    ready = true;
                bool pressed = tracked && ready && pinching && !Held;
                Held = tracked && ready && pinching;
                return pressed;
            }
        }

        private static Pinch rightIndex, leftIndex, leftMiddle;
        private static HandJointLocations leftJoints, rightJoints;
        private static Vector3 leftAdjustmentStart;
        private static bool loggedHands, loggedGaze, eyeStarted;
        private static float nextEyeStart;
        private static EyeTrackingData eyeData;

        private static MillPlayerInput ReadPicoHands()
        {
            var input = new MillPlayerInput { IsXr = true, UsesHands = true };
            if (!Application.isFocused)
            {
                rightIndex.Update(false, false, out _);
                leftIndex.Update(false, false, out _);
                leftMiddle.Update(false, false, out _);
                return input;
            }
            var right = new HandAimState();
            var left = new HandAimState();
            bool rightTracked = ReadHand(HandType.HandRight, ref right);
            bool leftTracked = ReadHand(HandType.HandLeft, ref left);
            input.TracksRightHand = ReadJoints(HandType.HandRight, ref rightJoints);
            input.TracksLeftHand = ReadJoints(HandType.HandLeft, ref leftJoints);
            if (input.TracksRightHand && rightJoints.jointLocations.Length > (int)HandJoint.JointIndexTip)
            {
                var tip = rightJoints.jointLocations[(int)HandJoint.JointIndexTip];
                input.HasRightIndexTip = (tip.locationStatus & TrackedPosition) == TrackedPosition;
                if (input.HasRightIndexTip) input.RightIndexTip = tip.pose.Position.ToVector3();
            }
            if (input.TracksLeftHand)
            {
                var palm = leftJoints.jointLocations[(int)HandJoint.JointPalm];
                input.HasLeftPalm = (palm.locationStatus & TrackedPosition) == TrackedPosition;
                if (input.HasLeftPalm) input.LeftPalm = palm.pose.Position.ToVector3();
                input.LeftPalmOpen = input.HasLeftPalm && OpenPalm(leftJoints);
                input.HasLeftIndexTip = TryJoint(leftJoints, HandJoint.JointIndexTip, out input.LeftIndexTip);
            }
            if (input.TracksRightHand)
            {
                input.HasRightPalm = TryJoint(rightJoints, HandJoint.JointPalm, out input.RightPalm);
                input.RightPalmOpen = input.HasRightPalm && OpenPalm(rightJoints);
            }

            input.HasRightPose = rightTracked && Has(right, HandAimStatus.AimRayValid);
            input.HasLeftPose = leftTracked && Has(left, HandAimStatus.AimRayValid);
            if (input.HasRightPose)
            {
                input.RightPosition = right.aimRayPose.Position.ToVector3();
                input.RightRotation = right.aimRayPose.Orientation.ToQuat();
            }
            else if (input.TracksRightHand &&
                TryJoint(rightJoints, HandJoint.JointWrist, out Vector3 wrist) &&
                TryJoint(rightJoints, HandJoint.JointIndexProximal, out Vector3 indexBase) &&
                (indexBase - wrist).sqrMagnitude > .0001f)
            {
                // A close pinch can invalidate the distant pointing ray while every grasp joint
                // is still tracked. Keep direct actions attached to the actual hand.
                input.HasRightPose = true;
                input.RightPosition = indexBase;
                input.RightRotation = Quaternion.LookRotation(indexBase - wrist);
            }
            if (input.HasLeftPose)
            {
                input.LeftPosition = left.aimRayPose.Position.ToVector3();
                input.LeftRotation = left.aimRayPose.Orientation.ToQuat();
            }
            else if (input.TracksLeftHand && TryJoint(leftJoints, HandJoint.JointWrist, out var leftWrist)
                && TryJoint(leftJoints, HandJoint.JointIndexProximal, out var leftBase)
                && (leftBase-leftWrist).sqrMagnitude > .0001f)
            {
                input.HasLeftPose = true;
                input.LeftPosition = leftBase;
                input.LeftRotation = Quaternion.LookRotation(leftBase-leftWrist);
            }

            bool tipsClosed = input.TracksRightHand && TipsTogether(rightJoints, HandJoint.JointIndexTip,
                rightIndex.Held, out input.RightGripPoint, out input.HasRightGrip);
            input.Interact = rightIndex.Update(rightTracked || input.HasRightGrip,
                IndexPinching(right) || tipsClosed, out input.FlickUp);
            input.InteractHeld = rightIndex.Held;
            input.FlickDown = input.Interact;
            bool leftTipsClosed = input.TracksLeftHand && TipsTogether(leftJoints, HandJoint.JointIndexTip,
                leftIndex.Held, out input.LeftGripPoint, out input.HasLeftGrip);
            bool leftPinching = IndexPinching(left) || leftTipsClosed;
            input.LeftPinchPressed = leftIndex.Update(leftTracked || input.HasLeftGrip, leftPinching, out input.LeftPinchReleased);
            input.LeftPinchHeld = leftIndex.Held;
            bool middleOnly = !leftPinching && (Has(left, HandAimStatus.AimMiddlePinching)
                || input.TracksLeftHand && TipsTogether(leftJoints, HandJoint.JointMiddleTip, leftMiddle.Held, out _, out _));
            input.Pause = leftMiddle.Update(leftTracked || input.TracksLeftHand, middleOnly, out _);
            if (input.LeftPinchPressed || !input.HasLeftPose || !leftIndex.Held)
                leftAdjustmentStart = input.LeftPosition;
            if (leftIndex.Held && input.HasLeftPose)
            {
                var head = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
                Vector3 headRight = head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion rotation)
                    ? rotation * Vector3.right : Vector3.right;
                float shift = Vector3.Dot(input.LeftPosition - leftAdjustmentStart, headRight);
                input.Adjust.x = Mathf.Clamp(shift / .14f, -1f, 1f);
            }

            input.HasGaze = TryReadGaze(out input.GazeForward);
            if (!loggedHands && (rightTracked || leftTracked))
            {
                loggedHands = true;
                Debug.Log("STARQUEST HANDS: hand tracking data received.");
            }
            if (!loggedGaze && input.HasGaze)
            {
                loggedGaze = true;
                Debug.Log("STARQUEST HANDS: valid binocular gaze received.");
            }
            return input;
        }

        private const HandLocationStatus TrackedPosition = HandLocationStatus.PositionValid | HandLocationStatus.PositionTracked;

        private static bool ReadJoints(HandType hand, ref HandJointLocations joints) =>
            PXR_HandTracking.GetJointLocations(hand, ref joints) && joints.isActive != 0
            && joints.jointLocations != null && joints.jointLocations.Length > (int)HandJoint.JointWrist
            && (joints.jointLocations[(int)HandJoint.JointWrist].locationStatus & TrackedPosition) == TrackedPosition;

        private static bool TipsTogether(HandJointLocations hand, HandJoint finger, bool held,
            out Vector3 midpoint, out bool valid)
        {
            midpoint = default;
            valid = false;
            var joints = hand.jointLocations;
            if (joints.Length <= (int)finger)
                return false;
            var thumb = joints[(int)HandJoint.JointThumbTip];
            var tip = joints[(int)finger];
            if ((thumb.locationStatus & TrackedPosition) != TrackedPosition || (tip.locationStatus & TrackedPosition) != TrackedPosition)
                return false;
            valid = true;
            Vector3 thumbPoint = thumb.pose.Position.ToVector3();
            Vector3 fingerPoint = tip.pose.Position.ToVector3();
            midpoint = (thumbPoint + fingerPoint) * .5f;
            float distance = held ? .032f : .023f;
            return (thumbPoint - fingerPoint).sqrMagnitude < distance * distance;
        }

        private static bool IndexPinching(HandAimState aim) =>
            Has(aim, HandAimStatus.AimIndexPinching) || Has(aim, HandAimStatus.AimRayTouched);

        private static bool TryJoint(HandJointLocations hand, HandJoint joint, out Vector3 point)
        {
            point = default;
            var joints = hand.jointLocations;
            if (joints == null || joints.Length <= (int)joint ||
                (joints[(int)joint].locationStatus & TrackedPosition) != TrackedPosition)
                return false;
            point = joints[(int)joint].pose.Position.ToVector3();
            return true;
        }

        private static bool OpenPalm(HandJointLocations hand)
        {
            int extended = 0;
            foreach (HandJoint start in PalmFingers)
            {
                int i = (int)start;
                if (!TryJoint(hand, start, out var baseJoint) ||
                    !TryJoint(hand, (HandJoint)(i + 1), out var knuckle) ||
                    !TryJoint(hand, (HandJoint)(i + 3), out var tip)) continue;
                if (Vector3.Dot((knuckle-baseJoint).normalized, (tip-knuckle).normalized) > .65f)
                    extended++;
            }
            return extended >= 3;
        }

        private static readonly HandJoint[] PalmFingers = { HandJoint.JointIndexProximal,
            HandJoint.JointMiddleProximal, HandJoint.JointRingProximal, HandJoint.JointLittleProximal };

        private static bool ReadHand(HandType hand, ref HandAimState aim) =>
            PXR_HandTracking.GetAimState(hand, ref aim) && Has(aim, HandAimStatus.AimComputed);

        private static bool Has(HandAimState aim, HandAimStatus flag) => (aim.aimStatus & flag) != 0;

        private static bool TryReadGaze(out Vector3 direction)
        {
            direction = default;
            if (!PXR_ProjectSetting.GetProjectConfig().eyeTracking || !Application.isFocused)
                return false;
            if (!eyeStarted && Time.unscaledTime >= nextEyeStart)
            {
                nextEyeStart = Time.unscaledTime + 5f;
                if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission("com.picovr.permission.EYE_TRACKING"))
                    return false;
                var start = new EyeTrackingStartInfo { needCalibration = 0, mode = EyeTrackingMode.PXR_ETM_BOTH };
                eyeStarted = PXR_MotionTracking.StartEyeTracking(ref start) == 0;
                if (eyeStarted)
                {
                    eyeData.eyeDatas = new PerEyeData[(int)PerEyeUsage.EyeCount];
                    for (int i = 0; i < eyeData.eyeDatas.Length; i++)
                        eyeData.eyeDatas[i].SetVersion(PXR_MotionTracking.PXR_EYE_TRACKING_API_VERSION);
                }
            }
            if (!eyeStarted)
                return false;
            var query = new EyeTrackingDataGetInfo { flags = EyeTrackingDataGetFlags.PXR_EYE_ORIENTATION };
            if (PXR_MotionTracking.GetEyeTrackingData(ref query, ref eyeData) != 0)
                return false;
            if (eyeData.eyeDatas == null || eyeData.eyeDatas.Length <= (int)PerEyeUsage.Combined)
                return false;
            var combined = eyeData.eyeDatas[(int)PerEyeUsage.Combined];
            if (combined.isPoseValid == 0)
                return false;
            var eye = combined.pose.orientation;
            var orientation = new Quaternion(eye.x, eye.y, -eye.z, -eye.w);
            float magnitude = Quaternion.Dot(orientation, orientation);
            if (!(magnitude > .8f && magnitude < 1.2f))
                return false;
            direction = orientation.normalized * Vector3.forward;
            return true;
        }
    }
}
#endif
