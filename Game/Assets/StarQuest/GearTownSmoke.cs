using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;

namespace StarQuest
{
    public sealed partial class GearTownCampaign
    {
        static readonly bool SmokeRequested = Array.IndexOf(Environment.GetCommandLineArgs(), "-starquest-smoke") >= 0;

        IEnumerator VerifyFlow()
        {
            yield return null;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-starquest-menu-proof") >= 0)
            {
                desktop = false;
                bool passed = VerifySurveyMenu();
                Enter(Beat.Inspect, false);
                passed = passed && VerifyPauseControls(false);
                desktop = true;
                passed = passed && VerifyPauseControls(true);
                if (passed) Debug.Log("STARQUEST SIDE MENU PASS: seated world anchors, eye/head hover, right confirmation, left and tracking-loss rejection, desktop/controller choices, survey orbit and return.");
                Application.Quit(passed ? 0 : 21);
                yield break;
            }
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-starquest-title-proof") >= 0)
            {
                foreach (int shot in new[] { 1, 10 })
                {
                    if (shot == 10) Enter(Beat.Victory, true);
                    PlayFilm(shot);
                    float deadline = Time.realtimeSinceStartup + 30;
                    while (cinema.Active && cinema.ReadableTitle != shot && Time.realtimeSinceStartup < deadline)
                    {
                        cinema.Step(false);
                        yield return null;
                    }
                    if (!CaptureCompositeTitle(shot)) { Application.Quit(21); yield break; }
                    cinema.Stop();
                }
                Application.Quit();
                yield break;
            }
            sampleSmokeFrames = true;
            PlayFilm(1);
            if (!cinema.Active || TryStartBeatVoice())
            {
                Debug.LogError("STARQUEST SMOKE: opening film must take precedence over the queued Mandarin line.");
                Application.Quit(6);
                yield break;
            }
            float decodeDeadline = Time.unscaledTime + 8f;
            while (cinema.Active && !cinema.LiveScenePlaying && Time.unscaledTime < decodeDeadline)
            {
                cinema.Step(false);
                yield return null;
            }
            if (!cinema.LiveScenePlaying)
            {
                Debug.LogError("STARQUEST SMOKE: opening did not start in the rendered workshop.");
                Application.Quit(7);
                yield break;
            }
            while (cinema.Active && Time.realtimeSinceStartup < 30f)
            {
                WarmNextVoice();
                cinema.Step(false);
                yield return null;
            }
            if (cinema.Active)
            {
                Debug.LogError("STARQUEST OPENING: the film was still active 30 seconds after player startup.");
                Application.Quit(18);
                yield break;
            }
            if (!TryStartBeatVoice() || TryStartBeatVoice())
            {
                Debug.LogError("STARQUEST SMOKE: the Mandarin cue must start exactly once after the film.");
                Application.Quit(8);
                yield break;
            }
            Debug.Log("STARQUEST MEDIA PASS: live workshop opening; Mandarin resumed once when the scene closed.");
            var firstGrip = FrameAt(lampGrip.position, true);
            firstGrip.Left = DesktopPalm;
            firstGrip.LeftTracked = true;
            Tick(firstGrip);
            firstGrip.Held = firstGrip.Press = true;
            Tick(firstGrip);
            float graspAt = Time.realtimeSinceStartup;
            var firstAim = FrameAt(DesktopPalm, true);
            firstAim.Held = firstAim.LeftTracked = true;
            firstAim.Left = DesktopPalm;
            float feedbackAt = -1;
            bool checkedMuzzle = false;
            while (HoldingLamp && fadeStart < 0 && Time.realtimeSinceStartup < 30f)
            {
                Tick(firstAim, Mathf.Min(.1f,Time.unscaledDeltaTime));
                if (!checkedMuzzle)
                {
                    checkedMuzzle = true;
                    var beam = new Ray(beamAxis.position, BeamForward());
                    float depth = Vector3.Dot(DesktopPalm - beam.origin, beam.direction);
                    float miss = Vector3.Distance(DesktopPalm, beam.GetPoint(depth));
                    if (depth < .07f || depth > .65f || miss > .002f)
                    {
                        Debug.LogError($"STARQUEST OPENING: cursor on palm missed its physical target, muzzle depth {depth:F3}m, lateral error {miss:F3}m.");
                        Application.Quit(18);
                        yield break;
                    }
                    Debug.Log($"STARQUEST AIM PASS: muzzle depth {depth:F3}m, lateral error {miss:F3}m.");
                }
                if (feedbackAt < 0 && palmChargeArc.enabled) feedbackAt = Time.realtimeSinceStartup;
                yield return null;
            }
            if (fadeStart < 0 || feedbackAt < 0 || Time.realtimeSinceStartup >= 30f)
            {
                Debug.LogError("STARQUEST OPENING: the normal film, grip and first three-second palm charge exceeded the startup budget or failed.");
                Application.Quit(18);
                yield break;
            }
            Debug.Log($"STARQUEST OPENING PASS: from player startup, grasp {graspAt:F2}s, first palm feedback {feedbackAt:F2}s, full charge {Time.realtimeSinceStartup:F2}s.");
            sampleSmokeFrames = false;
            if (!loggedOpeningGrip || frameSamples == 0 || warmVoice == null)
            {
                Debug.LogError("STARQUEST TIMINGS: missing cold opening measurements or next voice request.");
                Application.Quit(20);
                yield break;
            }
            var previousRequest = warmVoice;
            WarmNextVoice();
            bool reusedRequest = ReferenceEquals(warmVoice, previousRequest);
            ResetRun();
            float voiceDeadline = Time.realtimeSinceStartup + 8f;
            while (!previousRequest.isDone && Time.realtimeSinceStartup < voiceDeadline) yield return null;
            if (!previousRequest.isDone || !reusedRequest || warmVoiceBeat != -1 || voice.clip == null || voice.clip.name != VoiceCues[0])
            {
                Debug.LogError("STARQUEST WARMUP: restart must invalidate the old request and preserve the actual opening line.");
                Application.Quit(20);
                yield break;
            }
            WarmNextVoice();
            Enter(Beat.Inspect, false);
            voiceDeadline = Time.realtimeSinceStartup + 8f;
            while (!TryStartBeatVoice() && Time.realtimeSinceStartup < voiceDeadline) yield return null;
            if (voice.clip == null || voice.clip.name != VoiceCues[(int)Beat.Inspect] || waitingForCurrentVoice ||
                warmVoice != null || TryStartBeatVoice())
            {
                Debug.LogError("STARQUEST WARMUP: the current beat must consume its own warmed line exactly once.");
                Application.Quit(20);
                yield break;
            }
            Debug.Log("STARQUEST WARMUP PASS: one voice request, invalidated on replay and consumed only by the matching beat.");
            HandlePause(new ActionFrame { Desktop=true, Tracked=true, Restart=true });
            HandlePause(new ActionFrame { Desktop=true, Tracked=true });
            var confirm = FrameAt(pauseRows[2].transform.position,true);
            confirm.Press = confirm.Held = true;
            HandlePause(confirm);
            if (paused || current!=Beat.EnterA || !cinema.Active || cinema.Shot!=1 || gripArmed || repaired || running)
            {
                Debug.LogError("STARQUEST MENU: confirmed return did not open a clean story film.");
                Application.Quit(21); yield break;
            }
            ResetRun();
            var scenery = new[] { Beat.EnterA,Beat.Inspect,Beat.ReturnA,Beat.FitBridge,Beat.Align,
                Beat.EnterC,Beat.EnterD,Beat.ReturnD,Beat.Asteroid,Beat.Victory };
            for (int shot = 1; shot <= 10; shot++)
            {
                repaired = shot >= 5;
                livingTown?.SetBridgeOpen(repaired);
                running = shot >= 6;
                Enter(scenery[shot-1],true);
                PlayFilm(shot);
                decodeDeadline = Time.realtimeSinceStartup + 13f;
                while (cinema.Active && !cinema.LiveScenePlaying && Time.realtimeSinceStartup < decodeDeadline)
                {
                    cinema.Step(false);
                    yield return null;
                }
                Quaternion entryView = view.transform.rotation;
                AdvanceScenic(default,.10f);
                if (!cinema.LiveScenePlaying || !VerifyScenicDirections(shot))
                {
                    Debug.LogError($"STARQUEST MEDIA: shot {shot:00} failed its spatial scene check.");
                    Application.Quit(13);
                    yield break;
                }
                if (shot == 1)
                {
                    view.transform.rotation = entryView;
                    float titleDeadline = Time.realtimeSinceStartup+5f;
                    while (cinema.Active && cinema.ReadableTitle!=1 && Time.realtimeSinceStartup<titleDeadline)
                    {
                        cinema.Step(false);
                        yield return null;
                    }
                    if (cinema.ReadableTitle!=1 || view.transform.rotation!=entryView)
                    {
                        Debug.LogError("STARQUEST TITLE: the opening title did not settle at the fixed eye.");
                        Application.Quit(21); yield break;
                    }
                    if (!CaptureCompositeTitle(1)) { Application.Quit(21); yield break; }
                    if (!VerifyScenicMouse()) { Application.Quit(10); yield break; }
                    PlayFilm(1);
                }
                float finishBy=Time.realtimeSinceStartup+18f;
                long firstFrame=-1,lastFrame=-1;
                float lastMovieTime=0f;
                bool routed=false;
                bool visibleAtEye=false;
                while(cinema.Active && Time.realtimeSinceStartup<finishBy)
                {
                    cinema.Step(false);
                    if(cinema.FilmProjected && cinema.FilmAudioRouted)
                    {
                        if(firstFrame<0) firstFrame=cinema.FilmFrame;
                        lastFrame=cinema.FilmFrame;
                        lastMovieTime=cinema.LiveTime;
                        routed=true;
                        if(!visibleAtEye && lastMovieTime>1.25f)
                        {
                            if (!VerifyFilmCoverage(shot))
                            {
                                Application.Quit(25);
                                yield break;
                            }
                            CaptureSmoke($"OriginalFilm{shot:00}");
                            visibleAtEye=true;
                        }
                    }
                    yield return null;
                }
                if(cinema.Active || !routed || !visibleAtEye || lastMovieTime<9f || lastFrame-firstFrame<100)
                {
                    Debug.LogError($"STARQUEST ORIGINAL {shot:00} playback failed: frames {firstFrame}..{lastFrame}, {lastMovieTime:F2}s.");
                    Application.Quit(24);
                    yield break;
                }
                Debug.Log($"STARQUEST ORIGINAL PASS {shot:00}: frames {firstFrame}..{lastFrame}, {lastMovieTime:F2}s on glass, original audio routed.");
                cinema.Stop();
                EndScenicBeat();
                yield return null;
            }
            ResetRun();
            var fixedEye = view.transform.position;
            for (int input = 0; input < 2; input++)
            {
                bool pointer = input == 1;
                for (int i = 0; i < (int)Beat.Victory; i++)
                {
                    WarmNextVoice();
                    int crossing = ScaleCrossing(Place((Beat)i), Place((Beat)i + 1));
                    Transform landmark = crossing > 0 ? ScaleLandmark(crossing) : null;
                    Vector3 localLandmark = landmark == null ? Vector3.zero : city.InverseTransformPoint(landmark.position);
                    float departureScale = city.lossyScale.x;
                    if (!VerifyAction((Beat)i, pointer)) { Application.Quit(2); yield break; }
                    if (fadeStart >= 0)
                    {
                        yield return new WaitForSecondsRealtime(.4f);
                        Tick(new ActionFrame { Tracked = true, Desktop = pointer });
                    }
                    float scale = Place(current) is > 0 and < 5 ? 1f : .01f;
                    if (landmark != null)
                    {
                        Tick(FrameAt(view.transform.position - seatedForward, pointer), .016f);
                        float ratio = city.lossyScale.x / departureScale;
                        if (arrivalStation != crossing || !scaleWitness.enabled ||
                            (Mathf.Abs(ratio - 100f) > .002f && Mathf.Abs(ratio - .01f) > .0001f) ||
                            Vector3.Distance(localLandmark, city.InverseTransformPoint(landmark.position)) > .002f ||
                            !VerifyScaleCueAnchor(crossing, current, pointer))
                        {
                            Debug.LogError($"STARQUEST SCALE: {current} failed to match the same physical landmark across scales.");
                            Application.Quit(19);
                            yield break;
                        }
                        if (pointer && current == Beat.Align) CaptureSmoke("BearingLandmarkArrival");
                        Tick(FrameAt(view.transform.position - seatedForward, pointer), 1.7f);
                        if (scaleWitness.enabled)
                        {
                            Debug.LogError($"STARQUEST SCALE: the arrival mark at {current} did not clear.");
                            Application.Quit(19);
                            yield break;
                        }
                    }
                    if (current != (Beat)i + 1 || view.transform.position != fixedEye ||
                        Place(current) != 5 && Mathf.Abs(CurrentScale - scale) > .0001f)
                    {
                        Debug.LogError($"STARQUEST SMOKE failed after {(Beat)i}: {current}, scale {CurrentScale}, desktop {pointer}");
                        Application.Quit(3);
                        yield break;
                    }
                    if (pointer && current is Beat.Inspect or Beat.Align or Beat.Dock or Beat.Photo)
                    {
                        Vector3 mark = view.WorldToViewportPoint(StationWorkpiece(Place(current)).position);
                        if (mark.z <= view.nearClipPlane || mark.x < .05f || mark.x > .95f || mark.y < .08f || mark.y > .9f)
                        {
                            Debug.LogError($"STARQUEST SMOKE: initial view at {current} cropped the control ({mark}).");
                            Application.Quit(9);
                            yield break;
                        }
                    }
                    if (current == Beat.Dock && !VerifyDockGeometry())
                    {
                        Application.Quit(14);
                        yield break;
                    }
                    if (current == Beat.Photo && lens.gameObject.activeInHierarchy ||
                        current == Beat.Lens && !lens.gameObject.activeInHierarchy)
                    {
                        Debug.LogError("STARQUEST SMOKE: the short objective must leave the comparison plates clear until pickup.");
                        Application.Quit(14);
                        yield break;
                    }
                    if (current == Beat.EnterC && !VerifyTransmission(pointer))
                    {
                        Application.Quit(17);
                        yield break;
                    }
                    if (pointer && current is Beat.Inspect or Beat.Align or Beat.OpenHatch or Beat.Wedge or Beat.Dock
                        or Beat.Photo or Beat.Asteroid or Beat.Victory) CaptureSmoke(current.ToString());
                    yield return null;
                }
                if (asteroid.gameObject.activeSelf || !meteors.gameObject.activeSelf)
                {
                    Debug.LogError("STARQUEST SMOKE missing meteor state.");
                    Application.Quit(4);
                    yield break;
                }
                Tick(new ActionFrame { Tracked = true, Desktop = pointer, Press = true, Restart = true });
                if (current != Beat.Victory || CanReplay)
                {
                    Debug.LogError("STARQUEST MEDIA: replay escaped the meteor ending before its film.");
                    Application.Quit(15);
                    yield break;
                }
                float endingDeadline = Time.realtimeSinceStartup + 23f;
                while (cinema.ReadableTitle != 10 && Time.realtimeSinceStartup < endingDeadline)
                {
                    TryStartBeatVoice();
                    TryStartEnding();
                    if (cinema.Active) cinema.Step(false);
                    yield return null;
                }
                if (cinema.ReadableTitle != 10 || cinema.Shot != 10 || !cinema.LiveScenePlaying || CanReplay)
                {
                    Debug.LogError("STARQUEST MEDIA: the meteor ending never reached its closing title in the town.");
                    Application.Quit(16);
                    yield break;
                }
                if (pointer)
                {
                    if (!CaptureCompositeTitle(10)) { Application.Quit(21); yield break; }
                    float closeDeadline = Time.realtimeSinceStartup + 10f;
                    while (cinema.Active && Time.realtimeSinceStartup < closeDeadline)
                    {
                        cinema.Step(false);
                        yield return null;
                    }
                }
                else cinema.Step(true);
                if (!CanReplay)
                {
                    Debug.LogError("STARQUEST MEDIA: replay stayed closed after the closing film.");
                    Application.Quit(18);
                    yield break;
                }
                Debug.Log($"STARQUEST MEDIA PASS: closing StarQuest title reached; ending protected before replay ({(pointer ? "mouse" : "hands")}).");
                Tick(new ActionFrame { Tracked = true, Desktop = pointer, Restart = true });
                if (current != Beat.EnterA || running || lampHeld || repaired || gripArmed || !cinema.Active || cinema.Shot != 1)
                {
                    Debug.LogError("STARQUEST SMOKE incomplete replay reset.");
                    Application.Quit(5);
                    yield break;
                }
                cinema.Stop();
                Debug.Log($"STARQUEST SMOKE PASS: {(pointer ? "Windows grab and mouse ray" : "Space Pro-shaped tracked input")} all 23 beats; four stations; fixed eye; .01 and 1.00 scale; replay.");
            }
            yield return null;
            Application.Quit();
        }

