#if UNITY_STANDALONE_WIN
using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace StarQuest
{
    public sealed class SeatedTownDesktopPreview : MonoBehaviour
    {
        [SerializeField] SeatedScalePrototype study;
        [SerializeField] Animator resident;
        [SerializeField] Font font;
        static readonly int Greet = Animator.StringToHash("Greet");
        float forwardYaw, forwardPitch, yaw, pitch;
        GUIStyle title, text;
        bool fullScale => study.cityRoot.localScale.x >= .999f && !study.Moving;

        void Start()
        {
            CaptureForward();
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-starquestTownSmoke");
            if (index >= 0 && index + 1 < args.Length) StartCoroutine(Smoke(args[index + 1]));
        }

        void CaptureForward()
        {
            Vector3 angles = study.view.transform.localEulerAngles;
            forwardYaw = angles.y;
            forwardPitch = Mathf.DeltaAngle(0, angles.x);
            yaw = pitch = 0;
        }

        // C calibrates in the study Update; adopt its heading before desktop look.
        void LateUpdate()
        {
            if (Keyboard.current is { } calibrationKeys && calibrationKeys.cKey.wasPressedThisFrame)
                CaptureForward();
            if (Mouse.current is { } mouse && mouse.rightButton.isPressed)
            {
                Vector2 delta = mouse.delta.ReadValue();
                yaw = Mathf.Clamp(yaw + delta.x * .22f, -85f, 85f);
                pitch = Mathf.Clamp(pitch - delta.y * .22f, -50f, 40f);
                Look();
            }
            if (Keyboard.current is not { } keys) return;
            if (keys.rKey.wasPressedThisFrame)
            {
                yaw = pitch = 0;
                Look();
            }
            if (keys.gKey.wasPressedThisFrame && fullScale && resident.GetCurrentAnimatorStateInfo(0).IsName("Idle"))
            {
                Vector3 direction = resident.transform.position + Vector3.up * 1.35f - study.view.transform.position;
                Quaternion parentRotation = study.view.transform.parent != null
                    ? study.view.transform.parent.rotation : Quaternion.identity;
                Quaternion aim = Quaternion.Inverse(parentRotation)
                    * Quaternion.LookRotation(direction);
                yaw = Mathf.Clamp(Mathf.DeltaAngle(forwardYaw, aim.eulerAngles.y), -85f, 85f);
                pitch = Mathf.Clamp(Mathf.DeltaAngle(forwardPitch, aim.eulerAngles.x), -50f, 40f);
                Look();
                resident.SetTrigger(Greet);
            }
            if (keys.escapeKey.wasPressedThisFrame) Application.Quit();
        }

        void Look() => study.view.transform.localRotation = Quaternion.Euler(
            Mathf.Clamp(forwardPitch + pitch, -85f, 85f), forwardYaw + yaw, 0);

        void OnGUI()
        {
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { font = font, fontStyle = FontStyle.Bold };
                title.normal.textColor = new Color(1f, .83f, .50f);
                text = new GUIStyle(GUI.skin.label) { font = font };
                text.normal.textColor = Color.white;
            }
            float unit = Mathf.Clamp(Screen.height / 720f, .65f, 1.5f);
            title.fontSize = Mathf.RoundToInt(24 * unit);
            text.fontSize = Mathf.RoundToInt(17 * unit);
            GUI.Box(new Rect(14 * unit, 14 * unit, 512 * unit, 126 * unit), GUIContent.none);
            GUI.Label(new Rect(28 * unit, 20 * unit, 476 * unit, 35 * unit), "摘星 · 小镇试玩", title);
            GUI.Label(new Rect(28 * unit, 55 * unit, 476 * unit, 26 * unit), "Q 切换尺度    按住鼠标右键环顾    R 重置", text);
            string action = fullScale ? "按住 E + → 推动抓柄，亮绿后松开 E    G 招手" : "按 Q 放大到工位，体验抓柄和居民";
            GUI.Label(new Rect(28 * unit, 81 * unit, 490 * unit, 26 * unit), action, text);
            string status = study.Seated ? "已就位" : study.Moving ? "缩放中" : $"当前尺度 {study.cityRoot.localScale.x:0.000}×";
            GUI.Label(new Rect(28 * unit, 108 * unit, 476 * unit, 25 * unit), status, text);
        }

        IEnumerator Smoke(string folder)
        {
            Directory.CreateDirectory(folder);
            for (float end = Time.realtimeSinceStartup + 12; !Application.isFocused && Time.realtimeSinceStartup < end;)
                yield return null;
            if (!Check(Application.isFocused, "Window did not receive focus")) yield break;
            var keyboard = InputSystem.AddDevice<Keyboard>("StarQuest desktop smoke keyboard");
            int firstFrame = Time.frameCount;
            yield return new WaitForSecondsRealtime(.6f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "01-tabletop.png"));
            yield return Tap(keyboard, Key.Q);
            yield return FinishScale();
            if (!Check(study.cityRoot.localScale.x is > .05f and < .9f, "First Q missed the street scale")) yield break;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "02-street.png"));
            yield return Tap(keyboard, Key.Q);
            yield return FinishScale();
            if (!Check(fullScale, "Second Q missed the workstation")) yield break;

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E, Key.RightArrow));
            yield return new WaitForSecondsRealtime(1.8f);
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
            if (!Check(study.Seated, "E and Right Arrow did not seat the grip")) yield break;
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "03-workstation.png"));
            yield return Tap(keyboard, Key.G);
            for (float end = Time.realtimeSinceStartup + 5; !resident.GetCurrentAnimatorStateInfo(0).IsName("Greet") && Time.realtimeSinceStartup < end;)
                yield return null;
            if (!Check(resident.GetCurrentAnimatorStateInfo(0).IsName("Greet"), "G did not start the resident animation")) yield break;
            if (!Check(Mathf.Abs(Vector3.Dot(study.view.transform.right, Vector3.up)) < .002f, "Looking at the resident rolled the horizon")) yield break;
            yield return new WaitForSecondsRealtime(.65f);
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, "04-resident.png"));
            for (float end = Time.realtimeSinceStartup + 8; !resident.GetCurrentAnimatorStateInfo(0).IsName("Idle") && Time.realtimeSinceStartup < end;)
                yield return null;
            if (!Check(resident.GetCurrentAnimatorStateInfo(0).IsName("Idle"), "Resident did not return to idle")) yield break;
            Transform cameraParent = study.view.transform.parent;
            study.view.transform.SetParent(null, true);
            CaptureForward();
            yield return Tap(keyboard, Key.G);
            yield return new WaitForSecondsRealtime(.3f);
            if (!Check(resident.GetCurrentAnimatorStateInfo(0).IsName("Greet"), "Parentless camera greeting failed")) yield break;
            study.view.transform.SetParent(cameraParent, true);
            CaptureForward();
            yaw = 25; pitch = -8; Look();
            Quaternion calibratedRotation = study.view.transform.localRotation;
            yield return Tap(keyboard, Key.C);
            Vector3 calibratedForward = Vector3.ProjectOnPlane(study.view.transform.forward, Vector3.up).normalized;
            if (!Check(Vector3.Angle(study.cityRoot.forward, calibratedForward) < .1f, "C did not align the town")) yield break;
            yaw = -20; pitch = 12; Look();
            yield return Tap(keyboard, Key.R);
            if (!Check(Quaternion.Angle(study.view.transform.localRotation, calibratedRotation) < .1f, "R lost the C-calibrated heading")) yield break;
            if (!Check(!study.Seated && study.cityRoot.localScale.x < .05f, "R did not reset the town")) yield break;
            Debug.Log($"TOWN WINDOWS SMOKE PASS: {Time.frameCount - firstFrame} frames, two Q presses, E/Right slide, Greet/Idle, parentless G and C/R heading reset.");
            Application.Quit(0);
        }

        IEnumerator FinishScale()
        {
            for (float end = Time.realtimeSinceStartup + 8; study.Moving && Time.realtimeSinceStartup < end;)
                yield return null;
        }

        static IEnumerator Tap(Keyboard keyboard, Key key)
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
        }

        static bool Check(bool passed, string message)
        {
            if (!passed)
            {
                Debug.LogError("TOWN WINDOWS SMOKE FAILED: " + message);
                Application.Quit(1);
            }
            return passed;
        }
    }
}
#endif
