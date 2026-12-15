using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace StarQuest
{
    // Review only: "-starquestAutopilot <folder>" makes the player play the whole campaign itself, paced for a
    // viewer (walks the routes, lets each voice line play), saving every frame as JPEG at a fixed 30 fps plus the
    // game's audio as a WAV, then quits. The player renders and mixes exactly as in normal play.
    public sealed class MillAutopilot : MonoBehaviour
    {
        private const int Fps = 30;
        private string folder;
        private MillInteriorStory story;
        private MillInteriorWalkthrough walker;
        private MillHandsOn hands;
        private CharacterController body;
        private readonly List<float> audio = new();
        private int frame;
        private bool recording;
        private bool smoke;
        private bool replayVerified;
        private Keyboard testKeyboard;
        private Mouse testMouse;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
            int index = System.Array.IndexOf(args, "-starquestAutopilot");
            bool smoke = index < 0;
            if (smoke)
                index = System.Array.IndexOf(args, "-starquestSmoke");
            if (index < 0 || index + 1 >= args.Length)
                return;
            var pilot = new GameObject("Review autopilot").AddComponent<MillAutopilot>();
            pilot.folder = args[index + 1];
            pilot.smoke = smoke;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            if (smoke)
            {
                foreach (var device in InputSystem.devices.ToArray())
                    if (device is Keyboard or Mouse or Gamepad)
                        InputSystem.DisableDevice(device);
            }
            testKeyboard = InputSystem.AddDevice<Keyboard>("StarQuest replay keyboard");
            testMouse = InputSystem.AddDevice<Mouse>("StarQuest replay mouse");
            Time.captureFramerate = Fps;
            yield return null;
            story = FindFirstObjectByType<MillInteriorStory>();
            walker = FindFirstObjectByType<MillInteriorWalkthrough>();
            hands = FindFirstObjectByType<MillHandsOn>();
            body = walker.GetComponent<CharacterController>();
            if (!smoke)
            {
                AudioRenderer.Start();
                recording = true;
                StartCoroutine(Record());
            }
            yield return Play();
            recording = false;
            yield return null;
            if (!smoke)
            {
                AudioRenderer.Stop();
                WriteWav(Path.Combine(folder, "audio.wav"));
            }
            Debug.Log($"AUTOPILOT DONE {frame} frames at {Fps} fps, ended at {story.Current}");
            Application.Quit(smoke ? (replayVerified ? 0 : 1)
                : (story.Current == MillInteriorStory.Beat.Victory ? 0 : 1));
        }

        private IEnumerator Record()
        {
            while (recording)
            {
                yield return new WaitForEndOfFrame();
                var shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, $"{frame++:00000}.jpg"), shot.EncodeToJPG(92));
                Destroy(shot);
                int samples = AudioRenderer.GetSampleCountForCaptureFrame();
                int channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
                using var buffer = new NativeArray<float>(samples * channels, Allocator.Temp);
                AudioRenderer.Render(buffer);
                audio.AddRange(buffer);
            }
        }

        private static IEnumerator Wait(float seconds) { yield return new WaitForSeconds(seconds); }

        private void CaptureCheck(string name)
        {
            if (smoke)
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
        }

        private static bool Check(bool valid, string failure)
        {
            if (!valid)
            {
                Debug.LogError(failure);
                Application.Quit(1);
            }
            return valid;
        }

        private IEnumerator CaptureTitle(int number, string name)
        {
            for (float until = Time.unscaledTime + 22f; story.ReadableTitle != number && Time.unscaledTime < until;)
                yield return null;
            if (Check(story.ReadableTitle == number, $"StarQuest title did not appear on shot {number}."))
                CaptureCheck(name);
        }

        private IEnumerator TapKey(Key key)
        {
            InputSystem.QueueStateEvent(testKeyboard, new KeyboardState(key));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(testKeyboard, new KeyboardState());
            yield return null;
        }

        private IEnumerator ClickAction()
        {
            Vector2 centre = story.ActionRect().center * MillHud.Scale;
            var state = new MouseState { position = new Vector2(centre.x, Screen.height - centre.y) };
            InputSystem.QueueStateEvent(testMouse, state);
            yield return null;
            InputSystem.QueueStateEvent(testMouse, state.WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(testMouse, state.WithButton(MouseButton.Left, false));
            yield return null;
        }

        private IEnumerator TapE()
        {
            var before = story.Current;
            bool blocked = story.Transitioning;
            yield return TapKey(Key.E);
            if (smoke)
                Debug.Log($"STARQUEST INPUT E: {before} -> {story.Current}, transition before key: {blocked}.");
        }

        private IEnumerator RemoveOpeningSpan()
        {
            var span = Marker("Lift-out bridge span");
            var camera = Camera.main;
            var renderer = span.GetComponentInChildren<Renderer>();
            Vector3 start = renderer != null ? renderer.bounds.center : span.position;
            Vector3 end = start + camera.transform.right * (.32f * span.lossyScale.y);
            IEnumerator Pointer(Vector3 at, bool down)
            {
                var state = new MouseState { position = camera.WorldToScreenPoint(at) };
                InputSystem.QueueStateEvent(testMouse, state.WithButton(MouseButton.Left, down));
                yield return null;
                yield return null;
            }
            yield return Pointer(start, false);
            yield return Pointer(start, true);
            for (int step = 1; step <= 16; step++)
                yield return Pointer(Vector3.Lerp(start, end, step / 16f), true);
            yield return Pointer(end, false);
        }

        private IEnumerator FitBridge()
        {
            yield return Settle();
            yield return Wait(.6f);
            CaptureCheck("02-bridge-loose");
            yield return TapE();
            if (!Check(story.Current == MillInteriorStory.Beat.RefitBridge, "E bypassed picking up the span."))
                yield break;

            var camera = Camera.main;
            var span = Marker("Lift-out bridge span");
            Vector3 start = span.position;
            Vector3 target = story.BridgeSeat.position + Vector3.up * .09f * span.lossyScale.y;
            IEnumerator Pointer(Vector3 at, bool down)
            {
                Vector2 screen = camera.WorldToScreenPoint(at);
                var state = new MouseState { position = screen };
                state = state.WithButton(MouseButton.Left, down);
                InputSystem.QueueStateEvent(testMouse, state);
                yield return null;
                yield return null;
            }
            yield return Pointer(start, true);
            yield return Pointer(start, false);
            if (!Check(story.Current == MillInteriorStory.Beat.RefitBridge, "Dropping outside the socket seated the bridge."))
                yield break;
            yield return Wait(.85f);
            yield return Pointer(start, true);
            for (int i = 1; i <= 20; i++)
                yield return Pointer(Vector3.Lerp(start, target, i / 20f), true);
            CaptureCheck("03-bridge-drag");
            yield return Pointer(target, false);
            if (!Check(story.Current == MillInteriorStory.Beat.ShrinkSecond, "Drag-and-drop did not seat the bridge."))
                yield break;
            CaptureCheck("04-bridge-seated");
            Debug.Log("STARQUEST INPUT VERIFIED: E did not bypass assembly, loose drop rejected, mouse drag seated span.");
            yield return Wait(1.25f);
            yield return Settle();
        }

        private IEnumerator Settle()
        {
            float deadline = Time.realtimeSinceStartup + 30f;
            while (story.Transitioning && Time.realtimeSinceStartup < deadline)
                yield return null;
            Check(!story.Transitioning, $"Timed out waiting for {story.Current} to become interactive.");
        }

        private Transform Marker(string name) => Resources.FindObjectsOfTypeAll<Transform>()
            .FirstOrDefault(t => t.name == name && t.gameObject.scene.IsValid());

        // Walk at a steady pace through markers, turning smoothly toward the way ahead.
        private IEnumerator Walk(params string[] markers)
        {
            foreach (var name in markers)
            {
                var target = Marker(name);
                for (int guard = 0; target != null && guard < Fps * 30; guard++)
                {
                    Vector3 to = Vector3.ProjectOnPlane(target.position - walker.transform.position, Vector3.up);
                    if (to.magnitude < .2f) break;
                    walker.transform.rotation = Quaternion.RotateTowards(walker.transform.rotation, Quaternion.LookRotation(to.normalized), 120f / Fps);
                    body.Move(Vector3.ClampMagnitude(to, 2f / Fps) + Vector3.down * .06f);
                    yield return null;
                }
            }
        }

        private IEnumerator Face(Transform target, float seconds)
        {
            for (float t = 0; target != null && t < seconds; t += 1f / Fps)
            {
                Vector3 to = Vector3.ProjectOnPlane(target.position - walker.transform.position, Vector3.up);
                if (to.sqrMagnitude > .01f)
                    walker.transform.rotation = Quaternion.RotateTowards(walker.transform.rotation, Quaternion.LookRotation(to.normalized), 90f / Fps);
                yield return null;
            }
        }

        private IEnumerator Lamp(float hold, bool duringTransition = false)
        {
            if (!duringTransition)
                yield return Settle();
            yield return Wait(hold);
            var before = story.Current;
            if (smoke)
            {
                bool click = before == MillInteriorStory.Beat.ReturnSecond;
                bool pad = before == MillInteriorStory.Beat.ReturnThird;
                bool wasTransitioning = story.Transitioning;
                if (click)
                    yield return ClickAction();
                else if (pad)
                {
                    var controller = InputSystem.AddDevice<Gamepad>();
                    InputSystem.QueueStateEvent(controller, new GamepadState().WithButton(GamepadButton.East));
                    yield return null;
                    yield return null;
                    InputSystem.QueueStateEvent(controller, new GamepadState());
                    yield return null;
                    InputSystem.RemoveDevice(controller);
                }
                else
                    yield return TapKey(Key.Q);
                yield return Settle();
                string control = click ? "mouse click" : pad ? "gamepad B" : "Q";
                if (!Check(story.Current == before + 1, $"Single {control} did not advance the lamp from {before} (current: {story.Current})."))
                    yield break;
                Debug.Log($"STARQUEST LAMP VERIFIED: one {control} advanced {before} -> {story.Current}, during transition: {wasTransitioning}.");
            }
            else if (!Check(story.UseLamp(true), $"The lamp was rejected at {story.Current}."))
                yield break;
            yield return Wait(.5f);
            yield return Settle();
            yield return Wait(1.5f);
        }

        private IEnumerator PullWedge()
        {
            yield return Settle();
            yield return Wait(4f);
            var wedge = Marker("JammedWedge");
            if (!Check(!story.Interact(walker.transform.position, .5f), "Confirmation bypassed pulling the wedge."))
                yield break;
            CaptureCheck("07-service-wedge");
            var renderer = wedge.GetComponentInChildren<Renderer>();
            Vector3 start = renderer != null ? renderer.bounds.center : wedge.position;
            Vector3 pull = Vector3.ProjectOnPlane(Camera.main.transform.right, Vector3.up).normalized;
            Vector3 end = start + pull * wedge.lossyScale.y;
            IEnumerator Pointer(Vector3 at, bool down)
            {
                var state = new MouseState { position = (Vector2)Camera.main.WorldToScreenPoint(at) };
                InputSystem.QueueStateEvent(testMouse, state.WithButton(MouseButton.Left, down));
                yield return null;
                yield return null;
            }
            yield return Pointer(start, false);
            yield return Pointer(start, true);
            if (!Check(hands.Holding, "The desktop pointer did not pick up the visible wedge."))
                yield break;
            for (int i = 1; i <= 30; i++)
                yield return Pointer(Vector3.Lerp(start, end, i / 30f), true);
            CaptureCheck("08-service-wedge-pull");
            yield return Pointer(end, false);
            if (!Check(!wedge.gameObject.activeSelf, "Pointer pull did not remove the wedge."))
                yield break;
            Debug.Log("STARQUEST WEDGE VERIFIED: pointer grabbed and pulled the wedge at the exterior hatch.");
            yield return Wait(1.5f);
        }

        private IEnumerator Act(float before, float after)
        {
            yield return Settle();
            yield return Wait(before);
            var step = story.Current;
            if (step == MillInteriorStory.Beat.AlignBearing && story.BearingLanding != null)
            {
                yield return Walk(story.BearingLanding.name);
                walker.MoveTo(story.BearingLanding, story.Target);
            }
            else if (step == MillInteriorStory.Beat.RaiseFlag)
            {
                yield return Walk(story.Target.name);
                walker.MoveTo(story.Target, story.RepairBench);
            }
            else if (step != MillInteriorStory.Beat.InsertKey && story.Target != null && story.InInterior)
            {
                yield return Walk(story.Target.name);
                walker.MoveTo(story.Target, story.Target);
            }
            if (step == MillInteriorStory.Beat.AlignBearing)
            {
                yield return HoldKey(Key.RightArrow, 3f, true);
                if (!Check(hands.RepairReady, "The bearing move did not reach the green mark.")) yield break;
                yield return TapKey(Key.E);
                if (!Check(story.Current == MillInteriorStory.Beat.InsertKey, "Bearing slide input failed.")) yield break;
                yield return Wait(after);
                yield break;
            }
            if (step == MillInteriorStory.Beat.InsertKey)
            {
                yield return TapKey(Key.E);
                yield return HoldKey(Key.UpArrow, .65f);
                yield return HoldKey(Key.RightArrow, 1.65f);
                yield return HoldKey(Key.DownArrow, 2f, true);
                if (!Check(hands.RepairReady, "The positioning key did not reach its seated mark.")) yield break;
                yield return TapKey(Key.E);
                if (!Check(story.Current == MillInteriorStory.Beat.RaiseFlag, "Positioning key input failed.")) yield break;
                CaptureCheck("05-positioning-key-seated");
                yield return Wait(after);
                yield break;
            }
            if (step == MillInteriorStory.Beat.RaiseFlag)
            {
                yield return TapKey(Key.E);
                yield return HoldKey(Key.UpArrow, 2f, true);
                if (!Check(hands.RepairReady, "The flag did not reach its green latch.")) yield break;
                yield return TapKey(Key.E);
                if (!Check(story.Current == MillInteriorStory.Beat.ReturnSecond, "The physical flag hoist did not lock.")) yield break;
                CaptureCheck("06-service-flag-raised");
                yield return Wait(after);
                yield break;
            }
            if (!Check(story.Interact(walker.transform.position, .5f), $"The expected action failed at {step}."))
                yield break;
            yield return Wait(after);
        }

        private IEnumerator HoldKey(Key key, float seconds, bool stopWhenReady = false)
        {
            InputSystem.QueueStateEvent(testKeyboard, new KeyboardState(key));
            float until = Time.unscaledTime + seconds;
            do { yield return null; }
            while (Time.unscaledTime < until && (!stopWhenReady || !hands.RepairReady));
            InputSystem.QueueStateEvent(testKeyboard, new KeyboardState());
            yield return null;
        }

        private IEnumerator Play()
        {
            yield return Wait(1.5f);
            CaptureCheck("00-opening-bridge-installed");
            yield return TapE();
            if (!Check(story.Current == MillInteriorStory.Beat.Alert, "E removed the opening span without grabbing it."))
                yield break;
            yield return RemoveOpeningSpan();
            if (!Check(story.Current == MillInteriorStory.Beat.ShrinkFirst, "Dragging the opening span away did not cause the bridge to fall."))
                yield break;
            CaptureCheck("00-opening-bridge-missing");
            if (smoke)
                yield return CaptureTitle(1, "01-opening-title");
            else
                yield return Wait(2f);
            yield return Settle();                                   // the warning after the span falls
            yield return Lamp(5f);                                   // Ines: follow the lamp
            CaptureCheck("00-first-street-arrival");
            // Review: find all twelve star shards first, so the recording shows the city lighting up.
            var life = FindFirstObjectByType<MillCityLife>();
            if (life != null)
            {
                foreach (var star in life.Shards)
                {
                    if (!star.gameObject.activeSelf) continue;
                    var spot = new GameObject("shard stand").transform;
                    spot.position = star.position - Vector3.up * 1f;
                    walker.MoveTo(spot, star);
                    Destroy(spot.gameObject);
                    for (int g = 0; g < 20 && star.gameObject.activeSelf; g++) yield return null;
                }
                yield return Settle();                                 // the celebration flyover
                yield return Wait(1.5f);
                walker.MoveTo(Marker("SQ_Spawn"), Marker("SQ_Look"));
                yield return Wait(.5f);
            }
            yield return Walk("SQ_Probe_Street", "SQ_Probe_Stair", "SQ_Probe_Landing", "SQ_Probe_Turn", "SQ_PathBridgeTurn");
            yield return Walk(story.Target.name);
            yield return TapE();                                    // inspect the gap
            if (!Check(story.Current == MillInteriorStory.Beat.ReturnFirst, "A single E did not inspect the bridge."))
                yield break;
            Debug.Log("STARQUEST INPUT VERIFIED: the opening span required a drag, and one E inspected the bridge.");
            yield return Lamp(smoke ? 0f : 3f, duringTransition: smoke);
            yield return FitBridge();
            yield return Lamp(3f);
            yield return Act(2f, 1.5f); yield return Act(1f, 1.5f); yield return Act(1f, 3f);   // bearing, key, flag
            yield return Lamp(3f);
            yield return PullWedge(); yield return Act(1f, 3f);    // wedge, hatch: the mill starts
            yield return Lamp(4f);
            yield return Settle();
            for (int tries = 0; tries < Fps * 20 && story.Current == MillInteriorStory.Beat.Calibrate; tries++)
            {
                if (story.Target != null && tries == 0) { yield return Walk(story.Target.name); walker.MoveTo(story.Target, story.Target); }
                story.Interact(walker.transform.position, .5f);
                yield return null;
            }
            yield return Wait(2f);
            yield return Act(1f, 3f);                                // the roof hoist
            yield return Face(Marker("Plate desk view"), 2f);
            yield return Act(2f, 3f);                                // compare the plates
            yield return Lamp(2f);
            yield return Act(4f, 3f);                                // fit the lens
            yield return Lamp(4f);                                   // enlarge: above the Earth
            yield return Wait(4f);
            if (!Check(story.Flick(new Vector2(140, 0), true), $"The asteroid impact was rejected at {story.Current}."))
                yield break;
            if (smoke)
            {
                yield return CaptureTitle(10, "05-closing-title");
                bool click = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-starquestClickReplay") >= 0;
                if (click)
                    yield return ClickAction();
                else
                    yield return TapKey(Key.R);
                replayVerified = Check(story.Current == MillInteriorStory.Beat.Alert && story.Departures == 0 && !story.Transitioning,
                    "Replay did not restart the campaign from the closing cutscene on the first action.");
                if (replayVerified)
                    Debug.Log($"STARQUEST REPLAY VERIFIED: one {(click ? "mouse click" : "R")} restarted from the closing cutscene.");
                yield break;
            }
            else
                yield return Wait(7f);                               // the live meteor shower
            yield return Settle();                                   // the street epilogue
            yield return Wait(4f);
        }

        private void WriteWav(string path)
        {
            int channels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2, rate = AudioSettings.outputSampleRate;
            using var stream = new BinaryWriter(File.Create(path));
            int bytes = audio.Count * 2;
            stream.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); stream.Write(36 + bytes);
            stream.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); stream.Write(16); stream.Write((short)1);
            stream.Write((short)channels); stream.Write(rate); stream.Write(rate * channels * 2); stream.Write((short)(channels * 2)); stream.Write((short)16);
            stream.Write(System.Text.Encoding.ASCII.GetBytes("data")); stream.Write(bytes);
            foreach (float sample in audio)
                stream.Write((short)Mathf.Clamp(Mathf.RoundToInt(sample * 32767f), -32768, 32767));
        }
    }
}