        bool VerifyScenicDirections(int shot)
        {
            if (!cinema.FilmProjected)
                return SmokeFailure("The normal story did not show the decoded film",current,true);
            Vector3 eye = view.transform.position;
            Quaternion orientation = view.transform.rotation;
            float yaw = orientation.eulerAngles.y;
            var directions = new[] { (0f,0f,"front"), (0f,90f,"right"), (0f,180f,"rear"),
                (0f,-90f,"left"), (-72f,0f,"up"), (72f,0f,"down") };
            try
            {
                foreach (var (pitch, offset, label) in directions)
                {
                    view.transform.rotation = Quaternion.Euler(pitch, yaw + offset, 0);
                    var pixels = CinemaPixels();
                    if (System.Array.TrueForAll(pixels,pixel => pixel.r < 8 && pixel.g < 8 && pixel.b < 8))
                        return SmokeFailure($"Shot {shot:00} rendered black toward {label}",current,true);
                    if (shot is 1 or 2 or 8 or 9 or 10) CaptureSmoke($"Live{shot:00}-{label}");
                }
                view.transform.rotation = orientation;
                view.transform.rotation = Quaternion.Euler(0f, yaw + 180f, 0f);
                Color32[] before = CinemaPixels();
                view.transform.position = eye + orientation*Vector3.right*.17f;
                float movement = PixelDifference(before,CinemaPixels());

                if (shot is 1 or 2 or 8 or 9 or 10) CaptureSmoke($"Live{shot:00}-side-step");
                Debug.Log($"STARQUEST SCENIC PASS: {shot:00}, six look directions, 17cm probe, RGB change {movement:F2}.");
            }
            finally { view.transform.SetPositionAndRotation(eye,orientation); }
            return true;
        }

