using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace StarQuest
{
    public sealed partial class GearTownCampaign
    {
        static readonly string[] ClockworkArgs = Environment.GetCommandLineArgs();
        static readonly bool ComparisonSmoke = Array.IndexOf(ClockworkArgs,"-starquest-clockwork-ab-smoke") >= 0;
        static readonly bool ComparisonRequested = ComparisonSmoke || Array.IndexOf(ClockworkArgs,"-starquest-clockwork-ab") >= 0;
        static readonly bool ClockworkRequested = ComparisonRequested || Array.IndexOf(ClockworkArgs, "-starquest-clockwork") >= 0;
        static readonly bool ClockworkSmokeRequested = ComparisonSmoke || Array.IndexOf(ClockworkArgs, "-starquest-clockwork-smoke") >= 0;
        ClockworkWindow clockwork;
        bool clockworkLoading, clockworkEyeReady, clockworkOpening, clockworkScoreWasPlaying;
        GUIStyle clockworkLabel, clockworkButton;

        IEnumerator OpenClockwork(bool opening)
        {
            if (clockworkLoading || clockwork != null) yield break;
            clockworkLoading = true;
            clockworkOpening = opening;
            if (!desktop)
            {
                float deadline = Time.unscaledTime + 8f;
                while (!clockworkEyeReady && Time.unscaledTime < deadline) yield return null;
                if (!clockworkEyeReady)
                {
                    clockworkLoading = false;
                    if (opening) PlayFilm(1);
                    yield break;
                }
            }

            clockwork = new ClockworkWindow(view, desktop,ComparisonRequested);
            yield return clockwork.Prepare();
            clockworkLoading = false;
            if (!clockwork.Ready)
            {
                clockwork.Dispose();
                clockwork = null;
                if (opening) PlayFilm(1);
                yield break;
            }
            Cancel();
            cinema.Stop();
            voice.Stop();
            clockworkScoreWasPlaying = score.isPlaying;
            if (clockworkScoreWasPlaying) score.Pause();
            if (desktopToolsCamera != null) desktopToolsCamera.enabled = false;
            if (vrFade != null) vrFade.enabled = false;
            if (vrPrompt != null) vrPrompt.gameObject.SetActive(false);
            if (vrSubtitle != null) vrSubtitle.text = "";
            palmRing.enabled = false;
            palmChargeArc.enabled = false;
            clockwork.Show(city, table, tabletopRoom, lamp, desktopHand, space, bridgeCradle,
                exteriorFlag, graspMarker, landingMarker, partTag.transform);
        }

        bool UpdateClockwork()
        {
            if (clockworkLoading)
            {
                if (!desktop) HeadsetFrame();
                return true;
            }
            if (clockwork == null) return false;
            if (clockwork.CanCompare && desktop && Keyboard.current?.tabKey.wasPressedThisFrame==true)
                clockwork.SetArm(!clockwork.GaussianArm);
            if (desktop && Mouse.current is { } mouse && mouse.rightButton.isPressed && !mouse.leftButton.isPressed)
                clockwork.DragEye(mouse.delta.ReadValue());
            bool wasPowered = clockwork.Powered;
            clockwork.Step(desktop ? DesktopFrame() : HeadsetFrame());
            if (!wasPowered && clockwork.Powered) effects.PlayOneShot(latchClick, .65f);
            if (clockwork.WantsExit || desktop && Keyboard.current?.escapeKey.wasPressedThisFrame == true) CloseClockwork();
            return true;
        }

        void CloseClockwork()
        {
            clockwork.Dispose();
            clockwork = null;
            if (clockworkScoreWasPlaying) score.UnPause();
            if (clockworkOpening)
            {
                ResetRun();
                PlayFilm(1);
            }
        }

        GUIStyle ClockworkButton()
        {
            clockworkButton ??= new GUIStyle(GUI.skin.button) { font = MillChineseFont.Face, fontSize = 16 };
            return clockworkButton;
        }

        bool ClockworkGui()
        {
            if (!clockworkLoading && clockwork == null) return false;
            clockworkLabel ??= new GUIStyle(GUI.skin.label) { font = MillChineseFont.Face, fontSize = 17,
                alignment = TextAnchor.MiddleCenter, padding = new RectOffset(12, 12, 0, 0) };
            clockworkLabel.normal.textColor = new Color(1f, .95f, .80f);
            float width = Mathf.Min(600, Screen.width - 32);
            var strip = new Rect((Screen.width - width) / 2, Screen.height - 54, width, 35);
            GUI.Box(strip, GUIContent.none);
            string status = clockworkLoading ? "正在装片" : clockwork.Status + (clockwork.Powered
                ? "　·　右键拖动探头" : "　·　左键握住轮缘拖动");
            GUI.Label(strip, status, clockworkLabel);
            if (!clockworkLoading && GUI.Button(new Rect(Screen.width - 136, 22, 112, 35), "返回剧情", ClockworkButton()))
                CloseClockwork();
            if (clockwork != null && clockwork.CanCompare && GUI.Button(new Rect(22,22,210,35),
                clockwork.GaussianArm ? "B · 高斯体　Tab 切换" : "A · 原网格　Tab 切换",ClockworkButton()))
                clockwork.SetArm(!clockwork.GaussianArm);
            return true;
        }

        IEnumerator VerifyClockwork()
        {
            yield return null;
            bool renderFrames = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;
            Vector3 originalEye = view.transform.position;
            yield return OpenClockwork(false);
            if (clockwork == null || !clockwork.Ready)
            {
                ClockworkFailure("the three depth layers could not be loaded");
                yield break;
            }
            Transform fixedWindow = clockwork.Anchor;
            Vector3 fixedPosition = fixedWindow.position;
            Quaternion fixedRotation = fixedWindow.rotation;
            if (ComparisonSmoke)
            {
                if (!renderFrames || !clockwork.CanCompare)
                {
                    ClockworkFailure("A/B images, depth or measured parallax failed");
                    yield break;
                }
                bool picturePass=CompareClockworkPictures();
                yield return MeasureClockworkAB();
                if (!picturePass) { ClockworkFailure("A/B images, depth or measured parallax failed"); yield break; }
                clockwork.SetArm(false);
                clockwork.SetLean(Vector2.zero);
            }
            if (renderFrames) CaptureSmoke("ClockworkIdle");

            ClockworkTurn(90, true, true);
            ClockworkTurn(65, false, true);
            clockwork.Step(default);
            if (clockwork.Powered)
            {
                ClockworkFailure("a short mouse drag powered the projector");
                yield break;
            }
            ClockworkTurn(90, true, true);
            ClockworkTurn(36, false, true);
            float deadline = Time.realtimeSinceStartup + 24f;
            while (renderFrames && !clockwork.Playing && Time.realtimeSinceStartup < deadline)
            {
                clockwork.Step(default);
                yield return null;
            }
            if (!clockwork.Powered || renderFrames && !clockwork.Playing)
            {
                ClockworkFailure("turning the wheel did not decode the motion loop (" + clockwork.PlaybackState + ")");
                yield break;
            }
            clockwork.Step(default);
            Vector3 near = fixedWindow.TransformPoint(ClockworkDepthSurface.Project(.31f, .35f, .96f));
            Vector3 far = fixedWindow.TransformPoint(ClockworkDepthSurface.Project(.31f, .35f, 1.54f));
            clockwork.SetLean(new Vector2(-.12f, 0));
            float left = view.WorldToViewportPoint(near).x - view.WorldToViewportPoint(far).x;
            if (renderFrames) CaptureSmoke("ClockworkLeanLeft");
            clockwork.SetLean(new Vector2(.12f, 0));
            float right = view.WorldToViewportPoint(near).x - view.WorldToViewportPoint(far).x;
            if (renderFrames) CaptureSmoke("ClockworkLeanRight");
            if (left * right >= 0 || Mathf.Abs(left - right) < .045f ||
                fixedWindow.position != fixedPosition || Quaternion.Angle(fixedWindow.rotation, fixedRotation) > .01f)
            {
                ClockworkFailure("the locked window did not show differential near and far parallax");
                yield break;
            }
            clockwork.SetLean(Vector2.zero);
            int movingPixels = 0;
            if (renderFrames)
            {
                long first = clockwork.VideoFrame;
                var startFrame = CinemaPixels();
                float motionDeadline = Time.realtimeSinceStartup + 7f;
                while (Math.Abs(clockwork.VideoFrame - first) < 6 && Time.realtimeSinceStartup < motionDeadline)
                {
                    yield return null;
                    clockwork.Step(default);
                }
                var endFrame = CinemaPixels();
                for (int i = 0; i < startFrame.Length; i++)
                    if (Mathf.Abs(startFrame[i].r - endFrame[i].r) > 11 || Mathf.Abs(startFrame[i].g - endFrame[i].g) > 11)
                        movingPixels++;
                if (Math.Abs(clockwork.VideoFrame - first) < 6 || movingPixels < 16)
                {
                    ClockworkFailure($"the loop did not visibly animate the projection (start frame {first}, {movingPixels} changed pixels, {clockwork.PlaybackState})");
                    yield break;
                }
                CaptureSmoke("ClockworkRunning");
            }
            CloseClockwork();
            if (view.transform.position != originalEye || !city.gameObject.activeInHierarchy)
            {
                ClockworkFailure("returning from the window did not restore the original workbench");
                yield break;
            }
            yield return OpenClockwork(false);
            if (clockwork == null)
            {
                ClockworkFailure("the window could not be opened a second time");
                yield break;
            }
            ClockworkTurn(120, true, false);
            ClockworkTurn(45, false, false);
            if (!clockwork.Powered)
            {
                ClockworkFailure("tracked pinch and hand rotation did not engage the wheel");
                yield break;
            }
            CloseClockwork();
            string scope = renderFrames ? $"PASS: {movingPixels} animated sample pixels" : "LOGIC PASS: graphics device disabled";
            Debug.Log($"STARQUEST CLOCKWORK {scope}; mouse drag and tracked-hand input, 24 cm lean across one fixed window, differential viewport displacement {Mathf.Abs(left - right):P1}, campaign restored.");
            Application.Quit();
        }

        void ClockworkTurn(float angle, bool press, bool mouse)
        {
            float radians = angle * Mathf.Deg2Rad;
            Vector3 point = clockwork.WheelCenter + clockwork.Anchor.TransformDirection(new Vector3(
                Mathf.Cos(radians) * .066f, Mathf.Sin(radians) * .066f, 0));
            clockwork.Step(new ActionFrame { Tracked = true, Press = press, Held = true, Desktop = mouse,
                Right = point, Cursor = new Ray(view.transform.position, point - view.transform.position) });
        }

        static void ClockworkFailure(string issue)
        {
            Debug.LogError("STARQUEST CLOCKWORK FAILURE: " + issue);
            Application.Quit(12);
        }
    }
}
