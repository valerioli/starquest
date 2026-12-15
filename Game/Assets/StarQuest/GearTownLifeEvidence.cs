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
        bool TownCaptureRunning =>
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            captureTownDirectory != null;
#else
            false;
#endif

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        static readonly string TownEvidencePath = ReadTownEvidencePath();
        float townEvidenceAt;
        bool townEvidenceFailed, checkedVisibleRig;
        string captureTownDirectory;
        Mouse captureMouse;
        int captureInputNumber = -1;
        int capturedFrames;
        Vector2 capturePointer;
        string captureButtons = "";

        [Serializable]
        sealed class CaptureInput
        {
            public int sequence;
            public float x, y, dx, dy, scroll;
            public string buttons, action;
        }

        void StartTownCapture()
        {
            if (TownEvidencePath == null || Array.IndexOf(Environment.GetCommandLineArgs(),"-starquest-private-capture") < 0)
                return;
            captureTownDirectory = Path.Combine(Path.GetDirectoryName(TownEvidencePath),"frames");
            Directory.CreateDirectory(captureTownDirectory);
            captureMouse = InputSystem.AddDevice<Mouse>();
            capturePointer = new Vector2(Screen.width*.5f,Screen.height*.5f);
            InputSystem.onBeforeUpdate += FeedCaptureInput;
            StartCoroutine(RecordTownFrames());
        }

        void FeedCaptureInput()
        {
            if (captureMouse == null) return;
            var state = new MouseState { position = capturePointer };
            try
            {
                string path = Path.Combine(Path.GetDirectoryName(TownEvidencePath),"input.json");
                if (File.Exists(path))
                {
                    CaptureInput input = JsonUtility.FromJson<CaptureInput>(File.ReadAllText(path));
                    if (input != null && input.sequence != captureInputNumber)
                    {
                        captureInputNumber = input.sequence;
                        state.position = capturePointer = new Vector2(input.x,Screen.height-input.y);
                        state.delta = new Vector2(input.dx,input.dy);
                        state.scroll = Vector2.up*input.scroll;
                        captureButtons = input.buttons ?? "";
                        switch(input.action)
                        {
                            case "survey": OpenTownSurvey(); break;
                            case "bridge": SwitchSurvey(true,false); break;
                            case "kitchen": SwitchSurvey(false,true); break;
                            case "bench": CloseTownSurvey(); break;
                            case "follow": FocusBridgeResident(true); break;
                            case "exit": Application.Quit(); break;
                        }
                    }
                }
            }
            catch (IOException) { }
            catch (ArgumentException) { }
            state = state.WithButton(MouseButton.Left,captureButtons.Contains("left"));
            state = state.WithButton(MouseButton.Right,captureButtons.Contains("right"));
            state = state.WithButton(MouseButton.Middle,captureButtons.Contains("middle"));
            state = state.WithButton(MouseButton.Back,captureButtons.Contains("aux"));
            InputState.Change(captureMouse,state);
            captureMouse.MakeCurrent();
        }

        IEnumerator RecordTownFrames()
        {
            double since = Time.realtimeSinceStartupAsDouble, next = since;
            var endOfFrame = new WaitForEndOfFrame();
            var target = new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32);
            var image = new Texture2D(1280,720,TextureFormat.RGB24,false);
            var request = new RenderPipeline.StandardRequest { destination = target };
            var previous = RenderTexture.active;
            string frameLog = Path.Combine(Path.GetDirectoryName(TownEvidencePath),"film-frames.csv");
            using var timeline = new StreamWriter(frameLog);
            timeline.WriteLine("capture,elapsedMs,shot,sourceFrame,mediaMs,beat,leftGrip,rightGrip,fitPercent");
            double firstCapture = -1;
            try
            {
                while (Time.realtimeSinceStartupAsDouble-since < 420)
                {
                    yield return endOfFrame;
                    double now = Time.realtimeSinceStartupAsDouble;
                    if (now < next) continue;
                    next = now + .072;
                    if(capturedFrames==0)
                    {
                        firstCapture = now;
                        view.gameObject.AddComponent<StarQuestCaptureAudio>().Begin(Path.Combine(Path.GetDirectoryName(TownEvidencePath),"game-audio.wav"));
                    }
                    var canvas = cinema.TitleCanvas;
                    bool titles = canvas != null && canvas.isActiveAndEnabled;
                    if (titles)
                    {
                        canvas.renderMode = RenderMode.ScreenSpaceCamera;
                        canvas.worldCamera = view;
                        canvas.planeDistance = .05f;
                        Canvas.ForceUpdateCanvases();
                    }
                    RenderPipeline.SubmitRenderRequest(view,request);
                    if (livingTown.CookServing && !checkedVisibleRig)
                    {
                        checkedVisibleRig=true;
                        RecordLadleSkin();
                    }
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0,0,1280,720),0,0);
                    RenderTexture.active = previous;
                    if (titles)
                    {
                        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                        canvas.worldCamera = null;
                    }
                    bool filming = cinema.LiveScene && cinema.FilmProjected;
                    bool gripping = held != null || lampHeld || valveHeld;
                    timeline.WriteLine($"{capturedFrames},{Math.Round((now-firstCapture)*1000)},{(filming ? cinema.Shot : 0)},{(filming ? cinema.FilmFrame : -1)},{Math.Round((filming ? cinema.LiveTime : 0)*1000)},{current},{(gripping && useLeftGrip ? 1 : 0)},{(gripping && !useLeftGrip ? 1 : 0)},{Mathf.RoundToInt(refit*100)}");
                    if (capturedFrames % 16 == 0) timeline.Flush();
                    File.WriteAllBytes(Path.Combine(captureTownDirectory,$"{capturedFrames++:00000}.jpg"),image.EncodeToJPG(83));
                }
            }
            finally
            {
                RenderTexture.active = previous;
                Destroy(image);
                target.Release();
                Destroy(target);
            }
            Application.Quit();
        }

        void CapturePointerGui()
        {
            if (!TownCaptureRunning) return;
            GUI.color = new Color(1,.65f,.28f,.94f);
            GUI.DrawTexture(new Rect(capturePointer.x-2,Screen.height-capturePointer.y-2,5,5),Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void StopTownCapture()
        {
            if (captureMouse == null) return;
            InputSystem.onBeforeUpdate -= FeedCaptureInput;
            if (captureMouse.added) InputSystem.RemoveDevice(captureMouse);
            captureMouse = null;
        }

        [Serializable]
        sealed class TownEvidence
        {
            public string beat;
            public bool film, live3D, paused, lampHeld, partHeld, survey, bridgeView, kitchenView, valveHeld, steamOpen, bridgeDone;
            public bool cooking, cupFilled, follow;
            public bool leftGripping, rightGripping;
            public bool wedgeParked;
            public Vector3 parkedWedge, catchTray;
            public Vector3 leftThumbPx, leftIndexPx, rightThumbPx, rightIndexPx;
            public string cookSpeech;
            public float clock, angle, zoom, valvePull, bridgeFit, filmTime;
            public int shot, waiting, crossed, width, height, inputSequence;
            public Vector3 lamp, palm, part, place, valve, valveOpen, panToValve, panToStall, eye, look, resident;
        }

        static string ReadTownEvidencePath()
        {
            string[] args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args,"-starquest-town-evidence");
            return flag >= 0 && flag + 1 < args.Length ? args[flag + 1] : null;
        }

        void RecordTownEvidence()
        {
            if (TownEvidencePath == null || townEvidenceFailed || livingTown == null ||
                Time.unscaledTime < townEvidenceAt) return;
            townEvidenceAt = Time.unscaledTime + .125f;
            Vector3 ScreenPoint(Vector3 point)
            {
                Vector3 pixel = view.WorldToScreenPoint(point);
                pixel.y = Screen.height - pixel.y;
                return pixel;
            }

            var proof = new TownEvidence
            {
                beat = current.ToString(), film = cinema.Active, live3D = cinema.LiveScene, shot = cinema.Shot,
                inputSequence = captureInputNumber,
                filmTime = cinema.LiveTime, paused = paused,
                lampHeld = lampHeld, partHeld = held != null, bridgeDone = repaired,
                survey = surveyOpen, bridgeView = surveyOpen && surveyBridge, kitchenView = surveyOpen && surveyStall,
                angle = surveyAngle, zoom = surveyZoom,
                valveHeld = valveHeld, valvePull = valveHeld ? valveTravel : 0, steamOpen = livingTown.SteamOpen,
                cooking = livingTown.CookServing, cupFilled = livingTown.CupFilled, follow = followLuz,
                cookSpeech = livingTown.Speaking ? livingTown.Caption : "",
                waiting = livingTown.Waiting, crossed = livingTown.Crossed, clock = Time.unscaledTime,
                width = Screen.width, height = Screen.height, bridgeFit = refit,
                lamp = ScreenPoint(lampGrip.position), palm = ScreenPoint(DesktopPalm),
                eye = view.transform.position, look = view.transform.rotation.eulerAngles,
                resident = ScreenPoint(livingTown.BridgeResident.position+Vector3.up*.014f)
            };
            proof.leftGripping = useLeftGrip && (held != null || lampHeld || valveHeld);
            proof.rightGripping = !useLeftGrip && (held != null || lampHeld || valveHeld);
            proof.wedgeParked = WedgeOnTray;
            proof.parkedWedge = ScreenPoint(wedgePull.position);
            proof.catchTray = ScreenPoint(wedgeTray.position);
            if (leftDisplay != null)
            {
                proof.leftThumbPx = ScreenPoint(leftDisplay.Thumb);
                proof.leftIndexPx = ScreenPoint(leftDisplay.Index);
                proof.rightThumbPx = ScreenPoint(rightDisplay.Thumb);
                proof.rightIndexPx = ScreenPoint(rightDisplay.Index);
            }
            if (current == Beat.Inspect)
            {
                Slide(out _, out float distance);
                proof.part = ScreenPoint(repair.position);
                proof.place = ScreenPoint(repair.position + DragAxis(true) * distance * 1.25f);
            }
            else if (current == Beat.FitBridge)
            {
                proof.part = ScreenPoint(bridgeGrip.position);
                proof.place = ScreenPoint(DropMarker(bridge));
            }
            else if(IsTurn(current))
            {
                Target(out var wheel,out _,out _);
                proof.place=ScreenPoint(wheel.position);
                proof.part=ScreenPoint(wheel.position+view.transform.up*TurnRadius(current));
            }
            else if (current == Beat.Dock)
            {
                proof.part=proof.lamp;
                proof.place=ScreenPoint(dock.position);
            }
            else if (current is Beat.Photo or Beat.Lens)
            {
                Target(out var part,out var handle,out _);
                proof.part=ScreenPoint(handle.position);
                proof.place=ScreenPoint(DropMarker(part));
            }
            else if (current == Beat.Asteroid)
                proof.part=ScreenPoint(asteroid.position);
            else if(current is Beat.Key or Beat.Flag or Beat.OpenHatch or Beat.Wedge or Beat.CloseHatch)
            {
                Target(out _,out var handle,out _);
                Slide(out _,out float distance);
                proof.part=ScreenPoint(handle.position);
                proof.place=ScreenPoint(handle.position+DragAxis(true)*distance*1.25f);
            }
            if (StallNearby || surveyOpen && surveyStall)
            {
                bool macro = surveyOpen && surveyStall;
                Vector3 knob = (macro ? livingTown.GiantGrip : livingTown.ValveGrip).position;
                proof.valve = ScreenPoint(knob);
                Vector3 movement = Vector3.ProjectOnPlane(livingTown.ValveAxis,view.transform.forward).normalized;
                proof.valveOpen = ScreenPoint(knob + movement * (macro ? .033f : .100f));
                Vector3 to = knob - view.transform.position;
                float aimYaw = Mathf.Atan2(to.x,to.z) * Mathf.Rad2Deg;
                float aimPitch = Mathf.Atan2(-to.y,new Vector2(to.x,to.z).magnitude) * Mathf.Rad2Deg;
                proof.panToValve = new Vector3(Mathf.DeltaAngle(yaw,aimYaw),aimPitch-pitch,0);
                Vector3 center = livingTown.StallCenter.position - view.transform.position;
                float stallYaw = Mathf.Atan2(center.x,center.z)*Mathf.Rad2Deg;
                float stallPitch = Mathf.Atan2(-center.y,new Vector2(center.x,center.z).magnitude)*Mathf.Rad2Deg;
                proof.panToStall = new Vector3(Mathf.DeltaAngle(yaw,stallYaw),stallPitch-pitch,0);
            }
            try { File.WriteAllText(TownEvidencePath,JsonUtility.ToJson(proof)); }
            catch (IOException) { /* A reader can be sampling the previous frame. */ }
            catch (UnauthorizedAccessException)
            {
                townEvidenceFailed = true;
                Debug.LogWarning("Town evidence path is unavailable.");
            }
        }

        void RecordLadleSkin()
        {
            var cook = livingTown.CookRig;
            var hand = cook.WorkingHand;
            Vector3 grip = livingTown.HeldLadle.position;
            float scale = city.localScale.x;
            var baked = new Mesh();
            foreach (var skin in cook.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!skin.sharedMesh.isReadable) continue;
                var joints = skin.bones;
                bool FromHand(int bone) => bone >= 0 && bone < joints.Length && joints[bone] != null &&
                    (joints[bone] == hand || joints[bone].IsChildOf(hand));
                var points = livingTown.VisibleServingVertices(skin);
                bool visibleMesh = points != null;
                if (!visibleMesh)
                {
                    skin.BakeMesh(baked);
                    points = baked.vertices;
                }
                var weights = skin.sharedMesh.boneWeights;
                var source = skin.sharedMesh.vertices;
                var bind = skin.sharedMesh.bindposes;
                var matrices = new Matrix4x4[joints.Length];
                for (int i=0;i<joints.Length && i<bind.Length;i++)
                    if(joints[i] != null) matrices[i]=joints[i].localToWorldMatrix*bind[i];
                float nearest = float.PositiveInfinity;
                float nearestComputed = float.PositiveInfinity;
                Vector3 nearestPoint = Vector3.zero;
                int aroundGrip = 0;
                for (int i=0; i<weights.Length && i<points.Length && i<source.Length; i++)
                {
                    var w=weights[i];
                    float handWeight = (FromHand(w.boneIndex0) ? w.weight0 : 0f) +
                        (FromHand(w.boneIndex1) ? w.weight1 : 0f) + (FromHand(w.boneIndex2) ? w.weight2 : 0f) +
                        (FromHand(w.boneIndex3) ? w.weight3 : 0f);
                    if (handWeight < .55f) continue;
                    Vector3 point=skin.transform.TransformPoint(points[i]);
                    float distance=Vector3.Distance(point,grip)/scale;
                    if (distance < nearest) { nearest=distance; nearestPoint=point; }
                    if (distance <= .078f) aroundGrip++;
                    Vector3 Weighted(int bone,float weight) => weight > 0 && bone >= 0 && bone < matrices.Length
                        ? matrices[bone].MultiplyPoint3x4(source[i])*weight : Vector3.zero;
                    Vector3 expected = Weighted(w.boneIndex0,w.weight0) + Weighted(w.boneIndex1,w.weight1) +
                        Weighted(w.boneIndex2,w.weight2) + Weighted(w.boneIndex3,w.weight3);
                    nearestComputed=Mathf.Min(nearestComputed,Vector3.Distance(expected,grip)/scale);
                }
                if (float.IsInfinity(nearest)) continue;
                Vector3 projected=view.WorldToScreenPoint(nearestPoint);
                Vector3 wrist=view.WorldToScreenPoint(hand.position);
                Vector3 elbow=view.WorldToScreenPoint(hand.parent.position);
                Debug.Log($"STARQUEST LADLE SKIN: frame {capturedFrames:00000}, {skin.name}, {aroundGrip} hand-weighted " +
                    $"vertices near the grip, {(visibleMesh ? "visible mesh" : "baked skinned mesh")} {nearest:F3}m, independent bone-matrix result {nearestComputed:F3}m, " +
                    $"pixel from top ({projected.x:F0}, {Screen.height-projected.y:F0}). " +
                    $"Wrist ({wrist.x:F0}, {Screen.height-wrist.y:F0}, {wrist.z:F3}m), " +
                    $"elbow ({elbow.x:F0}, {Screen.height-elbow.y:F0}, {elbow.z:F3}m).");
            }
            Destroy(baked);
        }
#endif
    }
}