        bool VerifyDockGeometry()
        {
            Transform cradle = dock.Find("Two-post optical cradle, Tripo");
            if (cradle == null) return SmokeFailure("The optical cradle is missing", current, true);
            bool visible = false;
            foreach (var surface in dock.GetComponentsInChildren<Renderer>(true))
            {
                if (!surface.enabled) continue;
                if (surface.transform.IsChildOf(cradle)) visible = true;
                else if (!surface.transform.IsChildOf(ring))
                    return SmokeFailure("An obsolete dock mesh still overlaps the authored optical cradle", current, true);
            }
            return visible || SmokeFailure("The optical cradle has no enabled drawing surface", current, true);
        }

        bool VerifyTransmission(bool pointer)
        {
            if (!running || wheelSpeed != 0 || wheelDegrees != 0)
                return SmokeFailure("The drive must start from rest when the hatch latches", current, pointer);
            AdvanceTransmission(.1f);
            float initialSpeed = wheelSpeed;
            AdvanceTransmission(.1f);
            float flywheelAngle = Quaternion.Angle(initial[flywheel].Rotation, flywheel.localRotation);
            float pinionAngle = Quaternion.Angle(initial[pinion].Rotation, pinion.localRotation);
            float driveAngle = Quaternion.Angle(initial[drive].Rotation, drive.localRotation);
            if (initialSpeed <= 0 || wheelSpeed <= initialSpeed || flywheelAngle < 1f ||
                Mathf.Abs(flywheelAngle - pinionAngle) > .03f || Mathf.Abs(flywheelAngle - 5f * driveAngle) > .1f)
                return SmokeFailure("Transmission must accelerate with the flywheel and pinion at a 5:1 drive ratio", current, pointer);
            Debug.Log("STARQUEST MOTION PASS: the flywheel accelerated from rest with the 5:1 drive ratio.");
            return true;
        }

        bool VerifyBridgeCradleClearance(Transform grip, bool pointer)
        {
            if (bridgeCradle == null || !bridgeCradle.gameObject.activeSelf)
                return SmokeFailure("The spare bridge is missing its cradle", current, pointer);
            Bounds tray = new Bounds(grip.position, Vector3.zero);
            foreach (var surface in bridgeCradle.GetComponentsInChildren<Renderer>()) tray.Encapsulate(surface.bounds);
            foreach (var surface in bridge.GetComponentsInChildren<Renderer>())
                if (surface.enabled) tray.Encapsulate(surface.bounds);
            Bounds plinth = Node(city, "Site_Quays_And_Ground").GetComponent<Renderer>().bounds;
            float seatGap = Vector3.Distance(grip.position, DropMarker(bridge));
            if (Mathf.Abs(tray.min.y - plinth.max.y) > .006f || seatGap < .16f || seatGap > .32f ||
                Vector3.Distance(grip.position, seatedEye) > .62f || Vector3.Distance(DropMarker(bridge), seatedEye) > .64f)
                return SmokeFailure($"The quay workstand is outside the seated workspace (gap {seatGap:F3}, foot {tray.min.y:F3}, quay {plinth.max.y:F3})", current, pointer);
            return true;
        }

        bool VerifyScenicMouse()
        {
            if (!cinema.LiveScenePlaying || !cinema.FilmProjected)
                return SmokeFailure("The projected film must remain visible while the title plays",current,true);
            if (desktopToolsCamera != null && desktopToolsCamera.enabled)
                return SmokeFailure("The gameplay tools are still visible over the film", current, true);
            if (scaleWitness.enabled)
                return SmokeFailure("The scale landmark is visible over the film", current, true);
            if (stationLight.enabled)
                return SmokeFailure("The workshop task light remained on during a film", current, true);

            Quaternion forward = view.transform.rotation;
            Vector3 fixedPosition = view.transform.position;
            Color32[] straight = CinemaPixels();
            CaptureSmoke("WorkshopScenicCenter");
            var originalMouse = Mouse.current;
            var probeMouse = InputSystem.AddDevice<Mouse>();
            try
            {
                var drag = new MouseState { delta = new Vector2(190f, 0) }.WithButton(MouseButton.Right);
                InputState.Change(probeMouse, drag);
                probeMouse.MakeCurrent();
                cinema.Step(DesktopFrame().Press);
            }
            finally
            {
                InputSystem.RemoveDevice(probeMouse);
                originalMouse?.MakeCurrent();
            }
            if (!cinema.LiveScenePlaying)
                return SmokeFailure("Dragging with the mouse skipped the film", current, true);
            Color32[] turned = CinemaPixels();
            CaptureSmoke("WorkshopScenicTurn");
            float delta = PixelDifference(straight, turned);
            if (view.transform.position != fixedPosition || Quaternion.Angle(view.transform.rotation, forward) < 30f || delta < 4f)
                return SmokeFailure($"Turning must reveal the actual room from the fixed eye (RGB difference {delta:F1})", current, true);

            cinema.Stop();
            if (Quaternion.Angle(view.transform.localRotation, Quaternion.Euler(preFilmPitch,preFilmYaw,0)) > .05f ||
                view.transform.position != fixedPosition)
                return SmokeFailure("Closing the film did not restore the desktop view", current, true);
            Debug.Log($"STARQUEST MEDIA PASS: desktop yaw reveals the actual workshop (RGB difference {delta:F1}); game view restored.");
            return true;
        }

        static float PixelDifference(Color32[] a, Color32[] b)
        {
            float delta=0;
            for (int i=0;i<a.Length;i++)
                delta += Mathf.Abs(a[i].r-b[i].r)+Mathf.Abs(a[i].g-b[i].g)+Mathf.Abs(a[i].b-b[i].b);
            return delta/(a.Length*3f);
        }

        bool VerifyFilmCoverage(int shot)
        {
            Material film = cinema.Dome.GetComponent<Renderer>().sharedMaterial;
            Texture decoded = film.mainTexture;
            Quaternion rotation = view.transform.rotation;
            var cameraData = view.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            bool postProcessing = cameraData != null && cameraData.renderPostProcessing;
            int filmLayer = cinema.Dome.gameObject.layer;
            int mask = view.cullingMask;
            var flags = view.clearFlags;
            Color background = view.backgroundColor;

            float forward = 0f;
            var rays = new[] { (0f, 0f), (-89f, 0f), (89f, 0f),
                (0f, -89f), (0f, 89f), (98f, 0f), (180f, 0f) };
            try
            {
                // Isolate projection opacity from sky brightness and the town's local grade.
                if (cameraData != null) cameraData.renderPostProcessing = false;
                cinema.Dome.gameObject.layer = 30;
                view.cullingMask = 1 << 30;
                view.clearFlags = CameraClearFlags.SolidColor;
                view.backgroundColor = Color.black;
                foreach (var (yaw, pitch) in rays)
                {
                    view.transform.rotation = cinema.Dome.rotation * Quaternion.Euler(pitch, yaw, 0);
                    film.mainTexture = Texture2D.whiteTexture;
                    var white = CinemaPixels();
                    film.mainTexture = Texture2D.blackTexture;
                    var black = CinemaPixels();
                    float response = 0f;
                    for (int y = 34; y < 38; y++)
                        for (int x = 62; x < 66; x++)
                            response += (white[y*128+x].r - black[y*128+x].r) / 16f;
                    if (yaw == 0f && pitch == 0f) forward = response;
                    float ratio = response / Mathf.Max(1f, forward);
                    Debug.Log($"STARQUEST FILM COVERAGE {shot:00} yaw={yaw} pitch={pitch} ratio={ratio:F3}");
                    bool valid = yaw == 180f ? ratio < .03f :
                        yaw == 98f ? ratio > .06f && ratio < .94f : ratio > .93f;
                    if (forward < 60f || !valid)
                        return SmokeFailure($"Film {shot:00} coverage at ({yaw}, {pitch}): {ratio:F3}, front {forward:F1}",current,true);
                }
                Debug.Log($"STARQUEST HEMISPHERE PASS {shot:00}: front, left, right, ceiling, floor, rear blend and rear clear.");
                return true;
            }
            finally
            {
                view.clearFlags = flags;
                view.backgroundColor = background;
                view.cullingMask = mask;
                cinema.Dome.gameObject.layer = filmLayer;
                if (cameraData != null) cameraData.renderPostProcessing = postProcessing;
                film.mainTexture = decoded;
                view.transform.rotation = rotation;
            }
        }

        Color32[] CinemaPixels()
        {
            var previous = RenderTexture.active;
            var buffer = RenderTexture.GetTemporary(128, 72, 24);
            var image = new Texture2D(128, 72, TextureFormat.RGB24, false);
            try
            {
                RenderPipeline.SubmitRenderRequest(view, new RenderPipeline.StandardRequest { destination = buffer });
                RenderTexture.active = buffer;
                image.ReadPixels(new Rect(0, 0, 128, 72), 0, 0);
                return image.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(buffer);
                Destroy(image);
            }
        }

