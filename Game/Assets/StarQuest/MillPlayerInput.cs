using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using XRDevices = UnityEngine.XR.InputDevices;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace StarQuest
{
    internal partial struct MillPlayerInput
    {
        public Vector2 Move, Look, Adjust;
        public bool Interact, InteractHeld, Lamp, Pause, Restart, ReducedMotion, FlickDown, FlickUp, IsXr, HasController;
        public bool HasRightPose, HasLeftPose;
        public Vector3 RightPosition, LeftPosition;
        public Quaternion RightRotation, LeftRotation;
        public Vector3 RightGripPoint, LeftPalm;
        public Vector3 RightIndexTip;
        public bool HasRightIndexTip;
        public bool HasRightGrip, HasLeftPalm, LeftPalmOpen, TracksRightHand, TracksLeftHand;
        public Vector3 LeftGripPoint, LeftIndexTip, RightPalm;
        public bool HasLeftGrip, HasLeftIndexTip, HasRightPalm, RightPalmOpen, LeftPinchReleased;
        public bool UsesHands, LeftPinchPressed, LeftPinchHeld, HasGaze;
        public Vector3 GazeForward;

        private static int currentFrame = -1;
        private static MillPlayerInput current;
        private static bool previousInteract, previousLamp, previousPause, previousRestart, previousTrigger, previousReduced;
        // Prompts follow the device the player last touched, not whether a gamepad happens to be plugged in.
        private static bool padLastUsed;
        private static Gamepad previousPad;
        private static PadButtons previousPadButtons;

        [System.Flags]
        private enum PadButtons { None = 0, Interact = 1, Lamp = 2, Pause = 4, Restart = 8, Reduced = 16, Trigger = 32 }

        public static MillPlayerInput Read()
        {
            if (currentFrame == Time.frameCount)
                return current;
            currentFrame = Time.frameCount;
            var left = XRDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var right = XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
            current = XRSettings.isDeviceActive ? ReadHeadset(left, right) : ReadGamepad(Gamepad.current);
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (!current.IsXr)
            {
                if (current.HasController && PadActive(Gamepad.current))
                    padLastUsed = true;
                else if (keys != null && keys.anyKey.wasPressedThisFrame
                    || mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.delta.ReadValue().sqrMagnitude > 4f))
                    padLastUsed = false;
                current.HasController = current.HasController && padLastUsed;
            }
            if (keys != null)
            {
                current.Move += new Vector2(Axis(keys.dKey.isPressed, keys.aKey.isPressed),
                    Axis(keys.wKey.isPressed, keys.sKey.isPressed));
                current.Adjust.x += Axis(keys.rightArrowKey.isPressed, keys.leftArrowKey.isPressed);
                current.Adjust.y += Axis(keys.upArrowKey.isPressed, keys.downArrowKey.isPressed);
                current.Interact |= keys.eKey.wasPressedThisFrame || keys.enterKey.wasPressedThisFrame;
                current.InteractHeld |= keys.eKey.isPressed || keys.enterKey.isPressed;
                current.Lamp |= keys.qKey.wasPressedThisFrame;
                current.Pause |= keys.escapeKey.wasPressedThisFrame;
                current.Restart |= keys.rKey.wasPressedThisFrame;
                current.ReducedMotion |= keys.mKey.wasPressedThisFrame;
            }
            return current;
        }

        private static MillPlayerInput ReadHeadset(UnityEngine.XR.InputDevice left, UnityEngine.XR.InputDevice right)
        {
#if UNITY_ANDROID && ENABLE_PICO_XR_SDK
            if (ByteDance.PICO.XR.PXR_ProjectSetting.GetProjectConfig().handTracking
                && (ByteDance.PICO.XR.PXR_ProjectSetting.GetProjectConfig().handTrackingSupportType == ByteDance.PICO.XR.HandTrackingSupport.HandsOnly
                    || ByteDance.PICO.XR.PXR_HandTracking.GetActiveInputDevice() == ByteDance.PICO.XR.ActiveInputDevice.HandTrackingActive))
                return ReadPicoHands();
#endif
            return ReadXr(left, right);
        }

        internal static MillPlayerInput ReadGamepad(Gamepad pad)
        {
            if (pad != previousPad)
            {
                previousPad = pad;
                previousPadButtons = PadButtons.None;
            }
            if (pad == null)
                return default;
            var held = (pad.buttonSouth.isPressed ? PadButtons.Interact : 0)
                | (pad.buttonEast.isPressed ? PadButtons.Lamp : 0)
                | (pad.startButton.isPressed ? PadButtons.Pause : 0)
                | (pad.selectButton.isPressed ? PadButtons.Restart : 0)
                | (pad.leftShoulder.isPressed ? PadButtons.Reduced : 0)
                | (pad.rightTrigger.isPressed ? PadButtons.Trigger : 0);
            var pressed = held & ~previousPadButtons;
            var released = previousPadButtons & ~held;
            previousPadButtons = held;
            return new MillPlayerInput
            {
                HasController = true,
                Move = pad.leftStick.ReadValue(),
                Look = pad.rightStick.ReadValue(),
                Adjust = pad.dpad.ReadValue(),
                Interact = (pressed & PadButtons.Interact) != 0,
                InteractHeld = (held & PadButtons.Interact) != 0,
                Lamp = (pressed & PadButtons.Lamp) != 0,
                Pause = (pressed & PadButtons.Pause) != 0,
                Restart = (pressed & PadButtons.Restart) != 0,
                ReducedMotion = (pressed & PadButtons.Reduced) != 0,
                FlickDown = (pressed & PadButtons.Trigger) != 0,
                FlickUp = (released & PadButtons.Trigger) != 0,
            };
        }

        private static MillPlayerInput ReadXr(UnityEngine.XR.InputDevice left, UnityEngine.XR.InputDevice right)
        {
            var result = new MillPlayerInput { IsXr = true, HasController = right.isValid || left.isValid };
            left.TryGetFeatureValue(CommonUsages.primary2DAxis, out result.Move);
            right.TryGetFeatureValue(CommonUsages.primary2DAxis, out result.Look);
            result.Adjust = result.Look;
            result.HasRightPose = right.TryGetFeatureValue(CommonUsages.devicePosition, out result.RightPosition)
                & right.TryGetFeatureValue(CommonUsages.deviceRotation, out result.RightRotation);
            result.HasLeftPose = left.TryGetFeatureValue(CommonUsages.devicePosition, out result.LeftPosition);
            result.Interact = Pressed(right, CommonUsages.primaryButton, ref previousInteract);
            result.InteractHeld = previousInteract;
            result.Lamp = Pressed(right, CommonUsages.secondaryButton, ref previousLamp);
            result.Pause = Pressed(right, CommonUsages.primary2DAxisClick, ref previousPause);
            result.Restart = Pressed(left, CommonUsages.secondaryButton, ref previousRestart);
            bool trigger = right.TryGetFeatureValue(CommonUsages.triggerButton, out var held) && held;
            result.FlickDown = trigger && !previousTrigger;
            result.FlickUp = !trigger && previousTrigger;
            previousTrigger = trigger;
            result.ReducedMotion = Pressed(left, CommonUsages.primaryButton, ref previousReduced);
            return result;
        }

        private static bool PadActive(Gamepad pad) => pad != null && (pad.wasUpdatedThisFrame &&
            (pad.leftStick.ReadValue().sqrMagnitude > .09f || pad.rightStick.ReadValue().sqrMagnitude > .09f
             || pad.dpad.ReadValue().sqrMagnitude > .25f || pad.buttonSouth.isPressed || pad.buttonEast.isPressed
             || pad.buttonNorth.isPressed || pad.buttonWest.isPressed || pad.startButton.isPressed
             || pad.selectButton.isPressed || pad.leftShoulder.isPressed || pad.rightShoulder.isPressed
             || pad.rightTrigger.isPressed || pad.leftTrigger.isPressed));

        private static bool Pressed(UnityEngine.XR.InputDevice device, InputFeatureUsage<bool> usage, ref bool previous)
        {
            bool held = device.TryGetFeatureValue(usage, out var value) && value;
            bool edge = held && !previous;
            previous = held;
            return edge;
        }

        private static float Axis(bool positive, bool negative) => (positive ? 1 : 0) - (negative ? 1 : 0);
    }
}
