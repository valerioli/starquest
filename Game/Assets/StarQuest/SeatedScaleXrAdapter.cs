using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace StarQuest
{
    // Only attached to the isolated study. Observer is the unscaled tracking space.
    [RequireComponent(typeof(SeatedScalePrototype))]
    public sealed class SeatedScaleXrAdapter : MonoBehaviour
    {
        SeatedScalePrototype study;
        Transform observer;
        readonly List<XRInputSubsystem> subsystems = new List<XRInputSubsystem>();
        readonly List<XRInputSubsystem> found = new List<XRInputSubsystem>();
        readonly MillPicoHandModels hands = new MillPicoHandModels();
        bool pendingCalibration = true, readyForPinch;
        int recenterFrame = -1;

        void Awake() => Initialize();

        public void Initialize()
        {
            study = GetComponent<SeatedScalePrototype>();
            observer = study.view != null ? study.view.transform.parent : null;
            study.RequireTrackedCalibration();
        }

        void Update()
        {
            SubsystemManager.GetSubsystems(found);
            foreach (var subsystem in found)
                if (!subsystems.Contains(subsystem))
                {
                    subsystems.Add(subsystem);
                    subsystem.trackingOriginUpdated += OnRecenter;
                }
            bool headValid = RefreshHeadPose(out var position, out var rotation);
            var input = MillPlayerInput.Read();
            bool handsValid = headValid && input.IsXr && input.UsesHands;
            if (handsValid) hands.Place(observer, Vector3.zero, Quaternion.identity, input);
            else hands.Hide();
            ProcessTrackedFrame(headValid,
                headValid ? observer.TransformPoint(position) : Vector3.zero,
                headValid ? observer.rotation * rotation * Vector3.forward : Vector3.forward,
                handsValid && input.HasRightGrip,
                handsValid ? observer.TransformPoint(input.RightGripPoint) : Vector3.zero,
                input.FlickDown, input.InteractHeld, input.FlickUp,
                handsValid && input.LeftPinchPressed, handsValid && input.Pause);
        }

        void OnEnable() => Application.onBeforeRender += RefreshBeforeRender;
        void RefreshBeforeRender()
        {
            // Pose only: never replay pinch edges, calibration or scale updates here.
            if (study != null && study.view != null) RefreshHeadPose(out _, out _);
        }
        bool RefreshHeadPose(out Vector3 position, out Quaternion rotation)
        {
            var device = InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            position = default;
            rotation = Quaternion.identity;
            bool tracked = device.TryGetFeatureValue(CommonUsages.isTracked, out bool valid) && valid
                && device.TryGetFeatureValue(CommonUsages.devicePosition, out position)
                && device.TryGetFeatureValue(CommonUsages.deviceRotation, out rotation);
            bool spaceValid = observer != null && observer.parent == null && observer.localScale == Vector3.one;
            bool headValid = tracked && spaceValid && Application.isFocused && Time.frameCount > recenterFrame;
            if (headValid) study.view.transform.SetLocalPositionAndRotation(position, rotation);
            return headValid;
        }

        // Shared boundary for the live provider and synthetic regressions.
        public void ProcessTrackedFrame(bool headTracked, Vector3 eye, Vector3 forward,
            bool gripTracked, Vector3 gripPoint, bool pressed, bool held, bool released,
            bool cycle, bool recalibrate)
        {
            if (!headTracked)
            {
                study.CancelGrip(); readyForPinch = false;
                return;
            }
            if (recalibrate) { RequestRecenter(); return; }
            if (pendingCalibration)
            {
                if (!study.CalibrateTrackedSeat(true, eye, forward)) return;
                pendingCalibration = false;
                readyForPinch = false;
                return;
            }
            if (cycle) { study.CycleScale(); readyForPinch = false; }
            if (!gripTracked)
            {
                study.ReleaseGrip(false); readyForPinch = false; return;
            }
            if (!held && !pressed && !released) readyForPinch = true;
            if (readyForPinch && pressed) study.BeginGrip(gripPoint);
            if (study.Held && (held || released)) study.MoveGrip(gripPoint);
            if (released) study.ReleaseGrip(true);
            else if (study.Held && !held) study.CancelGrip();
        }

        public void RequestRecenter()
        {
            study.RequireTrackedCalibration();
            pendingCalibration = true; readyForPinch = false;
            recenterFrame = Time.frameCount;
            hands.Hide();
        }
        void OnRecenter(XRInputSubsystem _) => RequestRecenter();
        void OnApplicationFocus(bool focused)
        {
            if (!focused) { study.CancelGrip(); readyForPinch = false; hands.Hide(); }
        }
        void OnDisable()
        {
            Application.onBeforeRender -= RefreshBeforeRender;
            foreach (var subsystem in subsystems) subsystem.trackingOriginUpdated -= OnRecenter;
            subsystems.Clear();
            if (study != null) { study.CancelGrip(); readyForPinch = false; }
            hands.Hide();
        }
        void OnDestroy() { hands.Dispose(); }
    }
}