        bool VerifyAction(Beat step, bool pointer)
        {
            if (step == Beat.Key && !VerifyInterruptions(pointer)) return false;
            if (step == Beat.Calibrate)
            {
                Vector3 forward = seatedForward;
                Tick(new ActionFrame { Tracked=true, Desktop=pointer, Recenter=true });
                if (Vector3.Distance(lampGrip.position,dock.position) > .001f || !repaired || !running)
                    return SmokeFailure("Recenter lost the seated lamp or completed repairs",step,pointer);
                seatedForward=forward;
                Layout();
            }
            if (step == Beat.Inspect && !VerifyPauseControls(pointer)) return false;
            if (step == Beat.Inspect && !pointer && !VerifyResidentAttention()) return false;
            if (step == Beat.EnterA && !VerifyTabletopMap(pointer)) return false;
            if (step == Beat.Inspect && mapVault.sharedMesh != completeVault)
                return SmokeFailure("The full-scale station lost its original roof", step, pointer);
            var idle = FrameAt(view.transform.position + seatedForward, pointer);
            idle.Left = DesktopPalm;
            idle.LeftTracked = pointer;
            Tick(idle);
            if (step == Beat.Asteroid && stationLight.enabled)
                return SmokeFailure("The workshop lighting followed the player into orbit", step, pointer);
            Vector3 lightBeforeGrab = stationLight.transform.position;
            if (step == Beat.FitBridge)
            {
                if (!FitsSeat(true,.014f) || !FitsSeat(true,.018f) || FitsSeat(true,.0181f) ||
                    !FitsSeat(false,.037f) || FitsSeat(false,.0371f))
                    return SmokeFailure("Bridge seat tolerance or other mount radius changed",step,pointer);
                Quaternion saved = view.transform.rotation;
                view.transform.rotation = Quaternion.AngleAxis(28f, Vector3.up) * saved;
                UpdateTaskLight(0);
                view.transform.rotation = saved;
                if (!stationLight.enabled || stationLight.shadows != LightShadows.None ||
                    Vector3.Distance(lightBeforeGrab, stationLight.transform.position) > .0001f ||
                    Vector3.Distance(lightBeforeGrab, bridgeGrip.position) > .24f || lightBeforeGrab.y <= bridgeGrip.position.y)
                    return SmokeFailure("Bridge light must stay mounted near the grip as the player looks away", step, pointer);
            }
            if (step == Beat.EnterA)
            {
                if (pointer && !VerifyToolDepth()) return false;
                var openingFilm = Resources.Load<UnityEngine.Video.VideoClip>("StarQuestCinematics/01");
                Vector3 gripView = view.WorldToViewportPoint(lampGrip.position);
                Vector3 labelView = view.WorldToViewportPoint(partTag.transform.position);
                bool InOpeningView(Vector3 point) => point.z > view.nearClipPlane && point.x > .08f && point.x < .92f
                    && point.y > .08f && point.y < .92f;
                if (openingFilm == null || openingFilm.length + LampChargeSeconds >= 30 ||
                    !partTag.gameObject.activeInHierarchy || !InOpeningView(gripView) || !InOpeningView(labelView) ||
                    Vector3.Distance(seatedEye, lampGrip.position) > (desktop ? .55f : .66f) || !gripArmed || HoldingLamp)
                    return SmokeFailure("The opening must reveal a named reachable lamp immediately after its short film", step, pointer);
            }
            if (IsTransit(step) || step == Beat.Dock)
            {
                if (pointer && IsTransit(step))
                {
                    Vector3 mark = view.WorldToViewportPoint(DesktopPalm);
                    bool waitingForLamp = Place(step) != 0;
                    if (desktopHand == null || desktopHand.gameObject.activeInHierarchy == waitingForLamp ||
                        palmRing.enabled == waitingForLamp ||
                        mark.z <= view.nearClipPlane || mark.x < .12f || mark.x > .88f || mark.y < .16f || mark.y > .84f)
                        return SmokeFailure("Desktop palm timing or peripheral placement is incorrect", step, pointer);
                    if (step == Beat.EnterA) CaptureSmoke("LeftPalmBeforeGrab");
                }
                var f = FrameAt(lampGrip.position, pointer);
                Vector3 restingGrip = lampGrip.position;
                f.Left = DesktopPalm;
                f.LeftTracked = true;
                Tick(f, 3.1f);
                if (!graspMarker.gameObject.activeSelf)
                    return SmokeFailure("The reachable lamp grip did not light up", step, pointer);
                if (fadeStart >= 0 || HoldingLamp) return SmokeFailure("An unattended lamp started charging", step, pointer);
                f.Press = f.Held = true;
                f.LeftTracked = false;
                if (step == Beat.EnterA && !pointer)
                {
                    f.Right = restingGrip - seatedForward * .35f;
                    Tick(f);
                    if (!HoldingLamp) return SmokeFailure("Pointing and pinching did not take the opening lamp", step, pointer);
                    Cancel();
                    f.Right = restingGrip + view.transform.right * .20f;
                    Tick(f);
                    if (HoldingLamp) return SmokeFailure("An off-target pinch picked up the opening lamp", step, pointer);
                    f.Right = restingGrip;
                    f.Press = false;
                }
                Tick(f);
                if (!HoldingLamp) return SmokeFailure("Lamp did not enter the held state", step, pointer);
                if (!pointer && Vector3.Distance(f.Right, lampGrip.position) > .001f)
                    return SmokeFailure("The held lamp grip detached from the tracked pinch", step, pointer);
                if (step == Beat.EnterA && (partTag.gameObject.activeSelf || !lightBeam.enabled))
                    return SmokeFailure("The first real grasp did not replace the lamp label with its live beam", step, pointer);
                if (step == Beat.Dock)
                {
                    Tick(FrameAt(dock.position, pointer));
                    if (HoldingLamp || current != step || Vector3.Distance(lampGrip.position, restingGrip) > .001f)
                        return SmokeFailure("Interrupted docking lost the reachable lamp rest pose", step, pointer);
                    Tick(FrameAt(restingGrip, pointer));
                    f = FrameAt(restingGrip, pointer);
                    f.Press = f.Held = true;
                    Tick(f);
                    f = FrameAt(dock.position, pointer);
                    f.Release = true;
                    Tick(f);
                }
                else
                {
                    f.Press = false;
                    f.LeftTracked = false;
                    Tick(f, 3.1f);
                    if (fadeStart >= 0 || palmRing.enabled)
                        return SmokeFailure("Lamp accepted or marked an untracked palm", step, pointer);
                    if (pointer)
                    {
                        Vector3 palm = DesktopPalm;
                        f = FrameAt(palm, true);
                        f.Left = palm;
                    }
                    else
                        f.Left = beamAxis.position + BeamForward() * .22f;
                    f.LeftTracked = f.Held = true;
                    if (!pointer)
                    {
                        f.LeftPalmOpen = false;
                        Tick(f, 3.1f);
                        if (chargeSeconds != 0 || fadeStart >= 0)
                            return SmokeFailure("A closed tracked left hand charged the lamp", step, pointer);
                        f.LeftPalmOpen = true;
                        if (step == Beat.EnterA)
                        {
                            Vector3 facing = Vector3.ProjectOnPlane(seatedForward, Vector3.up).normalized;
                            Vector3 acrossChest = Vector3.Cross(facing, Vector3.up);
                            f.Left = f.Right + acrossChest * .32f;
                            Vector3 toPalm = f.Left - f.Right;
                            f.RightRotation = Quaternion.LookRotation(facing);
                            Tick(f, .2f);
                            if (chargeSeconds < .19f || !InBeam(new Ray(beamAxis.position, BeamForward()), f.Left, false))
                                return SmokeFailure("The physical lamp beam missed the palm 32 cm across at equal depth", step, pointer);
                            var assisted = f.RightRotation;
                            f.RightRotation = Quaternion.LookRotation(-toPalm);
                            Tick(f, .18f);
                            if (Mathf.Abs(chargeSeconds - .2f) > .01f)
                                return SmokeFailure("Short aim drift must pause without charging or losing progress", step, pointer);
                            Tick(f, .25f);
                            if (chargeSeconds != 0) return SmokeFailure("A sustained miss kept charging", step, pointer);
                            f.RightRotation = assisted;
                        }
                    }
                    Tick(f, .05f);
                    if (step == Beat.EnterA && (!palmChargeArc.enabled || chargeSeconds <= 0))
                        return SmokeFailure("The first aimed sample did not start real palm feedback", step, pointer);
                    for (int i = 1; i < 30; i++) Tick(f, .05f);
                    int crossing = ScaleCrossing(Place(step), Place(step + 1));
                    if (scaleWitness.enabled != (crossing > 0) || crossing > 0 &&
                        !VerifyScaleCueAnchor(crossing, step, pointer))
                        return SmokeFailure("The scale cue must mark the physical destination only on a size change", step, pointer);
                    if (pointer && step == Beat.EnterB) CaptureSmoke("BearingLandmarkDeparture");
                    if (!palmRing.enabled || !palmChargeArc.enabled || chargeSeconds < 1.4f || fadeStart >= 0)
                        return SmokeFailure("The palm must charge visibly and remain at the current stop before three seconds", step, pointer);
                    if (pointer && step == Beat.EnterA) CaptureSmoke("LeftPalmAimed");
                    f.LeftTracked = false;
                    Tick(f, .05f);
                    if (chargeSeconds != 0 || palmChargeArc.enabled || fadeStart >= 0)
                        return SmokeFailure("Loss of the target must clear the incomplete charge", step, pointer);
                    f.LeftTracked = true;
                    for (int i = 0; i < 59; i++) Tick(f, .05f);
                    if (fadeStart >= 0 || chargeSeconds < 2.9f)
                        return SmokeFailure("The uninterrupted three-second threshold was not respected", step, pointer);
                    Tick(f, .06f);
                    if (fadeStart < 0) return SmokeFailure("The fully charged lamp did not activate automatically", step, pointer);
                }
                return true;
            }
            if (step == Beat.Asteroid)
            {
                Bounds target = OrbitBounds();
                if (Mathf.Abs(target.size.magnitude) == 0 || Mathf.Abs(Mathf.Max(target.size.x, target.size.y, target.size.z) - .08f) > .002f ||
                    Vector3.Distance(target.center, Anchor(0,-.15f,.40f)) > .002f)
                    return SmokeFailure("Orbit target was not hand-sized and within seated reach",step,pointer);
                if (pointer)
                {
                    var click = FrameAt(target.center, true);
                    click.Press = true;
                    Tick(click);
                }
                else
                {
                    for (int input = 0; input < 4; input++)
                    {
                        if (input > 0) Enter(Beat.Asteroid,true);
                        ActionFrame Contact(Vector3 point)
                        {
                            var sample = new ActionFrame();
                            if (input == 0) sample.LeftPalmContact = point;
                            if (input == 1) sample.RightPalmContact = point;
                            if (input == 2) sample.LeftTipContact = point;
                            if (input == 3) sample.RightTipContact = point;
                            return sample;
                        }
                        Vector3 side = Vector3.Cross(Vector3.up,seatedForward) * .11f;
                        Tick(Contact(target.center + side + Vector3.up * .09f));
                        Tick(Contact(target.center - side + Vector3.up * .09f));
                        if (current != step) return SmokeFailure("A near miss shattered the asteroid",step,false);
                        Tick(default);
                        Tick(Contact(target.center - side));
                        Tick(Contact(target.center + side));
                        if (current != Beat.Victory) return SmokeFailure("An open-hand tap failed to shatter the asteroid",step,false);
                    }
                }
                return current == Beat.Victory || SmokeFailure("Orbit impact did not start the ending",step,pointer);
            }
            Target(out var part, out var hit, out bool fits);
            if (hit == null) return SmokeFailure("No authored grasp point", step, pointer);
            if (IsTurn(step)) return VerifyTurn(step, pointer, part);
            if (step == Beat.FitBridge && !VerifyBridgeCradleClearance(hit, pointer)) return false;
            if (step == Beat.FitBridge && !pointer && !VerifyTrackedHandLoss()) return false;
            if (pointer && step == Beat.FitBridge)
            {
                Vector3 mark = view.WorldToViewportPoint(hit.position);
                if (bridgeCradle == null || !bridgeCradle.gameObject.activeSelf || mark.z <= 0 ||
                    mark.x < .07f || mark.x > .93f || mark.y < .07f || mark.y > .88f)
                    return SmokeFailure($"The spare bridge was not presented on an in-frame cradle ({mark})", step, pointer);
                foreach (var socket in bridgeSockets)
                {
                    Vector3 seat = view.WorldToViewportPoint(socket.position);
                    if (seat.z <= view.nearClipPlane || seat.x < .06f || seat.x > .94f || seat.y < .06f || seat.y > .94f)
                        return SmokeFailure($"The bridge mortise {socket.name} is outside the entry view ({seat})", step, pointer);
                }
                CaptureSmoke("SpareBridgeCradle");
            }
            if (step is Beat.Inspect or Beat.FitBridge && !VerifyIncompleteRelease(step, pointer, part, hit))
                return false;
            var grip = FrameAt(hit.position, pointer);
            grip.Press = grip.Held = true;
            Tick(grip);
            if (held != part) return SmokeFailure("Could not grasp the selected part", step, pointer);
            if (step == Beat.FitBridge && (Vector3.Distance(stationLight.transform.position, snapPosition) > .24f ||
                Vector3.Distance(lightBeforeGrab, stationLight.transform.position) < .025f))
                return SmokeFailure("The receiving mortises did not receive the local working light", step, pointer);
            if (step is Beat.Key or Beat.CloseHatch)
            {
                Vector3 originalSeat = driveSeat.localPosition;
                Vector3 originalFlag = exteriorFlag.localPosition;
                Vector3 origin = hit.position;
                Slide(out _, out float stroke);
                var partial = FrameAt(origin + DragAxis(pointer) * (stroke * .45f), pointer);
                partial.Held = true;
                Tick(partial);
                bool responds = step == Beat.Key ? Vector3.Distance(driveSeat.localPosition, originalSeat) > .01f
                    : exteriorFlag.localPosition.y < originalFlag.y - .1f && WedgeOnTray;
                if (!responds || running || wheelDegrees != 0)
                    return SmokeFailure("The partial control stroke must move its linkage with the engine locked", step, pointer);
                partial.Tracked = false;
                Tick(partial);
                if (Vector3.Distance(originalSeat, driveSeat.localPosition) > .0001f ||
                    Vector3.Distance(originalFlag, exteriorFlag.localPosition) > .0001f)
                    return SmokeFailure("Interrupted work failed to restore the linked mechanisms", step, pointer);
                Tick(FrameAt(origin, pointer));
                Tick(grip);
            }
            Vector3 end;
            if (fits) end = snapPosition;
            else
            {
                Slide(out Vector3 axis, out float distance);
                axis = DragAxis(pointer);
                end = hit.position + axis * (distance * 1.18f);
            }
            if (step is Beat.FitBridge or Beat.Wedge)
            {
                Vector3 start = hit.position;
                for (int sample = 1; sample <= 8; sample++)
                {
                    var move = FrameAt(Vector3.Lerp(start, end, sample / 8f), pointer);
                    move.Held = true;
                    Tick(move);
                    Vector3 seen = view.WorldToViewportPoint(hit.position);
                    if (held != part || seen.z < .12f || seen.x < .08f || seen.x > .92f || seen.y < .08f || seen.y > .92f)
                        return SmokeFailure($"Seat-to-seat drag leaves the work view at {sample}/8 ({seen})", step, pointer);
                    if (pointer && sample == 4) CaptureSmoke(step + "MidTravel");
                }
                if (refit < .86f || effects.clip != latchClick)
                    return SmokeFailure("Missing physical contact before release", step, pointer);
                if (pointer) CaptureSmoke(step + "InContact");
            }
            grip = FrameAt(end,pointer);
            grip.Release = true;
            Tick(grip);
            if (step == Beat.FitBridge)
            {
                if (effects.clip != seatingClunk || effects.spatialBlend != 1f ||
                    effects.rolloffMode != AudioRolloffMode.Linear || Vector3.Distance(effects.transform.position,end) > .002f)
                    return SmokeFailure("The bridge clunk did not originate at its physical seat", step, pointer);
                bool queued = voicePending;
                voicePending = true;
                effects.volume = mechanismLevel;
                UpdateMechanismAudio(.01f);
                float firstFade = effects.volume;
                UpdateMechanismAudio(.1f);
                voicePending = queued;
                if (firstFade >= mechanismLevel || effects.volume >= firstFade ||
                    Mathf.Abs(effects.volume-mechanismLevel*.42f) > .002f)
                    return SmokeFailure("The seated clunk did not duck smoothly under story speech", step, pointer);
            }
            if (step == Beat.Flag && (!exteriorFlag.gameObject.activeSelf || running) ||
                step == Beat.Wedge && (!exteriorFlag.gameObject.activeSelf || !WedgeOnTray || running) ||
                step == Beat.CloseHatch && (exteriorFlag.gameObject.activeSelf || !running || !WedgeOnTray))
                return SmokeFailure("The inspection flag must mark the jam until the empty hatch latches", step, pointer);
            if (step == Beat.Wedge && pointer) CaptureSmoke("WedgeReleasedOnCatchTray");
            if (step == Beat.Inspect && Vector3.Distance(repair.position, repairSeat.position) > .0002f)
                return SmokeFailure("The accepted rail did not seat exactly", step, pointer);
            return true;
        }

        bool VerifyTurn(Beat step, bool pointer, Transform part)
        {
            Vector3 center = part.position;
            Vector3 axis = pointer ? -view.transform.forward : FacingTurnAxis(part);
            Vector3 radial = Vector3.ProjectOnPlane(view.transform.up, axis).normalized * TurnRadius(step);
            if (radial.sqrMagnitude < .001f)
                radial = Vector3.ProjectOnPlane(view.transform.forward, axis).normalized * TurnRadius(step);
            Vector3 face = pointer ? center : center + axis * TurnFaceDepth();
            ActionFrame AtAngle(float degrees) => FrameAt(face + Quaternion.AngleAxis(degrees, axis) * radial, pointer);
            var frame = AtAngle(0);
            if (!pointer)
            {
                frame.Press = frame.Held = true;
                frame.RightIndexTip = face;
                Tick(frame);
                if (held != null) return SmokeFailure("The hub accepted a pinch with its fingertip off the rim", step, pointer);
                Tick(AtAngle(0));
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    frame = AtAngle(0);
                    frame.Press = frame.Held = true;
                    Tick(frame);
                    if (held != part) return SmokeFailure("The fingertip did not catch the cast edge", step, pointer);
                    frame = AtAngle(30f);
                    frame.Held = true;
                    if (attempt == 0) frame.RightIndexTip += axis * .12f;
                    else frame.IndexTracked = false;
                    Tick(frame);
                    if (held != null || current != step || turnDegrees > .01f)
                        return SmokeFailure("A detached or untracked fingertip drove the wheel", step, pointer);
                    frame = AtAngle(30f);
                    frame.Held = true;
                    Tick(frame);
                    if (held != null) return SmokeFailure("Restored tracking recaught a held pinch without a new grasp", step, pointer);
                    Tick(AtAngle(0));
                }
                frame = AtAngle(0);
            }
            frame.Press = frame.Held = true;
            Tick(frame);
            if (held != part) return SmokeFailure("Did not catch the wheel rim", step, pointer);
            float goal = TurnLimit(step);
            for (int i = 1; i <= Mathf.CeilToInt(goal/30); i++)
            {
                frame = AtAngle(Mathf.Min(i * 30, goal) + .1f);
                frame.Held = true;
                Tick(frame);
                if (step == Beat.Calibrate && i == Mathf.CeilToInt(goal/30))
                {
                    if (current != Beat.EnterD || held != null)
                        return SmokeFailure("The green calibration stop failed to latch while the fingers were still on the ring", step, pointer);
                    frame.RightIndexTip += axis * .12f;
                    frame.Held = false;
                    frame.Release = true;
                    Tick(frame);
                    return current == Beat.EnterD && !lampHeld || SmokeFailure("Opening the fingers after docking lost or repeated the calibration", step, pointer);
                }
                if (current != step || Vector3.Distance(center, part.position) > .00001f)
                    return SmokeFailure("The wheel shifted or advanced before releasing it", step, pointer);
            }
            if (turnDegrees < goal - .01f || !turnFill.enabled)
                return SmokeFailure("Wheel did not accumulate the intended angle", step, pointer);
            if (Vector3.Dot(turnTrack.transform.forward, -turnAxis) < .999f || turnTrack.enabled)
                return SmokeFailure("The completed cue must line up with the wheel face", step, pointer);
            if (pointer && step is Beat.Align or Beat.Calibrate) CaptureSmoke(step + "FullTurn");
            frame.Held = false;
            frame.Release = true;
            if (!pointer) frame.RightIndexTip += axis * .12f;
            Tick(frame);
            return current == step+1 || SmokeFailure("Wheel did not latch after the ready release", step, pointer);
        }

        bool VerifyInterruptions(bool pointer)
        {
            Vector3 rest = key.position;
            Vector3 seat = driveSeat.localPosition;
            for (int mode=0;mode<3;mode++)
            {
                var grip = FrameAt(rest,pointer);
                Tick(grip);
                grip.Press=grip.Held=true;
                Tick(grip);
                var moving = FrameAt(rest+DragAxis(pointer)*.035f,pointer);
                moving.Held=true;
                Tick(moving);
                if (held!=key || Vector3.Distance(key.position,rest)<.005f)
                    return SmokeFailure("Failed to establish a partial key stroke",current,pointer);
                if (mode==0) { moving.Tracked=false; Tick(moving); }
                if (mode==1) { moving.Desktop=!pointer; moving.Release=true; Tick(moving); }
                if (mode==2)
                {
                    SuspendCampaign();
                    if (!paused) return SmokeFailure("Focus loss failed to suspend the repair",current,pointer);
                    HandlePause(new ActionFrame { Pause=true });
                }
                moving = FrameAt(rest,pointer);
                moving.Held=true;
                Tick(moving);
                if (held!=null || gripArmed || dragGuide.enabled || !repaired || running ||
                    current!=Beat.Key || Vector3.Distance(key.position,rest)>.001f ||
                    Vector3.Distance(driveSeat.localPosition,seat)>.001f)
                    return SmokeFailure("Interrupted input changed a committed repair or recaught the key",current,pointer);
            }
            return true;
        }

        bool VerifySurveyMenu()
        {
            if (current != Beat.EnterA || !CanSurvey) return SmokeFailure("Normal opening survey unavailable",current,false);
            PlaceSurveyKeys();
            Vector3 anchor = surveyPanel.position;
            if (Vector3.Dot(anchor-seatedEye, Vector3.Cross(Vector3.up,seatedForward)) > -.4f || surveyPlates[1].activeSelf)
                return SmokeFailure("Closed survey covers the centre or shows hidden rows",current,false);
            ActionFrame Aim(int i) => new ActionFrame {
                PausePointer=PauseAim.Eye, MenuRightTracked=true,
                Cursor=new Ray(view.transform.position,surveyKeys[i].transform.position-view.transform.position)
            };
            void Choose(int i)
            {
                var frame = Aim(i);
                HandleSurveyMenu(frame);
                frame.MenuRightPressed=frame.MenuRightHeld=true;
                HandleSurveyMenu(frame);
            }
            var left = Aim(0);
            left.Press=left.Held=left.UsesLeftGrip=true;
            HandleSurveyMenu(left);
            if (surveyOpen || !surveyHighlight.gameObject.activeSelf) return SmokeFailure("Left pinch opened the survey or hover was invisible",current,false);
            CaptureSmoke("SurveyOpeningFront");
            Choose(0);
            var facing = view.transform.rotation;
            view.transform.LookAt(surveyKeys[1].transform);
            HandleSurveyMenu(Aim(1));
            CaptureSmoke("SurveySideRows");
            view.transform.rotation = facing;
            Choose(0);
            bool opened = surveyOpen && surveyAngle == -32f && surveyPlates[3].activeSelf && surveyPanel.position == anchor;
            Choose(2);
            bool bridgePage = surveyBridge;
            Choose(3);
            bool centered = surveyOpen && !surveyBridge && !surveyStall && surveyAngle == 0f;
            Choose(1);
            bool turnedRight = surveyAngle == 32f;
            Choose(4);
            return opened && bridgePage && centered && turnedRight && !surveyOpen || SmokeFailure("Survey rows did not rotate, show bridge, recenter and return",current,false);
        }

        bool VerifyPauseControls(bool pointer)
        {
            Vector3 eye = view.transform.position;
            Quaternion facing = view.transform.rotation;
            if (pointer)
            {
                var original = Keyboard.current;
                var testMouse = Mouse.current == null ? InputSystem.AddDevice<Mouse>() : null;
                var keyboard = InputSystem.AddDevice<Keyboard>();
                try
                {
                    keyboard.MakeCurrent();
                    InputState.Change(keyboard,new KeyboardState(Key.Escape));
                    if (!HandlePause(DesktopFrame()) || !paused)
                        return SmokeFailure("The desktop Escape binding failed to open the menu",current,true);
                }
                finally {
                    InputSystem.RemoveDevice(keyboard);
                    original?.MakeCurrent();
                    if (testMouse != null) InputSystem.RemoveDevice(testMouse);
                }
            }
            else HandlePause(new ActionFrame { Pause=true, Tracked=true });
            Vector3 fixedPanel = pausePanel.position;
            Vector3 target = pauseRows[2].transform.position;
            Vector3 eyeRay = (target-eye).normalized;
            Vector3 fromSeat = fixedPanel-eye;
            if (Vector3.Dot(fromSeat, view.transform.right) > -.08f || pausePanel.IsChildOf(view.transform) ||
                partTag.gameObject.activeSelf || (surveyPanel != null && surveyPanel.gameObject.activeSelf))
                return SmokeFailure("Pause panel or gameplay labels overlap the work",current,pointer);
            // Hold the head still looking away from the row. The valid eye ray must drive hover.
            var observer = view.transform.parent;
            var sample = new MillPlayerInput {
                HasGaze = true, GazeForward = observer.InverseTransformDirection(eyeRay),
                TracksRightHand = true, HasRightGrip = true, LeftPinchPressed = true, LeftPinchHeld = true
            };
            HandlePause(HandPauseFrame(observer, sample));
            if (hoveredPauseRow != 2 || !pauseHighlight.gameObject.activeSelf || !captionsEnabled)
                return SmokeFailure("A left pinch activated the eye hover or no row was highlighted",current,pointer);
            sample.FlickDown = sample.InteractHeld = true;
            HandlePause(HandPauseFrame(observer, sample));
            if (captionsEnabled) return SmokeFailure("A right pinch did not confirm the eye-selected row",current,pointer);
            sample.FlickDown = false;
            HandlePause(HandPauseFrame(observer, sample));
            if (captionsEnabled) return SmokeFailure("A held pinch repeated the choice",current,pointer);
            sample.InteractHeld = false;
            HandlePause(HandPauseFrame(observer, sample));
            sample.FlickDown = sample.InteractHeld = true;
            HandlePause(HandPauseFrame(observer, sample));
            sample.FlickDown = sample.InteractHeld = false;
            view.transform.LookAt(pauseRows[3].transform.position);
            view.transform.position += view.transform.right*.035f;
            view.transform.LookAt(pauseRows[3].transform.position);
            sample.HasGaze = false;
            HandlePause(HandPauseFrame(observer, sample));
            bool anchored = pausePanel.position == fixedPanel && hoveredPauseRow == 3 && pauseAim == PauseAim.Head;
            if (!pointer) CaptureSmoke("PauseSideHeadFallback");
            sample.TracksRightHand = false;
            sample.FlickDown = sample.InteractHeld = true;
            HandlePause(HandPauseFrame(observer, sample));
            view.transform.SetPositionAndRotation(eye, facing);
            if (!anchored || reducedMotion)
                return SmokeFailure("Head fallback moved the panel or lost right tracking confirmed a choice",current,pointer);
            void Choose(int row, bool controller = false)
            {
                var frame = FrameAt(pauseRows[row].transform.position,true);
                frame.MenuRay = controller;
                frame.Desktop = pointer;
                frame.PausePointer = PauseAim.Eye;
                HandlePause(frame);
                if (pointer && row == 2 && !controller && !confirmRestart) CaptureSmoke("SeatedPauseMenu");
                frame.Press = frame.Held = true;
                HandlePause(frame);
            }
            Choose(2);
            Choose(3,true);
            if (captionsEnabled || !reducedMotion || !paused) return SmokeFailure("Menu options failed",current,pointer);
            Choose(2); Choose(3); Choose(4);
            if (!confirmRestart || current != Beat.Inspect) return SmokeFailure("Return did not ask for confirmation",current,pointer);
            Choose(4);
            if (!confirmRestart || hoveredPauseRow != 0 || pauseHighlight.gameObject.activeSelf)
                return SmokeFailure("An invisible confirmation row was targetable",current,pointer);
            Choose(1); Choose(1);
            if (paused || gripArmed || view.transform.position!=eye || view.transform.rotation!=facing || current!=Beat.Inspect)
                return SmokeFailure("Continue moved the eye or advanced the repair",current,pointer);
            return true;
        }

        bool VerifyResidentAttention()
        {
            var pair = Array.Find(conversations, x => x.Station == 1);
            if (pair == null) return SmokeFailure("No residents assigned to the bridge station", current, false);
            Quaternion saved = view.transform.rotation;
            bool queued = voicePending;
            try
            {
                float now = Time.unscaledTime;
                view.transform.LookAt(pair.SpeakerPoint);
                voicePending = true;
                pair.StepSpeech(now + 4);
                if (!pair.Attended || pair.LinesStarted != 0)
                    return SmokeFailure("The queued story cue failed to take priority", current, false);
                voicePending = false;
                voice.Stop();
                pair.StepSpeech(now + 8);
                if (pair.LinesStarted != 1 || Array.Exists(conversations,x => x != pair && x.Attended))
                    return SmokeFailure("The wrong worksite claimed the resident exchange", current, false);
                view.transform.rotation = Quaternion.LookRotation(view.transform.position - pair.SpeakerPoint);
                pair.StepSpeech(now + 12);
                if (pair.Attended || pair.Caption != null || pair.Speaking)
                    return SmokeFailure("Unattended local speech or subtitles remained active", current, false);
                view.transform.LookAt(pair.SpeakerPoint);
                pair.StepSpeech(now + 16);
                pair.StepSpeech(now + 60);
                if (pair.LinesStarted != 2)
                    return SmokeFailure("Natural re-entry restarted the resident's previous line", current, false);
                return true;
            }
            finally
            {
                pair.ResetExchange();
                voicePending = queued;
                view.transform.rotation = saved;
            }
        }

        bool VerifyToolDepth()
        {
            var surface = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var tool = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                foreach (var probe in new[] { surface, tool })
                {
                    probe.transform.rotation = view.transform.rotation;
                    probe.transform.localScale = new Vector3(.045f,.045f,.002f);
                    probe.GetComponent<Renderer>().sharedMaterial = markerMaterial;
                }
                tool.layer = desktopToolsLayer;
                Tint(surface.GetComponent<Renderer>(), Color.green);
                Tint(tool.GetComponent<Renderer>(), Color.red);
                Vector3 At(float depth) => view.ViewportToWorldPoint(new Vector3(.5f,.5f,depth));
                surface.transform.position = At(.12f);
                tool.transform.position = At(.16f);
                Color32 behind = CinemaPixels()[36*128+64];
                tool.transform.position = At(.08f);
                Color32 front = CinemaPixels()[36*128+64];
                if (behind.g <= behind.r + 25 || front.r <= front.g + 25)
                    return SmokeFailure($"The tool layer must respect foreground and background depth ({behind}, {front})", current, true);
                return true;
            }
            finally
            {
                surface.SetActive(false);
                tool.SetActive(false);
                Destroy(surface);
                Destroy(tool);
            }
        }

        bool VerifyScaleCueAnchor(int station, Beat step, bool pointer)
        {
            Transform target = ScaleLandmark(station);
            bool usesBadge = station == 2 && Place(step) == 0;
            Vector3 anchor = usesBadge ? stationPlates[1].bounds.center : target.position;
            float tolerance = Place(step) == 0 ? .005f : .065f;
            if (Vector3.Distance(scaleWitness.transform.position, anchor) > tolerance)
                return SmokeFailure("The witness lost its physical landmark or bearing badge", step, pointer);
            if (usesBadge)
            {
                Vector3 pixel = view.WorldToViewportPoint(anchor);
                if (Vector3.Distance(anchor, target.position) <= tolerance || pixel.z <= view.nearClipPlane ||
                    pixel.x < .035f || pixel.x > .965f || pixel.y < .035f || pixel.y > .965f)
                    return SmokeFailure($"The distinct bearing badge left the tabletop view ({pixel})", step, pointer);
            }
            return true;
        }

        bool VerifyTabletopMap(bool pointer)
        {
            if (mapVault == null || mapVault.sharedMesh != cutawayVault || cutawayVault == completeVault ||
                stationPlates == null || stationPlates.Length != 4)
                return SmokeFailure("The tabletop machine map is incomplete", current, pointer);
            foreach (Renderer plateRenderer in stationPlates)
            {
                Vector3 mark = view.WorldToViewportPoint(plateRenderer.bounds.center);
                if (!plateRenderer.enabled || !plateRenderer.transform.IsChildOf(city) ||
                    mark.z <= view.nearClipPlane || mark.x < .04f || mark.x > .96f || mark.y < .04f || mark.y > .96f)
                    return SmokeFailure($"Station badge {plateRenderer.transform.parent.name} left the tabletop view ({mark})", current, pointer);
            }
            foreach (var rotor in new[] { flywheel, pinion, drive })
            {
                Vector3 mark = view.WorldToViewportPoint(rotor.position);
                if (mark.z <= view.nearClipPlane || mark.x < .04f || mark.x > .96f || mark.y < .04f || mark.y > .96f)
                    return SmokeFailure($"The transmission pivot {rotor.name} left the tabletop view ({mark})", current, pointer);
            }
            if (pointer) CaptureSmoke("TabletopMachineMap");
            return true;
        }

        bool VerifyIncompleteRelease(Beat step, bool pointer, Transform part, Transform hit)
        {
            Vector3 original = part.position;
            Vector3 contact = hit.position;
            var grip = FrameAt(contact, pointer);
            Tick(FrameAt(view.transform.position - seatedForward, pointer));
            if (graspMarker.gameObject.activeSelf)
                return SmokeFailure("An unreachable grip reacted to the input", step, pointer);
            Tick(grip);
            if (!graspMarker.gameObject.activeSelf)
                return SmokeFailure("The reachable grip gave no contact feedback", step, pointer);
            if (!partTag.gameObject.activeSelf || Vector3.Distance(partTag.transform.position, contact) > .09f ||
                Vector3.Dot(partTag.transform.forward, (contact - view.transform.position).normalized) < .96f)
                return SmokeFailure("The local action hint missed the reachable grip or faced away", step, pointer);
            foreach (float distance in new[] { .30f,.80f })
            {
                ShowPartTag(view.transform.position + view.transform.forward*distance, "握住滑柄");
                Bounds ink = partTag.GetComponent<Renderer>().localBounds;
                float angle = 2f*Mathf.Atan(ink.size.y*partTag.transform.lossyScale.y/(2f*distance))*Mathf.Rad2Deg;
                var materialValues = new MaterialPropertyBlock();
                partGlass.GetComponent<Renderer>().GetPropertyBlock(materialValues);
                Color backdrop = materialValues.GetColor(BaseColor);
                if (Mathf.Abs(angle-1.45f) > .12f || partGlass.localScale.x <= ink.size.x ||
                    backdrop.a < .75f || backdrop.grayscale > .12f)
                    return SmokeFailure($"Chinese grip text failed its angle or glass contrast check at {distance:F2}m", step, pointer);
            }
            Tick(grip);
            localHintStarted -= 2.2f;
            Tick(grip);
            if (partTag.gameObject.activeSelf || !graspMarker.gameObject.activeSelf)
                return SmokeFailure("The hint must fade while the grip remains usable", step, pointer);
            grip.Press = grip.Held = true;
            Tick(grip);
            if (held != part) return SmokeFailure("Regression setup could not grab the part", step, pointer);
            if (!partTag.gameObject.activeSelf || step == Beat.FitBridge && partTag.text != "对准两端榫口")
                return SmokeFailure("The held part did not switch to its physical action or seating hint", step, pointer);
            if (step == Beat.Inspect)
            {
                grip = FrameAt(contact + DragAxis(pointer) * (travel * .4f), pointer);
                grip.Held = true;
                Tick(grip);
                if (!dragGuide.enabled) return SmokeFailure("Movement guide did not appear", step, pointer);
                if (pointer) CaptureSmoke("RailGuide");
            }
            else if (!socketMarkers[0].gameObject.activeSelf || !socketMarkers[1].gameObject.activeSelf)
                return SmokeFailure("Bridge expected a guide at both sockets", step, pointer);
            else if (pointer)
                CaptureSmoke("BridgeSockets");
            grip.Press = grip.Held = false;
            grip.Release = true;
            Tick(grip);
            if (current != step || held != null || Vector3.Distance(part.position, original) > .0001f)
                return SmokeFailure("An incomplete release advanced the step or left the part displaced", step, pointer);
            Tick(FrameAt(contact, pointer));
            return true;
        }

        bool VerifyTrackedHandLoss()
        {
            Transform observer = view.transform.parent;
            foreach (bool left in new[] {true, false})
            {
                Vector3 home = bridge.position;
                Vector3 pick = observer.InverseTransformPoint(bridgeGrip.position);
                Vector3 freePalm = observer.InverseTransformPoint(view.transform.position + view.transform.forward*.10f);
                var sample = new MillPlayerInput
                {
                    UsesHands=true, TracksLeftHand=true, TracksRightHand=true,
                    HasLeftGrip=true, HasRightGrip=true, HasLeftPose=true, HasRightPose=true,
                    HasLeftPalm=true, HasRightPalm=true, RightRotation=Quaternion.identity, LeftRotation=Quaternion.identity,
                    LeftGripPoint=left ? pick : freePalm, RightGripPoint=left ? freePalm : pick,
                    LeftPalm=left ? pick : freePalm, RightPalm=left ? freePalm : pick
                };
                void Feed() => Tick(TrackedHandFrame(observer,sample));
                Feed();
                if (!hands.Visible(false) || !hands.Visible(true))
                    return SmokeFailure("Valid near-eye and working hands must both render",current,false);
                sample.LeftPinchPressed=sample.LeftPinchHeld=left;
                sample.FlickDown=sample.InteractHeld=!left;
                Feed();
                if (useLeftGrip != left || held != bridge) return SmokeFailure("Fresh unilateral pinch missed the span",current,false);
                sample.LeftPinchPressed=!left;
                sample.FlickDown=left;
                sample.LeftPinchHeld=sample.InteractHeld=true;
                if (left) sample.LeftGripPoint += Vector3.up*.026f;
                else sample.RightGripPoint += Vector3.up*.026f;
                Feed();
                if (useLeftGrip != left || held != bridge || (bridge.position-home).sqrMagnitude < .0004f)
                    return SmokeFailure("A second hand stole or immobilised the carried span",current,false);
                sample.LeftPinchPressed=sample.FlickDown=false;
                if (left) sample.TracksLeftHand=sample.HasLeftPose=sample.HasLeftGrip=false;
                else sample.TracksRightHand=sample.HasRightPose=sample.HasRightGrip=false;
                Feed();
                for (int frame=0;frame<3;frame++)
                {
                    if (held != null || repaired || Vector3.Distance(home,bridge.position)>.0001f ||
                        hands.Visible(left) || !hands.Visible(!left))
                        return SmokeFailure("Tracking loss failed to return the span or hid the surviving hand",current,false);
                    Feed();
                }
                Debug.Log("STARQUEST HAND LOSS PASS: " + (left ? "left" : "right") +
                    " carried the span, opposite pinch held, owner lost tracking; span returned, opposite hand stayed visible.");
            }
            hands.Hide();
            useLeftGrip=false;
            return true;
        }

        ActionFrame FrameAt(Vector3 position, bool pointer) => new ActionFrame
        {
            Tracked = true, Desktop = pointer, Right = position, IndexTracked = !pointer, RightIndexTip = position,
            RightRotation = Quaternion.LookRotation(seatedForward),
            Cursor = new Ray(view.transform.position, (position-view.transform.position).normalized)
        };

        static bool SmokeFailure(string reason, Beat step, bool pointer)
        {
            Debug.LogError($"STARQUEST SMOKE {step}, desktop {pointer}: {reason}.");
            return false;
        }

        uint openingProofHash;

        bool CaptureCompositeTitle(int shot)
        {
            if (cinema.Shot != shot || cinema.ReadableTitle != shot || !cinema.LiveScenePlaying)
                return SmokeFailure("Title proof requires the live scene and readable title", current,true);
            string label = shot == 1 ? "OpeningTitle" : "ClosingTitle";
            Canvas canvas = cinema.TitleCanvas;
            var chinese = cinema.ChineseTitle;
            var english = cinema.EnglishTitle;
            var oldMode = canvas.renderMode;
            var oldCamera = canvas.worldCamera;
            float oldDistance = canvas.planeDistance;
            var previousTarget = view.targetTexture;
            var previousActive = RenderTexture.active;
            const int w = 1600, h = 900;
            var buffer = RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var texture = new Texture2D(w,h,TextureFormat.RGB24,false);
            bool chineseEnabled = chinese.enabled, englishEnabled = english.enabled;
            skipTimingFrame = true;
            try
            {
                view.targetTexture = buffer;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = view;
                canvas.planeDistance = .5f;
                Color32[] ReadComposite()
                {
                    Canvas.ForceUpdateCanvases();
                    RenderPipeline.SubmitRenderRequest(view,new RenderPipeline.StandardRequest { destination=buffer });
                    RenderTexture.active = buffer;
                    texture.ReadPixels(new Rect(0,0,w,h),0,0);
                    texture.Apply(false);
                    return texture.GetPixels32();
                }
                // Compare one decoded frame with only its two glyph renderers removed.
                // Both renders use the production canvas, font, materials, animation and dome.
                chinese.enabled = english.enabled = false;
                Color32[] baseline = ReadComposite();
                chinese.enabled = chineseEnabled;
                english.enabled = englishEnabled;
                Color32[] visible = ReadComposite();
                int GlyphPixels(RectTransform row)
                {
                    var corners = new Vector3[4];
                    row.GetWorldCorners(corners);
                    Vector3 lo = view.WorldToViewportPoint(corners[0]), hi = view.WorldToViewportPoint(corners[2]);
                    int count=0;
                    for (int y=Mathf.Clamp((int)(lo.y*h),0,h);y<Mathf.Clamp((int)(hi.y*h),0,h);y++)
                        for (int x=Mathf.Clamp((int)(lo.x*w),0,w);x<Mathf.Clamp((int)(hi.x*w),0,w);x++)
                        {
                            int i=y*w+x;
                            var a=visible[i]; var b=baseline[i];
                            int delta=Mathf.Abs(a.r-b.r)+Mathf.Abs(a.g-b.g)+Mathf.Abs(a.b-b.b);
                            if (delta>50 && a.r>120 && a.g>95) count++;
                        }
                    return count;
                }
                int chineseInk=GlyphPixels(chinese.rectTransform), englishInk=GlyphPixels(english.rectTransform);
                int lit=0;
                uint hash=2166136261;
                for (int i=0;i<visible.Length;i+=97)
                {
                    var p=baseline[i];
                    if (p.r+p.g+p.b>90) lit++;
                    hash=unchecked((hash^(uint)(p.r|(p.g<<8)|(p.b<<16)))*16777619u);
                }
                if (chineseInk<150 || englishInk<35 || lit<350 || shot==10 && hash==openingProofHash)
                    return SmokeFailure($"{label} pixel proof rejected: Chinese={chineseInk} English={englishInk} lit={lit} scene={hash:X8}",current,true);
                if (shot==1) openingProofHash=hash;
                string[] args=Environment.GetCommandLineArgs();
                int index=Array.IndexOf(args,"-starquest-captures");
                if (index>=0 && index+1<args.Length)
                {
                    string folder=Path.GetFullPath(args[index+1]);
                    Directory.CreateDirectory(folder);
                    File.WriteAllBytes(Path.Combine(folder,label+".png"),texture.EncodeToPNG());
                }
                Debug.Log($"STARQUEST TITLE PIXELS PASS: {label} Chinese={chineseInk} English={englishInk} lit={lit} scene={hash:X8}.");
                return true;
            }
            finally
            {
                chinese.enabled=chineseEnabled;
                english.enabled=englishEnabled;
                canvas.renderMode=oldMode;
                canvas.worldCamera=oldCamera;
                canvas.planeDistance=oldDistance;
                view.targetTexture=previousTarget;
                RenderTexture.active=previousActive;
                Canvas.ForceUpdateCanvases();
                RenderTexture.ReleaseTemporary(buffer);
                Destroy(texture);
            }
        }

        void CaptureSmoke(string label)
        {
            string[] arguments = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(arguments,"-starquest-captures");
            if (index < 0 || index >= arguments.Length-1) return;
            skipTimingFrame = true;
            string folder = Path.GetFullPath(arguments[index+1]);
            Directory.CreateDirectory(folder);
            var previous = RenderTexture.active;
            int width = SmokeRequested ? 1600 : 2560;
            int height = SmokeRequested ? 900 : 1440;
            var buffer = new RenderTexture(width,height,24);
            var image = new Texture2D(buffer.width,buffer.height,TextureFormat.RGB24,false);
            try
            {
                RenderPipeline.SubmitRenderRequest(view, new RenderPipeline.StandardRequest { destination = buffer });
                RenderTexture.active = buffer;
                image.ReadPixels(new Rect(0,0,buffer.width,buffer.height),0,0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(folder,label+".png"),image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                buffer.Release();
                Destroy(image);
                Destroy(buffer);
            }
        }
    }
}
