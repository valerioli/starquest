using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;
using XRDevices = UnityEngine.XR.InputDevices;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace StarQuest
{
    // The observer, hands and lamp remain at real size. The same authored town moves around them.
    public sealed partial class GearTownCampaign : MonoBehaviour
    {
        internal enum Beat
        {
            EnterA, Inspect, ReturnA, FitBridge, EnterB, Align, Key, Flag, ReturnB,
            OpenHatch, Wedge, CloseHatch, EnterC, Dock, Calibrate, EnterD, Photo,
            ReturnD, Lens, Focus, Launch, Asteroid, Victory
        }

        static readonly string[] Prompts =
        {
            "抓起缩放灯，照住另一只手的掌心 3 秒，前往南台。",
            "握住黄铜把手，沿导轨拉到发亮的止挡。",
            "桥墩已经对齐。持灯照住另一只手的掌心 3 秒，回桌边拿桥板。",
            "桥板在岸边托架。把两端送入蓝色榫口，等它们变绿再松手。",
            "桥修好了。用灯进入西廊。",
            "握住黄铜轮缘，顺时针转两整圈，等两格都亮绿再松手。",
            "抓住黄铜定位键，沿槽推到发亮的卡口。",
            "把红色手柄抬到止挡，给外部检修口升一面旗。",
            "红旗标出了检修口。持灯照住另一只手的掌心，回到桌边。",
            "握住红旗旁的检修盖把手，将盖子拉开。",
            "抓住楔片的木柄，向外提到接件托上再松手。",
            "把检修门拉回原位，再松手。",
            "齿轮转起来了。用灯去东廊。",
            "抓起灯，放进发亮的校灯台。",
            "握住镜头外圈顺时针转，绿环闭合时会咔哒一声，自动完成校准。",
            "用灯去北市，和照相师比对底片。",
            "抓住底片，把两颗星点移到重合。",
            "带上照相师给的短距物镜，用灯回到桌边。",
            "抓起物镜，放到缩放灯前方。",
            "握住调焦环，沿圆周转动，让光斑收拢。",
            "持灯照住另一只手的掌心 3 秒，启动太空档。",
            "伸出任一只手，轻拍面前的小行星。",
            "抬头看流星雨。"
        };

        static readonly string[] VoiceCues =
        {
            "Alert", "InspectBridge", "ReturnFirst", "RefitBridge", "ShrinkSecond",
            "AlignBearing", "InsertKey", "RaiseFlag", "ReturnSecond", "ServiceHatch",
            "ExtractWedge", "CloseHatch", "ShrinkThird", "Calibrate", "SetDegreeRing", null, "Photograph",
            "ReturnThird", "FocusLens", "TightenFocus", "Enlarge", null, "Victory"
        };

        [SerializeField] Camera view;
        [SerializeField] Transform city, lamp, space, asteroid, meteors, orbitOrigin, table, plate, referencePlate;
        [SerializeField] Transform[] stops, looks;
        [SerializeField] Transform repair, repairSeat, bridge, bridgeGrip, benchWheel, driveSeat, key,
            flag, hatch, wedge, dock, ring, lens, pinion, drive, flywheel, rocker;
        [SerializeField] Transform lampGrip, beamAxis;
        [SerializeField] Transform bridgeCradle, exteriorFlag, tabletopRoom;
        [SerializeField] Material markerMaterial;
        [SerializeField] Transform[] bridgeSockets;
        [SerializeField] Transform desktopHand;
        [SerializeField] MeshFilter mapVault;
        [SerializeField] Mesh completeVault, cutawayVault;
        [SerializeField] Renderer[] stationPlates;

        public void ConfigureMachineMap(MeshFilter vault, Mesh cutaway, Renderer[] plates)
        {
            mapVault = vault;
            completeVault = vault.sharedMesh;
            cutawayVault = cutaway;
            stationPlates = plates;
        }

        static readonly Color GraspColor = new Color(1f, .63f, .27f);
        static readonly Color TargetColor = new Color(.17f, .78f, 1f);
        static readonly Color ReadyColor = new Color(.45f, 1f, .53f);
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        const float LampChargeSeconds = 3f;
        const float BridgeSeatRadius = .018f;
        bool palmOpenForHint, crossingHeard;
        AudioClip footsteps;
        Transform crossingLight;
        float crossingAge = 2f;
        AudioSource streetSteps;
        SteamQuarter quarter;
        Mesh captionShape;
        Mesh bridgeFasteners;
        LineRenderer palmEmblem;
        Beat emblemBeat = (Beat)(-1);
        const int GaugeSegments = 48;

        readonly Dictionary<Transform, LocalPose> initial = new Dictionary<Transform, LocalPose>();
        readonly MillPicoHandModels hands = new MillPicoHandModels();
        readonly List<XRInputSubsystem> trackedSubsystems = new List<XRInputSubsystem>();
        bool originUpdatePending, hasHeadSample;
        Pose lastUpdateHead;
        readonly List<XRInputSubsystem> foundSubsystems = new List<XRInputSubsystem>();

        struct LocalPose
        {
            public Transform Parent;
            public Vector3 Position, Scale;
            public Quaternion Rotation;
            public bool Active;
        }

        internal enum PauseAim { None, Eye, Head, Controller, Mouse }
        internal struct ActionFrame
        {
            internal bool Tracked, Press, Held, Release, Recenter, Restart, Desktop, Pause, MenuRay;
            internal Vector3 Right, Left;
            internal Vector3 RightIndexTip;
            internal bool IndexTracked;
            internal Quaternion RightRotation;
            internal bool LeftTracked, LeftPalmOpen, UsesLeftGrip;
            internal Ray Cursor;
            internal PauseAim PausePointer;
            internal bool MenuRightTracked, MenuRightPressed, MenuRightHeld;
            internal Vector3? LeftPalmContact, RightPalmContact, LeftTipContact, RightTipContact;
        }

        Beat current;
        bool running, lampHeld, calibrated, repaired, gripArmed, desktop, voicePending;
        bool foundOpeningLamp;
        bool paused, confirmRestart, captionsEnabled = true, reducedMotion, menuArmed, controllerMenuHeld, controllerSelectHeld;
        float pauseAt;
        Transform pausePanel;
        bool started, hadSource, lastDesktopSource, deferredRecenter;
        readonly TextMesh[] pauseRows = new TextMesh[5];
        Transform pauseHighlight;
        int hoveredPauseRow;
        PauseAim pauseAim;
#if UNITY_ANDROID && ENABLE_PICO_XR_SDK && !UNITY_EDITOR
        bool eyePermissionRequested;
#endif
        ResourceRequest warmVoice;
        int warmVoiceBeat = -1;
        bool waitingForCurrentVoice;
        string playingTune;
        static readonly bool MeasurePerformance = Array.IndexOf(Environment.GetCommandLineArgs(), "-starquest-timings") >= 0
            || Array.IndexOf(Environment.GetCommandLineArgs(), "-starquest-smoke") >= 0;
        readonly float[] frameMs = MeasurePerformance ? new float[512] : null;
        readonly float[] transitionMs = MeasurePerformance ? new float[64] : null;
        int frameSamples, transitionSamples;
        bool sampleSmokeFrames, skipTimingFrame, loggedOpeningGrip;
        double awakeAt, openingControlReadyAt;
        LineRenderer scaleWitness;
        int arrivalStation;
        float arrivalTimeLeft;
        Transform held, landingMarker, graspMarker;
        LineRenderer lightBeam, dragGuide, palmRing, palmChargeArc, turnTrack, turnFill, focusSpot;
        [SerializeField] Camera desktopToolsCamera;
        Light stationLight;
        Vector3 restingLampGrip;
        readonly Dictionary<Transform, MeshRenderer[]> carriedMeshes = new();
        readonly List<MeshRenderer> workSurfaces = new();
        int desktopToolsLayer;
        Transform[] lampParts;
        int[] lampLayers;
        Transform[] socketMarkers;
        MaterialPropertyBlock guideColor;
        float chargeSeconds;
        float palmAimGrace;
        float turnDegrees;
        Vector3 turnAxis, turnOffset;
        Quaternion turnOrigin;
        MillCinematics cinema;
        AudioSource voice, score, effects;
        AudioClip latchClick;
        AudioClip seatingClunk;
        float mechanismLevel, lastDetentAt;
        int highestDetent;
        Vector3 seatedEye, seatedForward, heldStart, pointerStart, slideVector, snapPosition, guideStart;
        Quaternion heldRotation;
        float desktopDepth, travel, refit, wheelDegrees, wheelSpeed, fadeStart = -1, stageTime, yaw, pitch = 22;
        Beat pending;
        TextMesh vrPrompt;
        TextMesh vrSubtitle;
        TextMesh partTag;
        Material labelGlass;
        Transform partGlass, promptGlass, captionGlass;
        string lastLocalHint;
        float localHintStarted;
        UnityEngine.UI.Image vrFade;
        GUIStyle gui;
        GUIStyle palmLabel;
        Texture2D black;
        float initialLensScale;
        Vector3 tabletopBridge, tabletopWedge;
        Transform wedgePull, hatchPull, bridgeCarryHandle;
        Transform wedgeTray, wedgeBlade;
        bool wedgeParked;
        bool WedgeOnTray => wedgeParked && wedge.gameObject.activeInHierarchy &&
            wedgeTray.gameObject.activeInHierarchy && wedgePull.parent.gameObject.activeInHierarchy &&
            Vector3.Distance(wedge.position, wedgeTray.position) < .0001f;
        Transform bearingWayfinder;
        Vector3 bearingWayfinderHome;
        bool endingStarted;
        GearTownConversation[] conversations;
        string spokenCaption;
        Color roomSky, orbitSky = new Color(.006f, .009f, .024f);

        internal Beat Current => current;
        internal bool HoldingLamp => lampHeld;
        internal float CurrentScale => city.localScale.x;
        internal bool PromptSpeaking => paused || cinema.Active || voicePending || voice.isPlaying ||
            livingTown != null && livingTown.Speaking;
        bool CanReplay => endingStarted && !cinema.Active;

        public void Configure(Camera camera, Transform town, Transform prop, Transform orbit,
            Transform rock, Transform fragments, Transform origin, Transform desk, Transform negative,
            Transform negativeReference, Material highlight, Transform desktopPalm, Transform spareBridgeCradle, Transform workroom,
            Camera toolsCamera = null)
        {
            view = camera;
            desktopToolsCamera = toolsCamera;
            city = town;
            lamp = prop;
            space = orbit;
            asteroid = rock;
            meteors = fragments;
            orbitOrigin = origin;
            table = desk;
            bridgeCradle = spareBridgeCradle;
            tabletopRoom = workroom;
            plate = negative;
            referencePlate = negativeReference;
            markerMaterial = highlight;
            desktopHand = desktopPalm;
            stops = new[] { Node(city,"Stop_A"), Node(city,"Stop_B"), Node(city,"Stop_C"), Node(city,"Stop_D") };
            looks = new[] { Node(city,"LookTarget_A"), Node(city,"LookTarget_B"), Node(city,"LookTarget_C"), Node(city,"LookTarget_D") };
            repair = Node(city,"Repair_Grip");
            repairSeat = Node(city,"Seat");
            bridge = Node(city,"Pivot_ServiceBridgeSpan");
            bridgeGrip = Node(city,"BridgeSpan_GripPivot");
            bridgeSockets = new[] { Node(city,"Bridge_MortiseSocket_West"), Node(city,"Bridge_MortiseSocket_East") };
            benchWheel = Node(city,"Pivot_InspectionHandwheel");
            driveSeat = Node(city,"Pivot_ExternalDriveSeat");
            key = Node(city,"Pivot_LocatorKey");
            flag = Node(city,"Pivot_InspectionFlag");
            exteriorFlag = Array.Find(city.GetComponentsInChildren<Transform>(true),
                item => item.name == "Pivot_ExteriorInspectionFlag");
            hatch = Node(city,"Pivot_InspectionHatch");
            wedge = Node(city,"Pivot_JamWedge");
            dock = Node(city,"Calibration_LampDock");
            ring = Node(city,"Pivot_GraduationRing");
            lens = Node(city,"Pivot_ShortFocusObjectiveLens");
            pinion = Node(city,"Pivot_GearPinion_20T");
            drive = Node(city,"Pivot_GearDrive_100T");
            flywheel = Node(city,"Pivot_FlywheelRotor");
            rocker = Node(city,"Pivot_RockingBeam");
            lampGrip = Node(lamp,"ScaleLamp_GripPivot");
            beamAxis = Node(lamp,"ScaleLamp_BeamAxis");
        }

        static Transform Node(Transform root, string name)
        {
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child.name == name || child.name == name + ".001") return child;
            throw new InvalidOperationException("R4 town is missing " + name);
        }

        void Awake()
        {
            awakeAt = Time.realtimeSinceStartupAsDouble;
            desktop = Application.platform != RuntimePlatform.Android;
            if (!desktop)
            {
                XRDevice.DisableAutoXRCameraTracking(view, true);
                Application.onBeforeRender += RefreshRenderedHead;
            }
            roomSky = view.backgroundColor;
            SetCalibrationCradle();
            lamp.localScale *= .80f;
            foreach (var part in new[] { repair, bridge, benchWheel, driveSeat, key, flag,
                hatch, wedge, ring, lens, plate, pinion, drive, flywheel, rocker, asteroid, meteors, exteriorFlag })
            {
                if (part == null) continue;
                initial.Add(part, new LocalPose { Parent = part.parent, Position = part.localPosition,
                    Rotation = part.localRotation, Scale = part.localScale, Active = part.gameObject.activeSelf });
            }
            initialLensScale = lens.lossyScale.x;
            tabletopBridge = city.InverseTransformPoint(bridgeGrip.position);
            bearingWayfinder = Node(city,"Bearing station standard");
            bearingWayfinderHome = bearingWayfinder.localPosition;
            CreateMaintenanceHandles();
            foreach (var body in new[] { lamp, bridge, lens, plate })
                carriedMeshes[body] = body.GetComponentsInChildren<MeshRenderer>(true);
            workSurfaces.AddRange(table.GetComponentsInChildren<MeshRenderer>(true));
            workSurfaces.AddRange(bridgeCradle.GetComponentsInChildren<MeshRenderer>(true));
            workSurfaces.AddRange(wedgeTray.GetComponentsInChildren<MeshRenderer>(true));
            workSurfaces.AddRange(Node(city, "Negative_ComparisonTable").GetComponentsInChildren<MeshRenderer>(true));
            tabletopWedge = city.InverseTransformPoint(wedgePull.position);
            var guide = new GameObject("Speech / dedicated colour"); guide.transform.SetParent(transform,false);
            voice = guide.AddComponent<AudioSource>();
            score = gameObject.AddComponent<AudioSource>();
            effects = new GameObject("Workpiece contact sounds").AddComponent<AudioSource>();
            effects.transform.SetParent(transform,false);
            effects.spatialBlend = 1;
            effects.rolloffMode = AudioRolloffMode.Linear;
            effects.minDistance = .18f;
            effects.maxDistance = 2.6f;
            effects.dopplerLevel = 0;
            voice.playOnAwake = score.playOnAwake = effects.playOnAwake = false;
            latchClick = MillAudio.MakeLatchClick();
            seatingClunk = MillAudio.MakeSeatingClunk();
            footsteps = MillAudio.MakeBridgeSteps();
            streetSteps = new GameObject("Lantern carrier shoes").AddComponent<AudioSource>();
            streetSteps.transform.SetParent(transform,false);
            streetSteps.playOnAwake=false; streetSteps.clip=footsteps;
            streetSteps.spatialBlend=1; streetSteps.dopplerLevel=0;
            streetSteps.rolloffMode=AudioRolloffMode.Linear; streetSteps.minDistance=.23f; streetSteps.maxDistance=2.6f;
            guideColor = new MaterialPropertyBlock();
            crossingLight = Marker("First crossing lantern", .0068f);
            var candle=crossingLight.gameObject.AddComponent<Light>();
            candle.type=LightType.Point;candle.range=.052f;candle.color=new Color(1,.54f,.17f);
            candle.intensity=.00145f;candle.shadows=LightShadows.None;
            foreach(float h in new[]{-.55f,.55f}){
                var cap=GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Destroy(cap.GetComponent<Collider>());cap.transform.SetParent(crossingLight,false);
                cap.transform.localPosition=Vector3.up*h;cap.transform.localScale=new Vector3(.95f,.067f,.95f);
                cap.GetComponent<Renderer>().sharedMaterial=markerMaterial;
                Tint(cap.GetComponent<Renderer>(),new Color(.28f,.12f,.03f));
            }
            score.loop = true;
            cinema = gameObject.AddComponent<MillCinematics>();
            cinema.Attach(view);
            cinema.LiveFinished += RestoreFilmLook;
            cinema.LiveFinished += RestoreOrbitalGrade;
            conversations = city.GetComponentsInChildren<GearTownConversation>(true);
            if (!desktop) CreateHeadsetPrompt();
            if (desktopHand != null)
            {
                // Keep the desktop palm in the clear space between the seated player and the bench.
                desktopHand.localPosition = new Vector3(-.265f, -.144f, .61f);
                desktopHand.localScale *= .52f;
                if (desktop) CreateDesktopGraspHands();
            }
            palmRing = Gauge("Left palm target", transform, .0018f);
            palmChargeArc = Gauge("Three-second lamp charge", palmRing.transform, .0034f);
            palmEmblem = Gauge("Destination engraving", palmRing.transform,.0014f);
            GaugeArc(palmRing, .024f, 1f);
            turnTrack = Gauge("Handwheel path", transform, .0015f);
            turnFill = Gauge("Turns completed", turnTrack.transform, .0033f);
            focusSpot = Gauge("Optical focus spot", transform, .002f);
            scaleWitness = Gauge("Scale change landmark", transform, .002f);
            partTag = new GameObject("Active workpiece label").AddComponent<TextMesh>();
            partTag.transform.SetParent(transform, false);
            partTag.font = MillChineseFont.Face;
            partTag.GetComponent<Renderer>().sharedMaterial = partTag.font.material;
            partTag.anchor = TextAnchor.MiddleCenter;
            partTag.fontSize = 48;
            partTag.characterSize = .0065f;
            partTag.color = new Color(1f,.92f,.76f);
            partGlass = MakeLabelGlass(partTag);
            partTag.gameObject.SetActive(false);
            landingMarker = MountOutline("Place here", .021f);
            graspMarker = Marker("Grab here", .024f);
            socketMarkers = new[] { MountOutline("West mortise cue", .012f), MountOutline("East mortise cue", .012f) };
            
            Tint(crossingLight.GetComponent<Renderer>(), new Color(1f,.68f,.23f));
            Tint(graspMarker.GetComponent<Renderer>(), GraspColor);
            dragGuide = new GameObject("Repair travel arrow").AddComponent<LineRenderer>();
            dragGuide.transform.SetParent(transform, false);
            dragGuide.sharedMaterial = markerMaterial;
            dragGuide.startWidth = dragGuide.endWidth = .004f;
            dragGuide.positionCount = 5;
            dragGuide.shadowCastingMode = ShadowCastingMode.Off;
            dragGuide.enabled = false;
            lightBeam = new GameObject("Lamp beam").AddComponent<LineRenderer>();
            lightBeam.transform.SetParent(transform, false);
            lightBeam.sharedMaterial = markerMaterial;
            lightBeam.startWidth = .0038f;
            lightBeam.endWidth = .0058f;
            lightBeam.positionCount = 2;
            lightBeam.shadowCastingMode = ShadowCastingMode.Off;
            stationLight = new GameObject("Workstation warm task light").AddComponent<Light>();
            stationLight.transform.SetParent(transform, false);
            stationLight.type = LightType.Point;
            stationLight.color = new Color(1f,.88f,.72f);
            stationLight.shadows = LightShadows.None;
            if (desktopHand != null && desktop) ConfigureDesktopToolLayers();
            black = Texture2D.blackTexture;
            seatedEye = view.transform.position;
            seatedForward = Vector3.forward;
            calibrated = desktop;
        }

        void Start()
        {
            try { quarter = new SteamQuarter(city);quarter.Kindle(city,markerMaterial); }
            catch(Exception error){ Debug.LogWarning("Optional street scenery: " + error); }
            started = true;
            InitPicoArt();
            ResetRun();
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            StartTownCapture();
#endif
            if (SmokeRequested) StartCoroutine(VerifyFlow());
            else if (ClockworkSmokeRequested) StartCoroutine(VerifyClockwork());
            else if (ClockworkRequested && ClockworkWindow.Available) StartCoroutine(OpenClockwork(true));
            else if (ConsumeOrbitTrial()) Enter(Beat.Asteroid, false);
            else PlayFilm(1);
        }

        static bool ConsumeOrbitTrial()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var intent = activity.Call<AndroidJavaObject>("getIntent");
            const string key = "starquest.orbitTrial";
            if (intent == null || !intent.Call<bool>("getBooleanExtra", key, false)) return false;
            intent.Call("removeExtra", key);
            return true;
#else
            return false;
#endif
        }

        void ResetRun()
        {
            ResetPicoArt();
            wedgeParked = false;
            useLeftGrip = pointerPositionsReady = false;
            hadSource = gripArmed = deferredRecenter = false;
            effects.Stop();
            lastDetentAt = float.NegativeInfinity;
            foreach (var conversation in conversations) conversation.ResetExchange();
            // Unity cannot cancel an in-flight ResourceRequest. Invalidate its destination
            // and let it finish before starting another read.
            warmVoiceBeat = -1;
            waitingForCurrentVoice = false;
            Cancel();
            cinema.Stop();
            ResetScenicTown();
            foreach (var pair in initial) Restore(pair.Key);
            lens.gameObject.SetActive(false);
            repaired = false;
            ResetLivingTown();
            running = false;
            endingStarted = false;
            foundOpeningLamp = false;
            arrivalStation = 0;
            arrivalTimeLeft = 0;
            wheelDegrees = 0;
            wheelSpeed = 0;
            fadeStart = -1;
            if (desktop)
            {
                seatedForward = Vector3.forward;
                yaw = 0;
                pitch = 22;
                view.transform.localRotation = Quaternion.Euler(pitch, yaw, 0);
            }
            Enter(Beat.EnterA, true);
        }

        void Update()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            RecordTownEvidence();
#endif
            if (MeasurePerformance && (!SmokeRequested || sampleSmokeFrames) && !skipTimingFrame)
                frameMs[frameSamples++ % frameMs.Length] = Time.unscaledDeltaTime * 1000f;
            skipTimingFrame = false;
            if (SmokeRequested || ClockworkSmokeRequested) return;
            if (UpdateClockwork()) return;
            UpdateMechanismAudio(Time.unscaledDeltaTime);
            WarmNextVoice();
            var frame = desktop ? DesktopFrame() : HeadsetFrame();
            if (!desktop && !paused && PauseShortcut(frame)) frame.Pause = true;
            if (HandlePause(frame)) { ClearNightInput(); return; }
            if (cinema.Active)
            {
                // The headset can provide its first tracked eye pose before the
                // opening video has decoded a frame. Place the lamp on that pose.
                if (!desktop && frame.Recenter)
                {
                    seatedEye = view.transform.position;
                    seatedForward = Horizontal(view.transform.forward);
                    Layout();
                }
                PresentPalm(default);
                score.volume = .11f;
                if (vrFade != null) vrFade.enabled = false;
                if (vrPrompt != null) vrPrompt.gameObject.SetActive(false);
                if (vrSubtitle != null) vrSubtitle.gameObject.SetActive(false);
                cinema.Step(FilmSkipInput(frame));
                if (!cinema.Active && surveyPanel != null) surveyPanel.gameObject.SetActive(false);
                if (cinema.LiveScenePlaying) AdvanceScenic(frame, Mathf.Min(Time.unscaledDeltaTime, .1f));
                else EndScenicBeat();
                return;
            }
            TryStartBeatVoice();
            float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
            Tick(frame, dt);
            if(livingTown!=null)livingTown.QuietShift=reducedMotion;
            AdvanceTownLife(dt);
            if(!paused)quarter?.Service(dt,livingTown!=null && livingTown.LeadWalker!=null,livingTown!=null && livingTown.SteamOpen,reducedMotion);
            UpdateCrossing(dt);
            palmOpenForHint = frame.LeftPalmOpen;
            UpdateHeadsetPrompt(frame.LeftTracked);
            if (vrFade != null)
            {
                vrFade.enabled = fadeStart >= 0;
                vrFade.color = new Color(0, 0, 0, FadeAlpha());
                string caption = ActiveCaption();
                vrSubtitle.gameObject.SetActive(fadeStart < 0 && !string.IsNullOrWhiteSpace(caption));
                if (vrSubtitle.gameObject.activeSelf)
                {
                    vrSubtitle.text = WrapWorldText(caption);
                    SizeWorldText(vrSubtitle, captionGlass, 1.10f, 1f);
                }
            }
            TryStartEnding();
            if (running) AdvanceTransmission(Time.unscaledDeltaTime);
            if (townEnding) AnimateTownSparks();
            score.volume = PromptSpeaking ? .18f : .42f;
        }

        void AdvanceTransmission(float dt)
        {
            wheelSpeed = Mathf.MoveTowards(wheelSpeed, 63f, 78f * dt);
            wheelDegrees = (wheelDegrees + dt * wheelSpeed) % 1800;
            Rotate(flywheel, Vector3.right, wheelDegrees);
            Rotate(pinion, Vector3.right, wheelDegrees);
            Rotate(drive, Vector3.right, -.2f * wheelDegrees);
            Rotate(rocker, Vector3.right, Mathf.Sin(wheelDegrees * Mathf.Deg2Rad) * 7);
        }

        internal void Tick(ActionFrame frame, float frameSeconds = 0)
        {
            if (paused) return;
            StepInteraction(frame, frameSeconds);
            UpdateTaskLight(frameSeconds);
        }

        void StepInteraction(ActionFrame frame, float frameSeconds)
        {
            PresentPalm(frame);
            bool replay = current == Beat.Victory && CanReplay && (frame.Restart || SelectNight(frame));
            if (replay) { ResetRun(); PlayFilm(1); return; }
            if (WatchingNight && !frame.Recenter && !deferredRecenter) return;
            if (frame.Recenter || deferredRecenter)
            {
                CloseTownSurvey();
                deferredRecenter = false;
                Cancel();
                arrivalTimeLeft = 0;
                gripArmed = false;
                seatedEye = view.transform.position;
                seatedForward = Horizontal(view.transform.forward);
                Layout();
                return;
            }
            if (arrivalTimeLeft > 0 && fadeStart < 0 && !cinema.Active)
            {
                arrivalTimeLeft = Mathf.Max(0, arrivalTimeLeft - frameSeconds);
                if (arrivalTimeLeft > 0) ShowScaleWitness(arrivalStation);
                else scaleWitness.enabled = false;
            }
            if (fadeStart >= 0)
            {
                float t = Time.unscaledTime - fadeStart;
                if (t >= .14f && pending != current) Enter(pending, false);
                if (t >= .36f) fadeStart = -1;
                return;
            }
            bool touchingHand = current == Beat.Asteroid && (frame.LeftPalmContact.HasValue ||
                frame.RightPalmContact.HasValue || frame.LeftTipContact.HasValue || frame.RightTipContact.HasValue);
            if (!frame.Tracked && !touchingHand || !Application.isFocused && !SmokeRequested && !TownCaptureRunning)
            {
                Cancel();
                if (surveyPanel != null) surveyPanel.gameObject.SetActive(false);
                hadSource = false;
                gripArmed = false;
                if (Application.isFocused || SmokeRequested || TownCaptureRunning)
                {
                    ShowOpeningLamp();
                    if (arrivalTimeLeft > 0 && !cinema.Active) ShowScaleWitness(arrivalStation);
                }
                return;
            }
            if (hadSource && frame.Desktop != lastDesktopSource)
            {
                Cancel();
                gripArmed = false;
            }
            hadSource = true;
            lastDesktopSource = frame.Desktop;
            if (!frame.Held && !frame.Release && !frame.Press) gripArmed = true;
            if (MeasurePerformance && openingControlReadyAt == 0 && current == Beat.EnterA &&
                gripArmed && !cinema.Active && cinema.OpeningLastFrameAt > 0)
                openingControlReadyAt = Time.realtimeSinceStartupAsDouble;
            if (HandleTownSurvey(frame, frameSeconds))
            {
                if (surveyOpen && surveyStall) HandleStall(frame, true);
                return;
            }
            if (current == Beat.Victory) return;
            if (current == Beat.Asteroid) { HandleAsteroid(frame); return; }
            if (HandleStall(frame)) return;
            if (IsTransit(current) || current == Beat.Dock)
            {
                GraspCue(lampGrip.position, !lampHeld && CanTakeLamp(frame));
                HandleLamp(frame, frameSeconds);
                if (!graspMarker.gameObject.activeSelf) ShowOpeningLamp();
                return;
            }
            HandlePart(frame);
        }

        bool CanTakeLamp(ActionFrame frame)
        {
            if (current != Beat.EnterA || frame.Desktop) return NearGrab(frame, lampGrip, .115f);
            Vector3 toHandle = lampGrip.position - frame.Right;
            if (toHandle.sqrMagnitude <= .16f * .16f) return true;
            Vector3 aim = frame.RightRotation * Vector3.forward;
            float depth = Vector3.Dot(toHandle, aim);
            return depth > 0 && depth < .85f && (toHandle - aim * depth).magnitude < .055f + depth * .12f;
        }

        void HandleLamp(ActionFrame frame, float frameSeconds)
        {
            // A real pinch can close just before the fingers reach the handle.
            bool openingHandPinch = current == Beat.EnterA && !frame.Desktop && frame.Held;
            if (!lampHeld && gripArmed && (frame.Press || openingHandPinch) && CanTakeLamp(frame))
            {
                lampHeld = true;
                if (MeasurePerformance && !loggedOpeningGrip && current == Beat.EnterA && cinema.OpeningLastFrameAt > 0)
                {
                    loggedOpeningGrip = true;
                    double now = Time.realtimeSinceStartupAsDouble;
                    Debug.Log($"STARQUEST CONTROL: scene Awake {awakeAt:F3}s, first opening frame {cinema.OpeningFirstFrameAt:F3}s, control ready {openingControlReadyAt:F3}s, first grip {now:F3}s from startup; last observed opening frame to ready {(openingControlReadyAt-cinema.OpeningLastFrameAt)*1000:F1}ms, to grip {(now-cinema.OpeningLastFrameAt)*1000:F1}ms.");
                }
                if (current == Beat.EnterA)
                {
                    foundOpeningLamp = true;
                    if (!frame.Desktop) Debug.Log($"STARQUEST OPENING LAMP: acquired with {(frame.UsesLeftGrip ? "left" : "right")} hand, distance={Vector3.Distance(frame.Right,lampGrip.position):F2}m.");
                }
                GraspCue(lampGrip.position, false);
            }
            lightBeam.enabled = lampHeld && current != Beat.Dock;
            landingMarker.gameObject.SetActive(current == Beat.Dock);
            if (current == Beat.Dock)
            {
                landingMarker.localScale = Vector3.one;
                landingMarker.SetPositionAndRotation(dock.position, Quaternion.LookRotation(view.transform.position - dock.position));
                Tint(landingMarker.GetComponent<Renderer>(), TargetColor);
            }
            if (!lampHeld) return;
            if (!frame.Held && !frame.Release)
            {
                Cancel();
                gripArmed = false;
                return;
            }
            Vector3 grip = frame.Right;
            Vector3 direction = frame.RightRotation * Vector3.forward;
            if (frame.Desktop)
            {
                Vector3 target = current == Beat.Dock ? dock.position : frame.Left;
                float depth = Vector3.Dot(target - frame.Cursor.origin, view.transform.forward);
                Vector3 pointed = DesktopGrip(frame.Cursor, depth);
                grip = current == Beat.Dock ? pointed : view.transform.TransformPoint(new Vector3(frame.UsesLeftGrip ? -.23f : .23f, -.22f, .48f));
                direction = current == Beat.Dock ? frame.Cursor.direction : BeamDirectionTo(grip, pointed);
            }
            else if (current != Beat.Dock)
            {
                // A comfortable wrist points ahead while the opposite palm rests across the chest.
                Vector3 wristDirection = direction;
                direction = Quaternion.AngleAxis(frame.UsesLeftGrip ? 56f : -56f, Vector3.up) * wristDirection;
                if (frame.LeftTracked && frame.LeftPalmOpen)
                {
                    Vector3 toPalm = frame.Left - grip;
                    float distance = toPalm.magnitude;
                    float cone = chargeSeconds > 0 ? .66f : .79f;
                    float alignment = Mathf.Max(Vector3.Dot(direction, toPalm), Vector3.Dot(wristDirection, toPalm));
                    if (distance >= .12f && distance <= .83f && alignment >= cone * distance)
                        direction = BeamDirectionTo(grip, frame.Left);
                }
            }
            AimLamp(grip, direction);
            if (!frame.Desktop && (current != Beat.Dock || Vector3.Distance(grip, dock.position) > .12f))
            {
                float overlap = WorkSurfaceLift(lamp);
                if (overlap > 0)
                {
                    // Pivot around the pinch instead of translating the held tool out of the hand.
                    Vector3 raised = Vector3.RotateTowards(direction.normalized, Vector3.up, 24f * Mathf.Deg2Rad, 0f);
                    AimLamp(grip, raised);
                    if (WorkSurfaceLift(lamp) >= overlap) AimLamp(grip, direction);
                }
            }
            if (current == Beat.Dock)
            {
                bool fitsDock = Vector3.Distance(lampGrip.position, dock.position) <= .12f;
                Tint(landingMarker.GetComponent<Renderer>(), fitsDock ? ReadyColor : TargetColor);
                ShowLocalHint(dock.position, fitsDock ? "松手入座" : "对准灯座");
                if (!frame.Release) return;
                lampHeld = false;
                if (fitsDock)
                {
                    AimLamp(dock.position, dock.forward);
                    SoundAt(dock.position, latchClick, .52f);
                    Next();
                }
                else RestLamp();
                return;
            }
            if (frame.Release || !frame.Held)
            {
                Cancel();
                return;
            }
            var beam = new Ray(beamAxis.position, BeamForward());
            bool aimed = frame.LeftTracked && (frame.Desktop || frame.LeftPalmOpen) && InBeam(beam, frame.Left, frame.Desktop);
            if (aimed)
            {
                chargeSeconds = Mathf.Min(chargeSeconds + frameSeconds, LampChargeSeconds);
                palmAimGrace = .35f;
            }
            else
            {
                palmAimGrace = !frame.Desktop && frame.LeftTracked && frame.LeftPalmOpen
                    ? Mathf.Max(0, palmAimGrace - frameSeconds) : 0;
                if (palmAimGrace <= 0) chargeSeconds = 0;
            }
            int crossing = ScaleCrossing(Place(current), Place(current + 1));
            if (crossing > 0)
            {
                if (chargeSeconds > .15f) ShowScaleWitness(crossing);
                else if (arrivalTimeLeft <= 0) scaleWitness.enabled = false;
            }
            PresentPalm(frame, aimed);
            if (lightBeam.enabled)
            {
                Tint(lightBeam, Color.Lerp(TargetColor, ReadyColor, chargeSeconds / LampChargeSeconds) * 1.45f);
                lightBeam.SetPosition(0, beam.origin);
                lightBeam.SetPosition(1, aimed ? frame.Left : beam.GetPoint(.8f));
            }
            if (chargeSeconds >= LampChargeSeconds)
            {
                SoundAt(beamAxis.position, latchClick, .40f);
                Cancel();
                PrepareTransit(current);
                pending = current + 1;
                fadeStart = Time.unscaledTime;
                return;
            }
        }

        void PresentPalm(ActionFrame frame, bool aimed = false)
        {
            bool showTools = (IsTransit(current) || current == Beat.Focus) && !cinema.Active && !surveyOpen;
            if (desktopToolsCamera != null) desktopToolsCamera.enabled = showTools;
            else if (lampParts != null)
            {
                // Older generated scenes draw their tool layer in the base camera's depth buffer.
                int mask = 1 << desktopToolsLayer;
                view.cullingMask = showTools ? view.cullingMask | mask : view.cullingMask & ~mask;
            }
            bool showDesktopHand = desktopHand != null && frame.Desktop && frame.LeftTracked && IsTransit(current)
                && (Place(current) == 0 || lampHeld)
                && fadeStart < 0 && !cinema.Active && !surveyOpen;
            if (desktopHand != null && desktopHand.gameObject.activeSelf != showDesktopHand)
                desktopHand.gameObject.SetActive(showDesktopHand);
            palmRing.enabled = showDesktopHand || (!frame.Desktop && lampHeld && frame.LeftTracked
                && IsTransit(current) && fadeStart < 0 && !cinema.Active);
            palmChargeArc.enabled = palmRing.enabled && aimed && chargeSeconds > 0;
            palmEmblem.enabled = palmChargeArc.enabled && current != Beat.EnterA;
            if (palmEmblem.enabled && emblemBeat != current)
            {
                emblemBeat = current;
                // Tiny line drawings use the existing palm plane and never participate in input.
                Vector3[] points = current switch
                {
                    Beat.EnterB or Beat.ReturnB => new[]{new Vector3(-10,-7),new Vector3(-10,7),
                        new Vector3(10,7),new Vector3(10,-7),new Vector3(-10,-7),new Vector3(-10,0),new Vector3(10,0)},
                    Beat.EnterC or Beat.EnterD or Beat.ReturnD => new[]{new Vector3(-11,0),new Vector3(0,7),
                        new Vector3(11,0),new Vector3(0,-7),new Vector3(-11,0)},
                    Beat.Launch => new[]{new Vector3(0,13),new Vector3(3,3),new Vector3(11,0),
                        new Vector3(3,-3),new Vector3(0,-13),new Vector3(-3,-3),new Vector3(-11,0),
                        new Vector3(-3,3),new Vector3(0,13)},
                    _ => new[]{new Vector3(-12,-5),new Vector3(-9,-5),new Vector3(-5,4),
                        new Vector3(5,4),new Vector3(9,-5),new Vector3(12,-5)}
                };
                palmEmblem.positionCount=points.Length;
                for(int i=0;i<points.Length;i++)palmEmblem.SetPosition(i,points[i]*.001f);
                Tint(palmEmblem,new Color(1f,.81f,.51f));
            }
            if (!palmRing.enabled) return;
            Vector3 towardEye = (view.transform.position - frame.Left).normalized;
            float palmScale = frame.Desktop ? .52f : .82f;
            palmRing.transform.localScale = Vector3.one * palmScale;
            palmRing.transform.SetPositionAndRotation(frame.Left + towardEye * (.026f * palmScale),
                Quaternion.LookRotation(-towardEye, view.transform.up));
            Tint(palmRing, aimed ? Color.Lerp(TargetColor, Color.white, .25f) : TargetColor);
            if (palmChargeArc.enabled)
            {
                GaugeArc(palmChargeArc, .031f, chargeSeconds / LampChargeSeconds);
                Tint(palmChargeArc, ReadyColor);
            }
        }

        LineRenderer Gauge(string label, Transform parent, float width)
        {
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(parent, false);
            line.sharedMaterial = markerMaterial;
            line.useWorldSpace = false;
            line.startWidth = line.endWidth = width;
            line.numCapVertices = 4;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.enabled = false;
            return line;
        }

        static void GaugeArc(LineRenderer line, float radius, float fraction)
        {
            line.positionCount = Mathf.Max(2, Mathf.CeilToInt(fraction * GaugeSegments) + 1);
            for (int i = 0; i < line.positionCount; i++)
            {
                float angle = i * (fraction * Mathf.PI * 2) / (line.positionCount - 1);
                line.SetPosition(i, new Vector3(Mathf.Sin(angle) * radius, Mathf.Cos(angle) * radius, 0));
            }
        }

        void ConfigureDesktopToolLayers()
        {
            desktopToolsLayer = LayerMask.NameToLayer("Desktop tools");
            if (desktopToolsLayer < 0) throw new InvalidOperationException("Missing Desktop tools layer.");
            foreach (var part in desktopHand.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = desktopToolsLayer;
            palmRing.gameObject.layer = palmEmblem.gameObject.layer = palmChargeArc.gameObject.layer = lightBeam.gameObject.layer = desktopToolsLayer;
            focusSpot.gameObject.layer = desktopToolsLayer;
            lampParts = lamp.GetComponentsInChildren<Transform>(true);
            lampLayers = Array.ConvertAll(lampParts, part => part.gameObject.layer);
        }

        static bool InBeam(Ray ray, Vector3 palm, bool desktopPointer)
        {
            float depth = Vector3.Dot(palm - ray.origin, ray.direction);
            return depth >= (desktopPointer ? .07f : .02f) && depth <= (desktopPointer ? .65f : .78f)
                && Vector3.Distance(palm, ray.GetPoint(depth)) <= (desktopPointer ? .055f : .085f);
        }

        Vector3 BeamForward() => Vector3.ProjectOnPlane(beamAxis.position - lampGrip.position, lamp.up).normalized;

        Vector3 BeamDirectionTo(Vector3 grip, Vector3 target)
        {
            Vector3 delta = target - grip;
            Vector3 horizontal = Vector3.ProjectOnPlane(delta, Vector3.up);
            if (horizontal.sqrMagnitude < .000001f) return delta;
            // The muzzle sits above the grip. Pitch the lamp so its parallel, offset beam
            // crosses the cursor point, including at short seated working distances.
            float height = Vector3.Dot(beamAxis.position - lampGrip.position, lamp.up);
            float pitch = Mathf.Atan2(delta.y, horizontal.magnitude)
                - Mathf.Asin(Mathf.Clamp(height / delta.magnitude, -1f, 1f));
            return horizontal.normalized * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
        }

        void AimLamp(Vector3 grip, Vector3 direction)
        {
            if (direction.sqrMagnitude < .0001f) direction = seatedForward;
            Vector3 localDirection = lamp.InverseTransformDirection(BeamForward());
            lamp.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up)
                * Quaternion.Inverse(Quaternion.LookRotation(localDirection, Vector3.up));
            lamp.position += grip - lampGrip.position;
        }

        void HandlePart(ActionFrame frame)
        {
            Target(out var part, out var handle, out bool fits);
            if (part == null) return;
            bool turning = IsTurn(current);
            Vector3 contact = handle.position;
            Vector3 offset = Vector3.zero;
            bool reachable = turning ? RimContact(frame, part, out offset)
                : NearGrab(frame, handle, part == bridge ? .042f : part == wedge || part == hatch ? .033f : fits ? .09f : .077f);
            if (turning)
            {
                Vector3 face = FacingTurnAxis(part);
                Vector3 radial = Vector3.ProjectOnPlane(offset, face).normalized;
                contact += radial * TurnRadius(current) + face * TurnFaceDepth();
                ShowTurn(part, held != null);
            }
            GraspCue(contact, reachable && held == null);
            if (fits && held == null)
            {
                ShowPlacement(part, false);
            }
            if (held == null && gripArmed && frame.Press && reachable)
            {
                if (turning)
                {
                    turnAxis = FacingTurnAxis(part);
                    turnOffset = offset;
                    turnOrigin = Quaternion.AngleAxis(-turnDegrees, turnAxis) * part.rotation;
                }
                GraspCue(contact, false);
                held = part;
                heldStart = part.position;
                heldRotation = part.rotation;
                desktopDepth = Vector3.Dot(handle.position - frame.Cursor.origin, frame.Cursor.direction);
                pointerStart = GripPosition(frame);
                guideStart = handle.position;
                snapPosition = DropMarker(part);
                if (!turning && !fits) Slide(out slideVector, out travel);
                refit = 0;
            }
            if (held == null) return;
            bool turnLocked = turning && turnDegrees >= TurnLimit(current);
            if (turning && !turnLocked && !frame.Desktop && !reachable)
            {
                Cancel();
                gripArmed = false;
                return;
            }
            if (!frame.Held && !frame.Release)
            {
                Cancel();
                gripArmed = false;
                return;
            }
            Vector3 delta = GripPosition(frame) - pointerStart;
            bool wasSeated = refit >= .86f;
            if (fits)
            {
                held.position = heldStart + delta;
                if (frame.Desktop && part == bridge)
                {
                    // A mouse has no depth axis. Progress along the visible stroke supplies it.
                    Vector3 start = view.WorldToViewportPoint(guideStart);
                    Vector3 finish = view.WorldToViewportPoint(snapPosition);
                    Vector3 down = view.WorldToViewportPoint(pointerStart);
                    Vector2 stroke = (Vector2)(finish - down);
                    Vector3 pointer = view.WorldToViewportPoint(frame.Cursor.GetPoint(desktopDepth));
                    float fraction = Mathf.Clamp01(Vector2.Dot((Vector2)(pointer - down), stroke) /
                        Mathf.Max(stroke.sqrMagnitude, .000001f));
                    Vector3 location = pointer + (start - down) * (1f - fraction);
                    location.z = Mathf.Lerp(start.z, finish.z, fraction);
                    held.position += view.ViewportToWorldPoint(location) - handle.position;
                }
                else if (frame.Desktop)
                {
                    float dropDepth = Vector3.Dot(snapPosition - frame.Cursor.origin, frame.Cursor.direction);
                    if (dropDepth > 0 && Vector3.Distance(frame.Cursor.GetPoint(dropDepth), snapPosition) <= .045f)
                        held.position += snapPosition - handle.position;
                }
                refit = FitsSeat(part == bridge,Vector3.Distance(handle.position, snapPosition)) ? 1 : 0;
                if (refit == 0) ClearWorkSurface(part);
                ShowPlacement(part, refit > 0);
            }
            else if (turning && !turnLocked)
            {
                TurnPart(frame, part);
            }
            else if (turnLocked) ShowTurn(part, true);
            else
            {
                // Mouse drag has no physical depth. Its two screen axes represent the same rail.
                Vector3 inputAxis = DragAxis(frame.Desktop);
                refit = Mathf.Clamp01(Vector3.Dot(delta, inputAxis) / travel);
                ApplyPartTravel(part, refit);
                ShowTravel(inputAxis, refit >= .86f);
            }
            bool accepted = turning ? turnDegrees >= TurnLimit(current) - .01f : refit >= .86f;
            if (accepted && !wasSeated && !frame.Release && (part == bridge || part == wedge))
                SoundAt(part == bridge ? snapPosition : handle.position, latchClick, .36f);
            Vector3 hintPoint = fits ? snapPosition : turning ? contact : handle.position;
            ShowLocalHint(hintPoint, accepted ? "松手就位" : turning ? "顺时针转" : part == bridge ? BridgeHint(snapPosition - handle.position) : fits ? "对准卡位" : current switch
            {
                Beat.Flag => "向上提", Beat.Wedge => "提到接件托", Beat.OpenHatch => "拉开检修盖", Beat.CloseHatch => "推回检修盖", _ => "沿槽推"
            });
            if (!frame.Release && !(accepted && current == Beat.Calibrate)) return;
            held = null;
            dragGuide.enabled = false;
            if (!accepted)
            {
                RestoreInterruptedPart(part);
                if (fits) ShowPlacement(part, false);
                return;
            }
            if (!fits && !turning) ApplyPartTravel(part, 1f);
            SoundAt(fits ? snapPosition : handle.position, part == bridge || part == hatch ? seatingClunk : latchClick, .56f);
            FinishPart(part);
            Next();
        }

        Vector3 DragAxis(bool pointer)
        {
            Vector3 axis = slideVector;
            if (held == null) Slide(out axis, out _);
            if (!pointer) return axis;
            Vector3 projected = Vector3.ProjectOnPlane(axis, view.transform.forward);
            return projected.sqrMagnitude > .08f ? projected.normalized : view.transform.right;
        }

        static bool IsTurn(Beat beat) => beat is Beat.Align or Beat.Calibrate or Beat.Focus;

        static float TurnLimit(Beat beat) => beat == Beat.Align ? 720f : beat == Beat.Calibrate ? 72f : 95f;

        static float TurnRadius(Beat beat) => beat == Beat.Align ? .16f : beat == Beat.Calibrate ? .09f : .067f;

        Vector3 FacingTurnAxis(Transform part)
        {
            Vector3 axis = current == Beat.Align ? city.right : current == Beat.Calibrate ? ring.up : BeamForward();
            return Vector3.Dot(axis, view.transform.position - part.position) >= 0 ? axis : -axis;
        }

        bool RimContact(ActionFrame frame, Transform part, out Vector3 offset)
        {
            Vector3 axis = FacingTurnAxis(part);
            if (frame.Desktop)
                return TurnOffset(frame, part.position, -view.transform.forward, out offset)
                    && Mathf.Abs(offset.magnitude - TurnRadius(current)) <= .055f;

            Vector3 fromFace = frame.RightIndexTip - (part.position + axis * TurnFaceDepth());
            offset = Vector3.ProjectOnPlane(fromFace, axis);
            float radius = TurnRadius(current);
            // A small release margin lets a pinched finger roll over the cast edge.
            float margin = held == part ? .012f : 0f;
            return frame.IndexTracked && Mathf.Abs(offset.magnitude - radius) <= Mathf.Min(.033f, radius * .30f) + margin
                && Mathf.Abs(Vector3.Dot(fromFace, axis)) <= .032f + margin;
        }

        static bool TurnOffset(ActionFrame frame, Vector3 center, Vector3 axis, out Vector3 offset)
        {
            offset = Vector3.zero;
            if (frame.Desktop)
            {
                if (!new Plane(axis, center).Raycast(frame.Cursor, out float distance)) return false;
                offset = frame.Cursor.GetPoint(distance) - center;
            }
            else offset = Vector3.ProjectOnPlane(frame.RightIndexTip - center, axis);
            return offset.sqrMagnitude > .0004f;
        }

        void TurnPart(ActionFrame frame, Transform part)
        {
            Vector3 inputAxis = frame.Desktop ? -view.transform.forward : turnAxis;
            if (TurnOffset(frame, part.position, inputAxis, out Vector3 offset))
            {
                float arc = Vector3.SignedAngle(turnOffset, offset, inputAxis);
                turnOffset = offset;
                if (Mathf.Abs(arc) <= 70)
                {
                    int previousTurn = Mathf.FloorToInt(turnDegrees / 360f);
                    turnDegrees = Mathf.Clamp(turnDegrees + arc, 0, TurnLimit(current));
                    if (turnDegrees >= TurnLimit(current) - 2f) turnDegrees = TurnLimit(current);
                    int detent = Mathf.FloorToInt(turnDegrees / 360f);
                    if (detent > previousTurn && detent > highestDetent)
                    {
                        highestDetent = detent;
                        if (Time.unscaledTime - lastDetentAt >= .14f)
                        {
                            lastDetentAt = Time.unscaledTime;
                            SoundAt(part.position + turnAxis*TurnFaceDepth(), latchClick, .28f);
                        }
                    }
                }
                part.rotation = Quaternion.AngleAxis(turnDegrees, turnAxis) * turnOrigin;
            }
            refit = turnDegrees / TurnLimit(current);
            if (current == Beat.Align)
                driveSeat.localPosition = initial[driveSeat].Position + Vector3.right * (.06f * refit);
            ShowTurn(part, true);
        }

        void ShowTurn(Transform part, bool moving)
        {
            Vector3 axis = moving ? turnAxis : FacingTurnAxis(part);
            Vector3 up = Vector3.ProjectOnPlane(view.transform.up, axis).normalized;
            if (up.sqrMagnitude < .01f) up = view.transform.forward;
            turnTrack.transform.SetPositionAndRotation(part.position + axis * TurnFaceDepth(),
                Quaternion.LookRotation(-axis, up));
            float radius = TurnRadius(current) + .013f;
            float fraction = Mathf.Clamp01(turnDegrees / TurnLimit(current));
            GaugeArc(turnTrack, radius, 1);
            GaugeArc(turnFill, radius, fraction);
            Tint(turnTrack, moving ? new Color(.24f,.42f,.49f) : new Color(.57f,.38f,.21f));
            Tint(turnFill, fraction >= 1f ? ReadyColor : TargetColor);
            turnTrack.enabled = fraction < 1f;
            turnFill.enabled = fraction > 0;
            if (current == Beat.Focus)
            {
                Vector3 axisForward = BeamForward();
                Vector3 spot = beamAxis.position + axisForward * .22f;
                Color beamColor = Color.Lerp(TargetColor, ReadyColor, fraction);
                focusSpot.transform.SetPositionAndRotation(spot, Quaternion.LookRotation(axisForward));
                GaugeArc(focusSpot, Mathf.Lerp(.049f, .008f, fraction), 1f);
                Tint(focusSpot, beamColor);
                focusSpot.enabled = true;
                lightBeam.SetPosition(0, beamAxis.position);
                lightBeam.SetPosition(1, spot);
                Tint(lightBeam, beamColor);
                lightBeam.enabled = true;
            }
        }

        void ApplyPartTravel(Transform part, float fraction)
        {
            if (part == hatch)
                part.rotation = Quaternion.AngleAxis((current == Beat.CloseHatch ? -68 : 68) * fraction,
                    city.up) * heldRotation;
            else
                part.position = heldStart + slideVector * (fraction * travel);
            if (part == wedge)
                part.position += city.TransformVector(Vector3.up * (6f * fraction * (1f - fraction)));
            if (part == flag) SetExteriorFlag(fraction);
            if (part == key) SetClutchTravel(fraction);
            if (part == hatch && current == Beat.CloseHatch) SetInspectionSignal(1f - fraction);
        }

        void SetClutchTravel(float fraction)
        {
            // The aligned bearing is already 6 cm along the journal. The locator's steel
            // linkage slides its sleeve the final key stroke toward the input pinion.
            Vector3 seat = initial[driveSeat].Position + Vector3.right * .06f;
            float direction = Mathf.Sign(driveSeat.parent.InverseTransformPoint(pinion.position).x - seat.x);
            driveSeat.localPosition = seat + Vector3.right * (direction * .075f * fraction);
        }

        void SetInspectionSignal(float fraction)
        {
            flag.localPosition = initial[flag].Position + flag.parent.InverseTransformDirection(city.up) * (.13f * fraction);
            SetExteriorFlag(fraction);
        }

        void RestoreInterruptedPart(Transform part)
        {
            if (!IsTurn(current)) part.SetPositionAndRotation(heldStart, heldRotation);
            if (part == flag) SetExteriorFlag(0);
            if (part == key) SetClutchTravel(0);
            if (part == hatch && current == Beat.CloseHatch) SetInspectionSignal(1);
        }

        void SetExteriorFlag(float fraction)
        {
            if (exteriorFlag == null) return;
            exteriorFlag.localPosition = initial[exteriorFlag].Position + Vector3.up * (fraction * 1.45f);
            exteriorFlag.gameObject.SetActive(fraction > .1f);
        }

        void ShowTravel(Vector3 axis, bool ready)
        {
            Vector3 end = guideStart + axis * travel;
            Vector3 back = end - axis * .018f;
            Vector3 cross = Vector3.Cross(axis, view.transform.forward).normalized * .010f;
            dragGuide.SetPosition(0, guideStart);
            dragGuide.SetPosition(1, end);
            dragGuide.SetPosition(2, back + cross);
            dragGuide.SetPosition(3, end);
            dragGuide.SetPosition(4, back - cross);
            Tint(dragGuide, ready ? ReadyColor : TargetColor);
            dragGuide.enabled = true;
        }

        float TurnFaceDepth() => current == Beat.Align ? .074f : current == Beat.Calibrate ? .020f : .039f;

        Transform MountOutline(string label, float radius)
        {
            var outline = Gauge(label, transform, .0025f);
            GaugeArc(outline, radius, 1);
            outline.enabled = true;
            outline.gameObject.SetActive(false);
            return outline.transform;
        }

        internal static bool FitsSeat(bool isBridge, float distance) =>
            distance <= (isBridge ? BridgeSeatRadius : .037f);

        string BridgeHint(Vector3 remaining)
        {
            if (desktop || remaining.sqrMagnitude > .10f*.10f) return "对准两端榫口";
            float depth = Vector3.Dot(remaining,seatedForward);
            float lateral = Vector3.Dot(remaining,Vector3.Cross(Vector3.up,seatedForward));
            if (Mathf.Abs(remaining.y) > Mathf.Max(Mathf.Abs(depth),Mathf.Abs(lateral)))
                return remaining.y > 0 ? "稍微抬高" : "稍微放低";
            if (Mathf.Abs(depth) > Mathf.Abs(lateral)) return depth > 0 ? "往前送一点" : "往回收一点";
            return lateral > 0 ? "往右一点" : "往左一点";
        }

        void UpdateCrossing(float dt)
        {
            if (current != Beat.EnterB || livingTown == null || surveyOpen || fadeStart >= 0 || paused)
            {
                crossingLight.gameObject.SetActive(false);
                if (streetSteps.isPlaying) streetSteps.Stop();
                crossingAge = 2f;
                return;
            }
            var walker=livingTown.LeadWalker;
            if(walker==null)return;
            streetSteps.transform.position=walker.position;
            if (!crossingHeard)
            {
                crossingHeard = true;
                crossingAge = 0;
                streetSteps.volume=.48f*MechanismMix();
                streetSteps.Play();
            }
            crossingAge += dt;
            quarter?.Rail(reducedMotion ? 9 : Mathf.Min(9,1+(int)(crossingAge*11)));
            float lift=reducedMotion ? 0 : .055f*Mathf.Sin(crossingAge*14f);
            crossingLight.gameObject.SetActive(true);
            crossingLight.position = walker.position + city.lossyScale.x * (walker.right*.44f+walker.forward*.3f+Vector3.up*(1.24f+lift));
            crossingLight.rotation=walker.rotation;
        }

        void ShowPlacement(Transform part, bool ready)
        {
            Color color = ready ? ReadyColor : TargetColor;
            bool isBridge = part == bridge;
            landingMarker.gameObject.SetActive(!isBridge);
            if (isBridge)
            {
                for (int i = 0; i < socketMarkers.Length; i++)
                {
                    var marker = socketMarkers[i];
                    marker.SetPositionAndRotation(bridgeSockets[i].position + Vector3.up * .006f,
                        Quaternion.LookRotation(Vector3.up, seatedForward));
                    marker.gameObject.SetActive(true);
                    Tint(marker.GetComponent<Renderer>(), color);
                }
            }
            else
            {
                landingMarker.position = DropMarker(part);
                float proximity = part == plate && held == plate
                    ? Mathf.InverseLerp(.16f,.037f,Vector3.Distance(part.position,landingMarker.position)) : 0f;
                landingMarker.localScale = Vector3.one * (1f - .32f * proximity);
                Vector3 normal = part == plate ? Vector3.up : BeamForward();
                landingMarker.rotation = Quaternion.FromToRotation(Vector3.forward, normal);
                Tint(landingMarker.GetComponent<Renderer>(), color);
            }
        }

        void Tint(Renderer renderer, Color color)
        {
            guideColor.SetColor(BaseColor, color);
            renderer.SetPropertyBlock(guideColor);
        }

        Vector3 GripPosition(ActionFrame f) => f.Desktop ? f.Cursor.GetPoint(desktopDepth) : f.Right;
        Vector3 DesktopGrip(Ray ray, float depth)
        {
            float forward = Mathf.Max(.2f, Vector3.Dot(view.transform.forward, ray.direction));
            return ray.GetPoint(depth / forward);
        }

        static bool NearGrab(ActionFrame frame, Transform point, float reach)
        {
            if (!frame.Desktop) return Vector3.Distance(frame.Right, point.position) < reach;
            float z = Vector3.Dot(point.position - frame.Cursor.origin, frame.Cursor.direction);
            return z > 0 && z < 2.7f && Vector3.Distance(frame.Cursor.GetPoint(z), point.position) < reach;
        }

        void Target(out Transform part, out Transform handle, out bool fits)
        {
            part = current switch
            {
                Beat.Inspect => repair, Beat.FitBridge => bridge, Beat.Align => benchWheel, Beat.Key => key,
                Beat.Flag => flag, Beat.OpenHatch or Beat.CloseHatch => hatch, Beat.Wedge => wedge,
                Beat.Calibrate => ring, Beat.Photo => plate, Beat.Lens or Beat.Focus => lens,
                _ => null
            };
            handle = part == bridge ? bridgeGrip : part == wedge ? wedgePull : part == hatch ? hatchPull : part;
            fits = part == bridge || current == Beat.Lens || part == plate;
        }

        Vector3 DropMarker(Transform part)
        {
            if (part == bridge)
            {
                LocalPose p = initial[bridge];
                return p.Parent.TransformPoint(p.Position) + bridgeGrip.position - bridge.position;
            }
            if (part == lens) return beamAxis.position;
            return referencePlate.position + Vector3.up * .012f;
        }

        void Slide(out Vector3 axis, out float distance)
        {
            if (current == Beat.Wedge)
            {
                Vector3 stroke = wedgeTray.position - initial[wedge].Parent.TransformPoint(initial[wedge].Position);
                distance = stroke.magnitude;
                axis = stroke.normalized;
                return;
            }
            axis = current switch
            {
                Beat.Inspect => (repairSeat.position - initial[repair].Parent.TransformPoint(initial[repair].Position)).normalized,
                Beat.Flag => Vector3.up,
                Beat.Key => Vector3.Dot(city.right, driveSeat.position - key.position) >= 0 ? city.right : -city.right,
                _ => Vector3.Cross(Vector3.up, seatedForward)
            };
            distance = current switch
            {
                Beat.Inspect => .06f, Beat.OpenHatch or Beat.CloseHatch => .09f,
                Beat.Flag => .13f, Beat.Key => .075f, _ => .1f
            };
        }

        void FinishPart(Transform part)
        {
            switch (current)
            {
                case Beat.FitBridge:
                    Restore(bridge);
                    repaired = true;
                    livingTown?.SetBridgeOpen(true);
                    quarter?.Repaired(true);
                    break;
                case Beat.Align:
                    driveSeat.localPosition = initial[driveSeat].Position + Vector3.right * .06f;
                    break;
                case Beat.Wedge:
                    wedge.position = wedgeTray.position;
                    wedgeParked = true;
                    break;
                case Beat.CloseHatch:
                    Restore(hatch);
                    running = true;
                    break;
                case Beat.Photo:
                    plate.position = DropMarker(plate);
                    lens.SetParent(transform, true);
                    lens.localScale = Vector3.one * initialLensScale;
                    break;
                case Beat.Lens:
                    lens.SetParent(lamp, true);
                    lens.position = beamAxis.position;
                    break;
            }
        }

        static bool IsTransit(Beat beat) => beat is Beat.EnterA or Beat.ReturnA or Beat.EnterB or
            Beat.ReturnB or Beat.EnterC or Beat.EnterD or Beat.ReturnD or Beat.Launch;

        static int Place(Beat beat) => beat switch
        {
            Beat.Inspect or Beat.ReturnA => 1,
            Beat.Align or Beat.Key or Beat.Flag or Beat.ReturnB => 2,
            Beat.Dock or Beat.Calibrate or Beat.EnterD => 3,
            Beat.Photo or Beat.ReturnD => 4,
            Beat.Asteroid or Beat.Victory => 5,
            _ => 0
        };

        void Next() => Enter(current + 1, false);

        static int ScaleCrossing(int from, int to) =>
            from == 0 && to >= 1 && to <= 4 ? to : to == 0 && from >= 1 && from <= 4 ? from : 0;

        Transform ScaleLandmark(int station) => station == 4 ? referencePlate : StationWorkpiece(station);

        void ShowScaleWitness(int station)
        {
            Transform landmark = ScaleLandmark(station);
            // Upright survey mark on the same bridge fitting, bearing, optical bench or
            // photographic reference plate. Small-scale linework retains a readable thickness.
            float scale = city.lossyScale.x;
            float radius = Mathf.Max(.012f, (station == 2 ? .19f : .09f) * scale);
            bool tabletop = scale < .1f;
            bool bearingBadge = tabletop && station == 2;
            Vector3 anchor = bearingBadge ? stationPlates[1].bounds.center : landmark.position;
            Vector3 towardEye = (view.transform.position - anchor).normalized;
            scaleWitness.transform.SetPositionAndRotation(anchor + towardEye * (radius * .30f),
                Quaternion.LookRotation(-towardEye, Vector3.up));
            scaleWitness.startWidth = scaleWitness.endWidth = tabletop ? .0018f : .0028f;
            scaleWitness.positionCount = 3;
            scaleWitness.SetPosition(0, new Vector3((tabletop ? -.85f : .68f)*radius, -.88f*radius, 0));
            scaleWitness.SetPosition(1, new Vector3(radius, -.88f*radius, 0));
            scaleWitness.SetPosition(2, new Vector3(radius, (tabletop ? -.12f : -.55f)*radius, 0));
            Tint(scaleWitness, new Color(.92f,.63f,.31f));
            scaleWitness.enabled = true;
        }

        void Enter(Beat beat, bool newRun)
        {
            ChangePicoStation(beat,newRun);
            if(streetSteps!=null) streetSteps.Stop();
            if(beat!=Beat.EnterB)quarter?.Rail(0);
            if (newRun) {crossingHeard=false;quarter?.Repaired(false);quarter?.ResetDock();}
            crossingAge = 2f;
            if (crossingLight != null) crossingLight.gameObject.SetActive(false);
            highestDetent = 0;
            double transitionStart = MeasurePerformance ? Time.realtimeSinceStartupAsDouble : 0;
            int previous = Place(current);
            current = beat;
            arrivalStation = newRun ? 0 : ScaleCrossing(previous, Place(beat));
            arrivalTimeLeft = arrivalStation > 0 ? 1.6f : 0;
            turnDegrees = 0;
            UpdateMachineMap(beat);
            lamp.gameObject.SetActive(NeedsLamp(beat));
            if (lampParts != null)
            {
                for (int i = 0; i < lampParts.Length; i++)
                    lampParts[i].gameObject.layer = IsTransit(beat) ? desktopToolsLayer : lampLayers[i];
            }
            stageTime = Time.unscaledTime;
            HideGuides();
            if (newRun || previous != Place(beat)) Layout();
            if (bridgeCradle != null) bridgeCradle.gameObject.SetActive(beat == Beat.FitBridge);
            bool atHatch = beat is Beat.OpenHatch or Beat.Wedge or Beat.CloseHatch || beat == Beat.EnterC && wedgeParked;
            wedgeTray.gameObject.SetActive(atHatch);
            wedge.gameObject.SetActive(!wedgeParked || atHatch);
            wedgeBlade.localScale = Vector3.one * (atHatch ? 7f : 1f);
            wedgePull.parent.gameObject.SetActive(beat == Beat.Wedge || atHatch && wedgeParked);
            hatchPull.parent.gameObject.SetActive(beat is Beat.OpenHatch or Beat.CloseHatch);
            bridgeCarryHandle.gameObject.SetActive(beat == Beat.FitBridge);
            // During deck installation the bearing wayfinder is parked beside stop B on
            // the same gallery floor. At its customary position its post masks the west seat.
            bearingWayfinder.localPosition = beat == Beat.FitBridge
                ? bearingWayfinderHome + new Vector3(2.45f,0,-3.5f) : bearingWayfinderHome;
            if (beat == Beat.Lens)
            {
                lens.gameObject.SetActive(true);
                lens.position = Anchor(-.22f, -.40f, .48f);
            }
            if (beat == Beat.Victory)
            {
                asteroid.gameObject.SetActive(false);
                meteors.gameObject.SetActive(true);
            }
            var audio = VoiceCues[(int)beat];
            spokenCaption = GearTownConversation.ReadCaption(audio);
            if (!SmokeRequested && !newRun)
            {
                int shot = beat switch
                {
                    Beat.Inspect => 2, Beat.ReturnA => 3, Beat.FitBridge => 4, Beat.Align => 5,
                    Beat.EnterC => 6, Beat.EnterD => 7, Beat.ReturnD => 8, Beat.Asteroid => 9,
                    _ => 0
                };
                if (shot > 0) PlayFilm(shot);
            }
            voice.Stop();
            waitingForCurrentVoice = audio != null && warmVoice != null && warmVoiceBeat == (int)beat;
            voice.clip = audio == null || waitingForCurrentVoice ? null : Resources.Load<AudioClip>("StarQuestDialogue/" + audio);
            voicePending = waitingForCurrentVoice || voice.clip != null;
            SetScore();
            if (MeasurePerformance)
                transitionMs[transitionSamples++ % transitionMs.Length] = (float)((Time.realtimeSinceStartupAsDouble-transitionStart)*1000);
            Debug.Log($"STARQUEST CAMPAIGN: {beat}; stop={Place(beat)}; cityScale={city.localScale.x:F3}");
        }

        void PlayFilm(int shot)
        {
            BeginScenicBeat(shot);
            partTag.gameObject.SetActive(false);
            stationLight.enabled = false;
            scaleWitness.enabled = false;
            voice.Stop();
            PresentPalm(default);
        }

        void TryStartEnding()
        {
            if (current != Beat.Victory || endingStarted) return;
            float elapsed = Time.unscaledTime - stageTime;
            if (elapsed < 5.2f) return;
            endingStarted = true;
            PlayFilm(10);
        }

        void SetCalibrationCradle()
        {
            var authoredCradle = dock.Find("Two-post optical cradle, Tripo");
            if (authoredCradle == null) return;
            foreach (var surface in dock.GetComponentsInChildren<Renderer>(true))
            {
                if (!surface.transform.IsChildOf(authoredCradle) && !surface.transform.IsChildOf(ring))
                    surface.enabled = false;
            }
            // Leave air between the optical cradle and the fixed charge gauge on the bench.
            Vector3 stationForward = Horizontal(looks[2].position - stops[2].position);
            Vector3 offset = -.18f * Vector3.Cross(Vector3.up, stationForward);
            dock.position += offset;
            if (!ring.IsChildOf(dock)) ring.position += offset;
        }

        void WarmNextVoice()
        {
            int next = (int)current + 1;
            if (waitingForCurrentVoice) return;
            if (warmVoice != null)
            {
                if (warmVoiceBeat == next || !warmVoice.isDone) return;
                warmVoice = null;
                warmVoiceBeat = -1;
            }
            if (next >= VoiceCues.Length || VoiceCues[next] == null) return;
            warmVoiceBeat = next;
            warmVoice = Resources.LoadAsync<AudioClip>("StarQuestDialogue/" + VoiceCues[next]);
        }

        bool TryStartBeatVoice()
        {
            if (cinema.Active || !voicePending) return false;
            if (waitingForCurrentVoice)
            {
                if (!warmVoice.isDone) return false;
                voice.clip = warmVoice.asset as AudioClip;
                warmVoice = null;
                warmVoiceBeat = -1;
                waitingForCurrentVoice = false;
            }
            voicePending = false;
            if (voice.clip == null) return false;
            DialogueStartVoice();
            voice.Play();
            return true;
        }

        void SoundAt(Vector3 position, AudioClip clip, float level)
        {
            if (cinema.Active || clip == null) return;
            effects.transform.position = position;
            effects.clip = clip;
            mechanismLevel = level;
            effects.volume = level * MechanismMix();
            effects.Play();
        }

        float MechanismMix()
        {
            if (cinema.Active) return 0;
            if (voicePending || voice.isPlaying) return .42f;
            foreach (var pair in conversations) if (pair.Speaking) return .55f;
            return 1f;
        }

        void UpdateMechanismAudio(float dt)
        {
            if (effects.isPlaying)
                effects.volume = Mathf.MoveTowards(effects.volume, mechanismLevel*MechanismMix(), 7f*dt);
        }

        void SetScore()
        {
            var tune = current == Beat.Victory ? "JingleBells"
                : Place(current) == 5 || Place(current) == 4 ? "Q34"
                : Place(current) == 0 ? "DeckTheHalls" : "Q20";
            if (playingTune == tune && score.clip != null) return;
            var clip = Resources.Load<AudioClip>("StarQuestMusic/" + tune);
            playingTune = tune;
            score.clip = clip;
            if (clip != null) score.Play();
        }

        static string TimingSummary(float[] values, int samples)
        {
            int count = Mathf.Min(values.Length, samples);
            if (count == 0) return "no samples";
            var sorted = new float[count];
            Array.Copy(values, sorted, count);
            Array.Sort(sorted);
            return $"n={count} p95={sorted[Mathf.CeilToInt(count*.95f)-1]:F2}ms max={sorted[count-1]:F2}ms";
        }

        void OnApplicationQuit()
        {
            if (MeasurePerformance)
                Debug.Log($"STARQUEST TIMINGS: frame intervals ({TimingSummary(frameMs, frameSamples)}); synchronous beat entry ({TimingSummary(transitionMs, transitionSamples)}).");
        }

        static int MapStation(Beat beat) => beat switch
        {
            Beat.EnterA or Beat.Inspect or Beat.ReturnA or Beat.FitBridge => 0,
            Beat.EnterB or Beat.Align or Beat.Key or Beat.Flag or Beat.ReturnB or Beat.OpenHatch or Beat.Wedge or Beat.CloseHatch => 1,
            Beat.EnterC or Beat.Dock or Beat.Calibrate => 2,
            Beat.EnterD or Beat.Photo or Beat.ReturnD => 3,
            _ => -1
        };

        internal int NearestResidentStation(Vector3 point)
        {
            int closest = 0;
            for (int i = 1; i < stops.Length; i++)
                if ((point-stops[i].position).sqrMagnitude < (point-stops[closest].position).sqrMagnitude) closest = i;
            return closest + 1;
        }

        internal bool ResidentSiteActive(int station) => station >= 1 && station <= 4 &&
            Place(current) == station && !paused && !cinema.Active && fadeStart < 0 && clockwork == null;

        internal Vector3 ResidentWorkPoint(int station) => StationWorkpiece(station).position;

        void UpdateMachineMap(Beat beat)
        {
            if (mapVault == null) return;
            mapVault.sharedMesh = Place(beat) == 0 ? cutawayVault : completeVault;
            for (int i = 0; i < stationPlates.Length; i++)
                Tint(stationPlates[i], i == MapStation(beat) ? new Color(.77f,.34f,.085f) : new Color(.09f,.18f,.21f));
        }

        void Layout()
        {
            UnmountPicoArt();
            if (vrPrompt != null)
            {
                // Keep the help card beside the work and leave the centre free when turning or leaning.
                Vector3 direction = Quaternion.AngleAxis(47f, Vector3.up) * seatedForward;
                Quaternion orientation = Quaternion.LookRotation(direction, Vector3.up);
                Vector3 card = seatedEye + direction * .64f;
                vrPrompt.transform.SetPositionAndRotation(card + Vector3.up * .055f, orientation);
                vrSubtitle.transform.SetPositionAndRotation(card - Vector3.up * .075f, orientation);
            }
            if (desktop)
            {
                desktopLean = Vector2.zero;
                view.transform.position = seatedEye;
            }
            int station = townEnding && current == Beat.Victory ? 1 + nightStop : Place(current);
            bool fullTown = station > 0 && station < 5;
            bool inOrbit = station == 5;
            SetTownSky(inOrbit);
            table.gameObject.SetActive(station == 0);
            if (tabletopRoom != null) tabletopRoom.gameObject.SetActive(station == 0);
            city.gameObject.SetActive(!inOrbit);
            space.gameObject.SetActive(inOrbit);
            lamp.gameObject.SetActive(NeedsLamp(current));
            view.backgroundColor = inOrbit ? orbitSky : roomSky;
            if (inOrbit)
            {
                var rotation = Quaternion.LookRotation(seatedForward);
                space.rotation = rotation;
                space.position += seatedEye - orbitOrigin.position;
                asteroid.gameObject.SetActive(current != Beat.Victory);
                if (current == Beat.Asteroid) PlaceOrbitTarget();
                meteors.gameObject.SetActive(current == Beat.Victory);
            }
            else
            {
                city.localScale = Vector3.one * (fullTown ? 1f : .01f);
                Vector3 worldFacing = WatchingNight ? NightForward : seatedForward;
                if (fullTown)
                {
                    Transform anchor = stops[station - 1];
                    var targetDirection = Horizontal(looks[station-1].position - anchor.position);
                    city.rotation = Quaternion.FromToRotation(targetDirection, worldFacing) * city.rotation;
                    city.position += seatedEye - Vector3.up * 1.18f - anchor.position;
                    if (station == 2)
                    {
                        Vector3 toWheel = Vector3.ProjectOnPlane(benchWheel.position - seatedEye, Vector3.up);
                        float approach = Mathf.Clamp(toWheel.magnitude - .46f, 0, .12f);
                        city.position -= toWheel.normalized * approach;
                    }
                }
                else
                {
                    Vector3 point = current is Beat.OpenHatch or Beat.Wedge or Beat.CloseHatch or Beat.EnterC
                        ? tabletopWedge : current is Beat.FitBridge or Beat.EnterB ? tabletopBridge
                        : city.InverseTransformPoint(repair.position);
                    city.rotation = Quaternion.LookRotation(-worldFacing);
                    float machineSide = Mathf.Sign(city.InverseTransformPoint(flywheel.position).x);
                    if (current == Beat.EnterA)
                    {
                        // Three-quarter approach from the flywheel side of the open shed.
                        float side = Mathf.Sign(city.InverseTransformPoint(flywheel.position).x);
                        city.rotation *= Quaternion.Euler(0, -side * 28f, 0);
                    }
                    else if (current == Beat.FitBridge)
                        city.rotation *= Quaternion.Euler(0, -machineSide * 20f, 0);
                    else if (current is Beat.OpenHatch or Beat.Wedge or Beat.CloseHatch)
                        city.rotation *= Quaternion.Euler(0, -machineSide * 56f, 0);
                    Vector3 workCenter = current == Beat.FitBridge ? Anchor(0, -.33f, .46f)
                        : current is Beat.OpenHatch or Beat.Wedge or Beat.CloseHatch ? Anchor(0, -.22f, .425f)
                        : Anchor(0, -.42f, desktop ? .56f : .78f);
                    city.position += workCenter - city.TransformPoint(point);
                    table.position = city.TransformPoint(new Vector3(0, -2.75f, -28)) - Vector3.up * .032f;
                    table.rotation = city.rotation;
                    if (tabletopRoom != null)
                        tabletopRoom.SetPositionAndRotation(table.position + Vector3.up * table.localScale.y * .5f,
                            Quaternion.LookRotation(seatedForward));
                }
                bridge.gameObject.SetActive(repaired || current == Beat.FitBridge);
                if (current == Beat.FitBridge) PutBridgeOnCradle();
                if (current is Beat.Calibrate or Beat.EnterD) AimLamp(dock.position,dock.forward);
                else RestLamp();
                if (current == Beat.Lens && !lens.IsChildOf(lamp))
                    lens.position = Anchor(-.22f,-.40f,.48f);
            }
            if (desktop)
            {
                yaw = Mathf.Atan2(seatedForward.x, seatedForward.z) * Mathf.Rad2Deg;
                pitch = fullTown || inOrbit ? 6 : 25;
                if (townEnding) pitch = -8f;
                else if (fullTown)
                {
                    // Compose the starting desktop view with the reachable control in its lower third.
                    Vector3 toControl = StationWorkpiece(station).position - view.transform.position;
                    float controlYaw = Mathf.Atan2(toControl.x, toControl.z) * Mathf.Rad2Deg;
                    float yawGap = Mathf.DeltaAngle(yaw, controlYaw);
                    float yawMargin = station == 2 ? 15f : 24f;
                    yaw += yawGap - Mathf.Clamp(yawGap, -yawMargin, yawMargin);
                    float controlPitch = Mathf.Atan2(-toControl.y,
                        new Vector2(toControl.x, toControl.z).magnitude) * Mathf.Rad2Deg;
                    pitch = Mathf.Clamp(controlPitch - 14f, 12f, 35f);
                }
                else if (current == Beat.FitBridge && bridgeCradle != null)
                {
                    Vector3 eye = view.transform.position;
                    Vector3 socketCenter = (bridgeSockets[0].position + bridgeSockets[1].position) * .5f;
                    Vector3 facing = ((socketCenter - eye).normalized + (bridgeGrip.position - eye).normalized).normalized;
                    yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
                    pitch = Mathf.Atan2(-facing.y, new Vector2(facing.x, facing.z).magnitude) * Mathf.Rad2Deg;
                }
                view.transform.localRotation = Quaternion.Euler(pitch, yaw, 0);
            }
        }

        void PutBridgeOnCradle()
        {
            Restore(bridge);
            bridge.gameObject.SetActive(true);
            // The workstand sits on the quay in front of the engine. Both hands can reach
            // it without leaning over the whole table, and the span travels across the view.
            Vector3 seatCentre = (bridgeSockets[0].position + bridgeSockets[1].position) * .5f;
            Vector3 front = seatCentre + Vector3.Cross(Vector3.up, seatedForward) * .12f
                - seatedForward * .22f;
            front.y = city.TransformPoint(new Vector3(0, .1f, 0)).y;
            if (bridgeCradle != null)
            {
                bridgeCradle.SetPositionAndRotation(front, bridge.rotation);
                bridgeCradle.localScale = new Vector3(.81f, .60f, .84f);
                front += Vector3.up * (.127f * bridgeCradle.localScale.y);
            }
            float lowest = float.PositiveInfinity;
            foreach (var renderer in bridge.GetComponentsInChildren<Renderer>())
                lowest = Mathf.Min(lowest, renderer.bounds.min.y);
            Vector3 offset = front - bridgeGrip.position;
            offset.y = float.IsPositiveInfinity(lowest) ? 0 : front.y - lowest;
            bridge.position += offset;
        }

        void CreateMaintenanceHandles()
        {
            var materials = bridgeCradle.GetComponentsInChildren<MeshRenderer>(true);
            var hardware = Array.Find(materials, r => r.sharedMaterial != null &&
                r.sharedMaterial.name.IndexOf("brass", StringComparison.OrdinalIgnoreCase) >= 0);
            var metal = hardware != null ? hardware.sharedMaterial : markerMaterial;
            var wood = materials[0].sharedMaterial;
            // R4e socket end plates are 0.24 above the locator at z = +/-1.20.
            // The same four bevelled hex heads remain when the town changes scale.
            var bolts = new List<Vector3>();
            var faces = new List<int>();
            foreach(int endSign in new[]{-1,1})
            foreach(int column in new[]{-1,1})
            {
                int first=bolts.Count;
                for(int ringIndex=0;ringIndex<3;ringIndex++)
                for(int k=0;k<6;k++)
                {
                    float angle = k*Mathf.PI/3;
                    float r=ringIndex==2?.039f:.054f;
                    bolts.Add(new Vector3(column*.105f+r*Mathf.Cos(angle),.238f+ringIndex*.014f,
                        endSign*1.20f+r*Mathf.Sin(angle)));
                }
                for(int i=0;i<12;i++)
                {
                    int a=first+i,b=i%6==5?a-5:a+1;
                    faces.AddRange(new[]{a,a+6,b,b,a+6,b+6});
                }
                for(int i=1;i<5;i++)faces.AddRange(new[]{first+12,first+13+i,first+12+i});
            }
            bridgeFasteners=new Mesh {name="Mortise fasteners"};
            bridgeFasteners.SetVertices(bolts);bridgeFasteners.SetTriangles(faces,0);
            bridgeFasteners.RecalculateNormals();
            foreach(var socket in bridgeSockets)
            {
                var cap=new GameObject("Socket brasswork",typeof(MeshFilter),typeof(MeshRenderer));
                cap.transform.SetParent(socket,false);
                cap.GetComponent<MeshFilter>().sharedMesh=bridgeFasteners;
                var caps=cap.GetComponent<MeshRenderer>();
                caps.sharedMaterial=metal;
                caps.shadowCastingMode=ShadowCastingMode.Off;
            }
            float side = Mathf.Sign(city.InverseTransformPoint(wedge.position).x);
            // Dimensions are town metres. The 1:100 miniature has a 31 mm T grip.
            // Hide the removable giant's extensions when the player is in the street.
            Transform Lever(Transform parent, Vector3 end, float width, bool transverse = false)
            {
                var assembly = new GameObject("Removable maintenance lever").transform;
                assembly.SetParent(parent, false);
                void Turned(string label, Vector3 a, Vector3 b, float radius, Material material)
                {
                    var shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    shaft.name = label;
                    var collider = shaft.GetComponent<Collider>();
                    collider.enabled = false;
                    Destroy(collider);
                    shaft.transform.SetParent(assembly, false);
                    shaft.transform.localPosition = (a + b) * .5f;
                    shaft.transform.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
                    shaft.transform.localScale = new Vector3(radius * 2, (b-a).magnitude * .5f, radius * 2);
                    shaft.GetComponent<Renderer>().sharedMaterial = material;
                }
                Turned("Tapered spindle", Vector3.zero, end, .23f, metal);
                Vector3 cross = (transverse ? Vector3.right : Vector3.forward) * (width * .5f);
                Turned("Walnut cross grip", end-cross, end+cross, .42f, wood);
                Turned("Pinned centre collar", end-cross*.13f, end+cross*.13f, .48f, metal);
                // Turned ferrules follow the grip axis. Stay inside the collar's envelope.
                foreach (int sign in new[]{-1,1})
                {
                    Vector3 edge = cross * sign;
                    Turned("Brass ferrule",end+edge*.83f,end+edge*.97f,.45f,metal);
                    Turned("Inlaid band",end+edge*.71f,end+edge*.745f,.433f,metal);
                }
                var grip = new GameObject("Pinch centre").transform;
                grip.SetParent(assembly, false);
                grip.localPosition = end;
                return grip;
            }
            wedgePull = Lever(wedge, new Vector3(side*3.5f, 2.95f, 0), 3.1f);
            // Scale the existing centred Tripo mesh around its pivot for the giant's bench.
            var art = Node(wedge, "JammedFlywheelWedge");
            wedgeBlade = new GameObject("Wedge blade mount").transform;
            wedgeBlade.SetParent(wedge, false);
            art.SetParent(wedgeBlade, false);
            wedgeBlade.localScale = Vector3.one * 7f;
            Vector3 bladeCentre = city.InverseTransformPoint(wedge.position);
            float bottom = float.PositiveInfinity;
            foreach (var renderer in art.GetComponentsInChildren<MeshRenderer>(true))
            {
                var toCity = city.worldToLocalMatrix * renderer.localToWorldMatrix;
                Bounds b = renderer.localBounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i&1)==0 ? b.min.x : b.max.x, (i&2)==0 ? b.min.y : b.max.y,
                        (i&4)==0 ? b.min.z : b.max.z);
                    bottom = Mathf.Min(bottom, toCity.MultiplyPoint3x4(corner).y - bladeCentre.y);
                }
            }
            wedgeTray = new GameObject("Hatch side catch tray").transform;
            wedgeTray.SetParent(city, false);
            wedgeTray.localPosition = bladeCentre + new Vector3(side*4.7f, 3.1f, 0);
            void TrayPiece(string label, Vector3 position, Vector3 size, Material surface)
            {
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.name = label;
                var collider = block.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                block.transform.SetParent(wedgeTray, false);
                block.transform.localPosition = position;
                block.transform.localScale = size;
                block.GetComponent<MeshRenderer>().sharedMaterial = surface;
            }
            TrayPiece("Oak bed", new Vector3(side*.9f,bottom-.18f,0), new Vector3(4.8f,.36f,3.4f), wood);
            foreach (int edge in new[]{-1,1})
            {
                TrayPiece("Brass keeper", new Vector3(side*.9f,bottom+.15f,edge*1.65f),
                    new Vector3(4.8f,.36f,.18f), metal);
                TrayPiece("Tray mounting arm", new Vector3(-side*1.8f,bottom-.48f,edge*1.1f),
                    new Vector3(4.8f,.28f,.28f), metal);
            }
            hatchPull = Lever(hatch, new Vector3(side*2.3f, .95f, 1.45f), 2.3f);
            // The deck is thin at giant scale. Pinch a removable lifting pin above its
            // front edge. Its spindle meets the deck, leaving the sockets visible below.
            var pin = Lever(bridge, new Vector3(0, 1.68f, .62f), 4.0f, true);
            bridgeCarryHandle = pin.parent;
            bridgeGrip.position = pin.position;
        }

        static bool NeedsLamp(Beat beat) => IsTransit(beat) || beat is Beat.Dock or Beat.Calibrate or Beat.Lens or Beat.Focus;

        Transform StationWorkpiece(int station) => station switch
        {
            1 => repair,
            2 => benchWheel,
            3 => dock,
            4 => plate,
            _ => throw new ArgumentOutOfRangeException(nameof(station))
        };

        Vector3 Anchor(float x, float y, float z) =>
            seatedEye + Vector3.Cross(Vector3.up, seatedForward) * x + Vector3.up * y + seatedForward * z;

        void RestLamp()
        {
            Vector3 rest = current == Beat.EnterA ? Anchor(.16f, -.18f, .40f) : Anchor(.20f, -.29f, .40f);
            if (!desktop && current == Beat.EnterA) rest = Anchor(.14f, -.18f, .58f);
            rest += Vector3.up * .055f;
            AimLamp(rest, seatedForward);
            ClearWorkSurface(lamp);
            restingLampGrip = lampGrip.position;
        }

        void ClearWorkSurface(Transform body) => body.position += Vector3.up * WorkSurfaceLift(body);

        float WorkSurfaceLift(Transform body)
        {
            Bounds bounds = default;
            bool found = false;
            foreach (var mesh in carriedMeshes[body])
            {
                if (!mesh.enabled || !mesh.gameObject.activeInHierarchy) continue;
                if (found) bounds.Encapsulate(mesh.bounds);
                else { bounds = mesh.bounds; found = true; }
            }
            if (!found) return 0;
            float lift = 0;
            foreach (var mesh in workSurfaces)
            {
                if (!mesh.enabled || !mesh.gameObject.activeInHierarchy || mesh.transform.IsChildOf(body)) continue;
                Bounds surface = mesh.bounds;
                if (surface.max.x <= bounds.min.x || surface.min.x >= bounds.max.x ||
                    surface.max.z <= bounds.min.z || surface.min.z >= bounds.max.z ||
                    surface.min.y > bounds.max.y || surface.max.y > bounds.center.y + .02f) continue;
                lift = Mathf.Max(lift, surface.max.y + .004f - bounds.min.y);
            }
            return lift;
        }

        void UpdateTaskLight(float dt)
        {
            int station = Place(current);
            if (station == 5 || cinema.Active || clockwork != null || fadeStart >= 0 || surveyOpen)
            {
                stationLight.enabled = false;
                return;
            }
            Vector3 work;
            if (IsTransit(current) || current == Beat.Dock)
                work = current == Beat.Dock && lampHeld ? dock.position : restingLampGrip;
            else
            {
                Target(out var part, out var handle, out bool fits);
                if (part == null) { stationLight.enabled = false; return; }
                work = held != null && fits ? DropMarker(part) : handle.position;
            }
            // A raking light from above the bench reaches the front surfaces of the hand
            // and fitting. The mounting direction stays fixed when the wearer looks around.
            bool miniature = station == 0;
            float height = miniature ? .15f : .27f;
            Vector3 right = Vector3.Cross(Vector3.up, seatedForward);
            Vector3 position = work + height * (Vector3.up - seatedForward*.72f - right*.42f);
            stationLight.transform.position = !stationLight.enabled || dt <= 0 ? position
                : Vector3.MoveTowards(stationLight.transform.position, position, 2.4f*dt);
            stationLight.range = miniature ? .44f : .85f;
            stationLight.intensity = miniature ? .034f : .22f;
            stationLight.enabled = true;
        }

        void Cancel()
        {
            CancelStall();
            if (held != null)
            {
                RestoreInterruptedPart(held);
                held = null;
            }
            if (lampHeld)
            {
                lampHeld = false;
                RestLamp();
            }
            if (lightBeam != null) lightBeam.enabled = false;
            chargeSeconds = 0;
            palmAimGrace = 0;
            if (palmRing != null) PresentPalm(default);
            HideGuides();
            refit = 0;
            Array.Clear(previousOrbitContacts, 0, previousOrbitContacts.Length);
        }

        void HideGuides()
        {
            lastLocalHint = null;
            if (stationLight != null) stationLight.enabled = false;
            if (graspMarker != null) graspMarker.gameObject.SetActive(false);
            if (landingMarker != null) landingMarker.gameObject.SetActive(false);
            if (dragGuide != null) dragGuide.enabled = false;
            if (turnTrack != null) turnTrack.enabled = turnFill.enabled = false;
            if (focusSpot != null) focusSpot.enabled = false;
            if (scaleWitness != null) scaleWitness.enabled = false;
            if (lightBeam != null) lightBeam.enabled = false;
            if (partTag != null) partTag.gameObject.SetActive(false);
            if (socketMarkers != null)
                foreach (var marker in socketMarkers) marker.gameObject.SetActive(false);
        }

        void Restore(Transform part)
        {
            var p = initial[part];
            part.SetParent(p.Parent, false);
            part.SetLocalPositionAndRotation(p.Position, p.Rotation);
            part.localScale = p.Scale;
            part.gameObject.SetActive(p.Active);
        }

        void Rotate(Transform part, Vector3 axis, float angle) =>
            part.localRotation = initial[part].Rotation * Quaternion.AngleAxis(angle, axis);

        const float OrbitTargetWidth = .08f;
        MeshCollider[] orbitSurfaces;
        readonly Vector3?[] previousOrbitContacts = new Vector3?[4];

        void PlaceOrbitTarget()
        {
            if (orbitSurfaces == null)
            {
                var surfaces = new List<MeshCollider>();
                foreach (var mesh in asteroid.GetComponentsInChildren<MeshFilter>())
                {
                    if (!mesh.sharedMesh || mesh.name == "Sun rim") continue;
                    var collider = mesh.GetComponent<MeshCollider>();
                    if (collider == null) collider = mesh.gameObject.AddComponent<MeshCollider>();
                    collider.sharedMesh = mesh.sharedMesh;
                    surfaces.Add(collider);
                }
                orbitSurfaces = surfaces.ToArray();
            }
            Array.Clear(previousOrbitContacts, 0, previousOrbitContacts.Length);
            asteroid.localScale = initial[asteroid].Scale;
            Physics.SyncTransforms();
            Bounds bounds = OrbitBounds();
            float width = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
            asteroid.localScale *= OrbitTargetWidth / Mathf.Max(.001f, width);
            Physics.SyncTransforms();
            asteroid.position += Anchor(0, -.15f, .40f) - OrbitBounds().center;
            Physics.SyncTransforms();
        }

        Bounds OrbitBounds()
        {
            var bounds = orbitSurfaces[0].bounds;
            for (int i = 1; i < orbitSurfaces.Length; i++) bounds.Encapsulate(orbitSurfaces[i].bounds);
            return bounds;
        }

        bool HitsOrbitTarget(Ray ray, float distance)
        {
            foreach (var surface in orbitSurfaces)
                if (surface.Raycast(ray, out _, distance)) return true;
            return false;
        }

        bool TappedOrbitTarget(int index, Vector3? point)
        {
            var previous = previousOrbitContacts[index];
            previousOrbitContacts[index] = point;
            if (!previous.HasValue || !point.HasValue) return false;
            Vector3 motion = point.Value - previous.Value;
            float distance = motion.magnitude;
            return distance > .0001f && distance < .5f &&
                HitsOrbitTarget(new Ray(previous.Value, motion / distance), distance + .008f);
        }

        void HandleAsteroid(ActionFrame f)
        {
            // Sample all four so both hands retain their motion history even on a hit.
            bool left = !f.Desktop && (TappedOrbitTarget(0,f.LeftPalmContact) | TappedOrbitTarget(2,f.LeftTipContact));
            bool right = !f.Desktop && (TappedOrbitTarget(1,f.RightPalmContact) | TappedOrbitTarget(3,f.RightTipContact));
            bool hit = f.Desktop ? f.Press && HitsOrbitTarget(f.Cursor,3f) : left || right;
            if (!hit) return;
            var bounds = OrbitBounds();
            var contact = bounds.center;
            CometHit(contact);
            var burst = contact + view.transform.right * (left == right || reducedMotion ? 0 : (left ? -.32f : .32f)*bounds.extents.x);
            foreach (var effect in meteors.GetComponentsInChildren<ParticleSystem>(true))
            {
                if (effect.name != "Impact sparks") continue;
                var sparks = Instantiate(effect, burst, effect.transform.rotation);
                var main = sparks.main;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                sparks.transform.localScale = Vector3.one * .085f;
                sparks.Play();
                Destroy(sparks.gameObject, 1.2f);
                break;
            }
            SoundAt(contact, seatingClunk, .62f);
            Next();
        }

        ActionFrame DesktopFrame()
        {
            var mouse = Mouse.current;
            var keyboard = Keyboard.current;
            if (mouse == null) return default;
            if (paused)
                return new ActionFrame {
                    Desktop = true, Tracked = true, PausePointer = PauseAim.Mouse,
                    Cursor = view.ScreenPointToRay(mouse.position.ReadValue()),
                    Press = mouse.leftButton.wasPressedThisFrame, Held = mouse.leftButton.isPressed,
                    Pause = keyboard?.escapeKey.wasPressedThisFrame ?? false,
                    Recenter = keyboard?.homeKey.wasPressedThisFrame ?? false
                };
            bool watchingFilm = cinema.Active;
            if (!watchingFilm && !paused && !surveyOpen && clockwork == null && mouse.rightButton.isPressed &&
                held == null && !lampHeld && !valveHeld)
            {
                var shift = mouse.delta.ReadValue();
                yaw += shift.x * .19f;
                pitch = Mathf.Clamp(pitch - shift.y * .19f, -68, 68);
                view.transform.localRotation = Quaternion.Euler(pitch, yaw, 0);
            }
            if (!watchingFilm && !paused && !surveyOpen && clockwork == null) HandleSeatedLean(mouse);
            bool leftDown = (keyboard?.qKey.wasPressedThisFrame ?? false) || mouse.backButton.wasPressedThisFrame;
            bool leftHeld = (keyboard?.qKey.isPressed ?? false) || mouse.backButton.isPressed;
            bool leftUp = !leftHeld && ((keyboard?.qKey.wasReleasedThisFrame ?? false) || mouse.backButton.wasReleasedThisFrame);
            SelectGraspHand(leftDown, mouse.leftButton.wasPressedThisFrame, true, true);
            Vector2 pointer = mouse.position.ReadValue();
            if (!pointerPositionsReady)
            {
                leftPointer = view.WorldToScreenPoint(DesktopRestPalm(true));
                rightPointer = pointer;
                pointerPositionsReady = true;
            }
            pointingLeft = leftDown || leftHeld || leftUp || (keyboard?.leftShiftKey.isPressed ?? false);
            if (pointingLeft) leftPointer = pointer;
            else rightPointer = pointer;
            bool working = held != null || lampHeld || valveHeld || leftDown || mouse.leftButton.wasPressedThisFrame;
            return new ActionFrame
            {
                Tracked = true, Desktop = true,
                UsesLeftGrip = useLeftGrip,
                Press = watchingFilm && !paused ? keyboard?.spaceKey.wasPressedThisFrame ?? false :
                    useLeftGrip ? leftDown : mouse.leftButton.wasPressedThisFrame,
                Pause = keyboard?.escapeKey.wasPressedThisFrame ?? false,
                Held = useLeftGrip ? leftHeld : mouse.leftButton.isPressed,
                Release = useLeftGrip ? leftUp : mouse.leftButton.wasReleasedThisFrame,
                Restart = keyboard?.rKey.wasPressedThisFrame ?? false,
                Recenter = keyboard?.homeKey.wasPressedThisFrame ?? false,
                LeftTracked = true,
                Left = DesktopPalm,
                Cursor = view.ScreenPointToRay(working ? useLeftGrip ? leftPointer : rightPointer : pointer)
            };
        }

        Vector3 DesktopPalm => useLeftGrip ? DesktopRestPalm(false) : DesktopRestPalm(true);

        [BeforeRenderOrder(-30000)]
        void RefreshRenderedHead()
        {
            if (clockwork != null) return;
            TryApplyHeadPose();
        }

        bool TryApplyHeadPose()
        {
            var device = XRDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (!device.TryGetFeatureValue(CommonUsages.isTracked, out bool tracked) || !tracked ||
                !device.TryGetFeatureValue(CommonUsages.devicePosition, out var position) ||
                !device.TryGetFeatureValue(CommonUsages.deviceRotation, out var rotation)) return false;
            view.transform.SetLocalPositionAndRotation(position, rotation);
            return true;
        }

        ActionFrame HeadsetFrame()
        {
            SubsystemManager.GetSubsystems(foundSubsystems);
            foreach (var subsystem in foundSubsystems)
                if (!trackedSubsystems.Contains(subsystem))
                {
                    trackedSubsystems.Add(subsystem);
                    subsystem.trackingOriginUpdated += Recenter;
                }
            if (!TryApplyHeadPose())
            {
                clockworkEyeReady = false;
                hands.Hide();
                return default;
            }
            var headPose = new Pose(view.transform.localPosition, view.transform.localRotation);
            if (originUpdatePending)
            {
                // Some providers notify without moving the tracking origin. Rebuilding
                // the whole tabletop from the player's current gaze makes it swim.
                if (!hasHeadSample || Vector3.Distance(headPose.position, lastUpdateHead.position) > .05f ||
                    Quaternion.Angle(headPose.rotation, lastUpdateHead.rotation) > 8f)
                    calibrated = false;
                originUpdatePending = false;
            }
            lastUpdateHead = headPose;
            hasHeadSample = true;
            clockworkEyeReady = true;
            var observer = view.transform.parent;
            var input = MillPlayerInput.Read();
            if (Application.isFocused && !input.UsesHands)
            {
                var right = XRDevices.GetDeviceAtXRNode(XRNode.RightHand);
                var left = XRDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                if ((right.characteristics & InputDeviceCharacteristics.Controller) != 0 &&
                    right.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 controllerPos) &&
                    right.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion controllerRot))
                {
                    left.TryGetFeatureValue(CommonUsages.menuButton, out bool menu);
                    right.TryGetFeatureValue(CommonUsages.triggerButton, out bool select);
                    var controller = new ActionFrame { MenuRay = true, Pause = menu && !controllerMenuHeld,
                        Press = paused && select && !controllerSelectHeld, Held = select,
                        Cursor = new Ray(observer.TransformPoint(controllerPos), observer.rotation*controllerRot*Vector3.forward) };
                    controllerMenuHeld = menu;
                    controllerSelectHeld = select;
                    hands.Hide();
                    return controller;
                }
                controllerMenuHeld = controllerSelectHeld = false;
            }
            if (!input.UsesHands || !Application.isFocused)
            {
                hands.Hide();
                return default;
            }
            if (!calibrated)
            {
                calibrated = true;
                return new ActionFrame { Recenter = true };
            }
            return TrackedHandFrame(observer,input);
        }

        ActionFrame TrackedHandFrame(Transform observer, MillPlayerInput input)
        {
            var menu = HandPauseFrame(observer, input);
            if (paused)
            {
                hands.Place(observer, Vector3.zero, Quaternion.identity, input);
                return menu;
            }
            bool leftAvailable = input.TracksLeftHand && input.HasLeftGrip && input.HasLeftPose;
            bool rightAvailable = input.TracksRightHand && input.HasRightGrip && input.HasRightPose;
            SelectGraspHand(input.LeftPinchPressed && leftAvailable, input.FlickDown && rightAvailable, leftAvailable, rightAvailable);
            hands.Place(observer, Vector3.zero, Quaternion.identity, input);
            return new ActionFrame
            {
                UsesLeftGrip = useLeftGrip, Tracked = useLeftGrip ? leftAvailable : rightAvailable,
                Cursor = menu.Cursor, PausePointer = menu.PausePointer,
                MenuRightTracked = menu.Tracked, MenuRightPressed = menu.Press, MenuRightHeld = menu.Held,
                Press = useLeftGrip ? input.LeftPinchPressed : input.FlickDown,
                Held = useLeftGrip ? input.LeftPinchHeld : input.InteractHeld,
                Release = useLeftGrip ? input.LeftPinchReleased : input.FlickUp,
                LeftTracked = useLeftGrip ? input.HasRightPalm : input.HasLeftPalm,
                LeftPalmOpen = useLeftGrip ? input.RightPalmOpen : input.LeftPalmOpen,
                Right = observer.TransformPoint(useLeftGrip ? input.LeftGripPoint : input.RightGripPoint),
                RightIndexTip = observer.TransformPoint(useLeftGrip ? input.LeftIndexTip : input.RightIndexTip),
                IndexTracked = useLeftGrip ? input.HasLeftIndexTip : input.HasRightIndexTip,
                Left = observer.TransformPoint(useLeftGrip ? input.RightPalm : input.LeftPalm),
                LeftPalmContact = input.HasLeftPalm ? observer.TransformPoint(input.LeftPalm) : (Vector3?)null,
                RightPalmContact = input.HasRightPalm ? observer.TransformPoint(input.RightPalm) : (Vector3?)null,
                LeftTipContact = input.HasLeftIndexTip ? observer.TransformPoint(input.LeftIndexTip) : (Vector3?)null,
                RightTipContact = input.HasRightIndexTip ? observer.TransformPoint(input.RightIndexTip) : (Vector3?)null,
                RightRotation = observer.rotation * (useLeftGrip ? input.LeftRotation : input.RightRotation)
            };
        }

        ActionFrame HandPauseFrame(Transform observer, MillPlayerInput input)
        {
            bool right = input.TracksRightHand && (input.HasRightGrip || input.HasRightPose);
            return new ActionFrame {
                Tracked = right, Press = right && input.FlickDown, Held = right && input.InteractHeld,
                PausePointer = input.HasGaze ? PauseAim.Eye : PauseAim.Head,
                Cursor = new Ray(view.transform.position, input.HasGaze
                    ? observer.TransformDirection(input.GazeForward) : view.transform.forward)
            };
        }

        void RequestPauseEyePermission()
        {
#if UNITY_ANDROID && ENABLE_PICO_XR_SDK && !UNITY_EDITOR
            const string permission = "com.picovr.permission.EYE_TRACKING";
            if (eyePermissionRequested || !Application.isFocused ||
                !ByteDance.PICO.XR.PXR_ProjectSetting.GetProjectConfig().eyeTracking ||
                UnityEngine.Android.Permission.HasUserAuthorizedPermission(permission)) return;
            bool supported = false;
            int count = 0;
            ByteDance.PICO.XR.EyeTrackingMode[] modes = null;
            if (ByteDance.PICO.XR.PXR_MotionTracking.GetEyeTrackingSupported(ref supported, ref count, ref modes) != 0 || !supported) return;
            eyePermissionRequested = true;
            UnityEngine.Android.Permission.RequestUserPermission(permission);
#endif
        }

        Transform pauseShortcut;
        TextMesh pauseLabel;
        float pauseHoverSeconds;
        bool pauseShortcutArmed;
        PauseAim shortcutAim;

        bool PauseShortcut(ActionFrame frame)
        {
            bool available = held == null && !lampHeld && !valveHeld &&
                !surveyOpen && fadeStart < 0 && Application.isFocused && !applicationSuspended;
            if (available && pauseShortcut == null)
            {
                pauseShortcut = new GameObject("Side pause button").transform;
                pauseShortcut.SetParent(transform, false);
                var plate = CreateMenuHighlight(pauseShortcut, .12f);
                plate.localPosition = Vector3.forward * .003f;
                plate.gameObject.SetActive(true);
                Tint(plate.GetComponent<Renderer>(), new Color(.045f,.075f,.085f));
                pauseLabel = new GameObject("Pause label").AddComponent<TextMesh>();
                pauseLabel.transform.SetParent(pauseShortcut, false);
                pauseLabel.font = MillChineseFont.Face;
                pauseLabel.GetComponent<Renderer>().sharedMaterial = pauseLabel.font.material;
                pauseLabel.fontSize = 56;
                pauseLabel.anchor = TextAnchor.MiddleCenter;
                pauseLabel.text = "暂停";
                pauseLabel.transform.localScale = Vector3.one * (.015f / Mathf.Max(.001f, pauseLabel.GetComponent<Renderer>().localBounds.size.y));
            }
            if (pauseShortcut != null) pauseShortcut.gameObject.SetActive(available);
            if (available)
            {
                Vector3 direction = Quaternion.AngleAxis(-52f, Vector3.up) * seatedForward;
                pauseShortcut.SetPositionAndRotation(seatedEye + direction * .63f + Vector3.up * .085f,
                    Quaternion.LookRotation(direction, Vector3.up));
            }
            bool focused = available && frame.MenuRightTracked && frame.PausePointer != PauseAim.None &&
                MenuRowAt(pauseShortcut, frame.Cursor, 0, 1, .06f) == 1;
            if (!focused || shortcutAim != frame.PausePointer)
            {
                pauseHoverSeconds = 0;
                pauseShortcutArmed = false;
            }
            shortcutAim = frame.PausePointer;
            if (focused) pauseHoverSeconds += Mathf.Min(Time.unscaledDeltaTime, .1f);
            bool ready = focused && pauseHoverSeconds >= .45f;
            if (pauseLabel != null) pauseLabel.color = ready ? new Color(1f,.91f,.56f) : Color.white;
            if (ready && !frame.MenuRightPressed && !frame.MenuRightHeld) pauseShortcutArmed = true;
            if (!ready || !pauseShortcutArmed || !frame.MenuRightPressed) return false;
            pauseShortcutArmed = false;
            pauseHoverSeconds = 0;
            return true;
        }

        void OpenPause(bool askRestart)
        {
            if (paused) return;
            if (pauseShortcut != null) pauseShortcut.gameObject.SetActive(false);
            CloseTownSurvey();
            livingTown?.SuspendVoice();
            if (surveyPanel != null) surveyPanel.gameObject.SetActive(false);
            if (kitchenCaption != null) kitchenCaption.gameObject.SetActive(false);
            paused = true;
            confirmRestart = askRestart;
            menuArmed = false;
            pauseAim = desktop ? PauseAim.Mouse : PauseAim.None;
            hoveredPauseRow = 0;
            pauseAt = Time.unscaledTime;
            Cancel();
            gripArmed = false;
            voice.Pause();
            score.Pause();
            effects.Stop();
            streetSteps.Stop();
            cinema.SetPaused(true);
            if (vrPrompt != null) vrPrompt.gameObject.SetActive(false);
            if (vrSubtitle != null) vrSubtitle.gameObject.SetActive(false);
            if (vrFade != null) vrFade.enabled = false;
            if (pausePanel == null)
            {
                pausePanel = new GameObject("Seated workshop menu").transform;
                pausePanel.SetParent(transform,false);
                var backing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                backing.transform.SetParent(pausePanel,false);
                backing.transform.localPosition = Vector3.forward*.006f;
                backing.transform.localScale = new Vector3(.305f,.231f,.004f);
                backing.GetComponent<Renderer>().sharedMaterial = markerMaterial;
                Tint(backing.GetComponent<Renderer>(),new Color(.045f,.075f,.085f));
                Destroy(backing.GetComponent<Collider>());
                pauseHighlight = CreateMenuHighlight(pausePanel, .276f);
                for (int i=0;i<pauseRows.Length;i++)
                {
                    var row = new GameObject("Menu row").AddComponent<TextMesh>();
                    row.transform.SetParent(pausePanel,false);
                    row.transform.localPosition = new Vector3(0,.084f-i*.041f,0);
                    row.font = MillChineseFont.Face;
                    row.GetComponent<Renderer>().sharedMaterial = row.font.material;
                    row.anchor = TextAnchor.MiddleCenter;
                    row.fontSize = 48;
                    row.characterSize = .004f;
                    row.color = i == 0 ? new Color(1f,.80f,.48f) : Color.white;
                    pauseRows[i] = row;
                }
            }
            // Seat-relative, anchored once. The desktop pointer needs the whole panel inside its viewport.
            Vector3 direction = desktop ? view.ViewportPointToRay(new Vector3(.24f,.52f,0f)).direction :
                (Quaternion.AngleAxis(-52f,Vector3.up) * seatedForward - Vector3.up * .035f).normalized;
            Vector3 origin = desktop ? view.transform.position : seatedEye;
            float distance = desktop ? Mathf.Max(.65f, .37f / Mathf.Max(.1f,
                Mathf.Tan(view.fieldOfView * Mathf.Deg2Rad * .5f) * view.aspect)) : .65f;
            pausePanel.SetPositionAndRotation(origin + direction * distance, Quaternion.LookRotation(direction, Vector3.up));
            pausePanel.gameObject.SetActive(true);
            RefreshPause();
            HighlightPauseRow(0);
        }

        void RefreshPause()
        {
            pauseRows[0].text = confirmRestart ? "从开场重新开始？" : pauseAim switch {
                PauseAim.Eye => "眼神选项 · 右手捏合确认",
                PauseAim.Head => "转头选项 · 右手捏合确认",
                PauseAim.Controller => "手柄指向 · 扳机确认",
                PauseAim.Mouse => "暂停 · 点击选项",
                _ => "暂停"
            };
            pauseRows[1].text = confirmRestart ? "取消" : "继续";
            pauseRows[2].text = confirmRestart ? "确认重新开始" : captionsEnabled ? "字幕　开" : "字幕　关";
            pauseRows[3].text = confirmRestart ? "" : reducedMotion ? "减少装饰动效　开" : "减少装饰动效　关";
            pauseRows[4].text = confirmRestart ? "" : "回到开场";
            foreach (TextMesh row in pauseRows)
            {
                float h = row.GetComponent<Renderer>().localBounds.size.y;
                if (h > .0001f) row.transform.localScale = Vector3.one * (.011f/h);
            }
        }

        void ClosePause()
        {
            paused = false;
            confirmRestart = false;
            gripArmed = false;
            pausePanel.gameObject.SetActive(false);
            stageTime += Time.unscaledTime-pauseAt;
            if (fadeStart >= 0) fadeStart += Time.unscaledTime-pauseAt;
            cinema.SetPaused(false);
            voice.UnPause();
            score.UnPause();
        }

        bool HandlePause(ActionFrame f)
        {
            if (!paused)
            {
                if (!f.Pause && !(f.Restart && current != Beat.Victory)) return false;
                OpenPause(f.Restart);
                if (!f.Desktop && !f.MenuRay && f.Pause) RequestPauseEyePermission();
                return true;
            }
            if (f.Recenter) deferredRecenter = true;
            if (f.Pause) { ClosePause(); return true; }
            PauseAim source = f.MenuRay ? PauseAim.Controller : f.Desktop ? PauseAim.Mouse : f.PausePointer;
            if (source != pauseAim)
            {
                pauseAim = source;
                menuArmed = false;
                RefreshPause();
            }
            int row = source == PauseAim.None ? 0 : PauseRowAt(f.Cursor);
            if (row != hoveredPauseRow) HighlightPauseRow(row);
            bool canConfirm = f.MenuRay || f.Tracked;
            if (!canConfirm) menuArmed = false;
            else if (!f.Held && !f.Press) menuArmed = true;
            if (!menuArmed || !f.Press) return true;
            menuArmed = false;
            if (row == 0) return true;
            if (confirmRestart)
            {
                if (row==1) confirmRestart=false;
                if (row==2) { ClosePause(); ResetRun(); PlayFilm(1); return true; }
            }
            else if (row==1) { ClosePause(); return true; }
            else if (row==2) cinema.CaptionsEnabled = captionsEnabled = !captionsEnabled;
            else if (row==3) cinema.ReducedMotion = reducedMotion = !reducedMotion;
            else confirmRestart=true;
            RefreshPause();
            HighlightPauseRow(PauseRowAt(f.Cursor));
            return true;
        }

        int PauseRowAt(Ray ray) => MenuRowAt(pausePanel, ray, .043f, confirmRestart ? 2 : 4, .138f);

        float skipFocusSeconds;
        int skipFocusShot;
        bool skipReleased;
        Rect SkipButtonRect => new Rect(18, Screen.height * .46f, 132, 42);
        Texture2D skipIcon;
        SpriteRenderer filmSkipSymbol;
        Texture2D SkipIcon()
        {
            if (skipIcon != null) return skipIcon;
            const int w = 64, h = 48;
            var pixels = new Color32[w*h];
            for (int y=0; y<h; y++)
            for (int x=0; x<w; x++)
            {
                float tip = 45f - Mathf.Abs(y + .5f - h*.5f) * 1.65f;
                bool triangle = x >= 8 && x+.5f <= tip && Mathf.Abs(y+.5f-h*.5f) < 21;
                bool bar = x >= 47 && x < 54 && y >= 4 && y < 44;
                pixels[y*w+x] = new Color32(255,255,255,(byte)(triangle || bar ? 255 : 0));
            }
            skipIcon = new Texture2D(w,h,TextureFormat.RGBA32,false) { name="Film skip symbol", wrapMode=TextureWrapMode.Clamp };
            skipIcon.SetPixels32(pixels);
            skipIcon.Apply(false,false);
            return skipIcon;
        }

        bool FilmSkipInput(ActionFrame frame)
        {
            bool focused, pressed, heldNow;
            if (desktop)
            {
                var mouse = Mouse.current;
                if (mouse == null) return false;
                var pixel = mouse.position.ReadValue();
                focused = SkipButtonRect.Contains(new Vector2(pixel.x, Screen.height - pixel.y));
                pressed = mouse.leftButton.wasPressedThisFrame;
                heldNow = mouse.leftButton.isPressed;
            }
            else
            {
                PlaceSurveyKeys(true);
                bool onButton = MenuRowAt(surveyPanel, frame.Cursor, 0, 1, .073f) == 1;
                if (onButton && frame.PausePointer == PauseAim.Head && frame.MenuRightPressed)
                    RequestPauseEyePermission();
                focused = onButton && frame.PausePointer == PauseAim.Eye && frame.MenuRightTracked;
                if (onButton)
                {
                    var key = surveyKeys[0];
                    key.text = focused ? "看稳后右手捏合" : "可等待播完";
                    key.transform.localPosition = new Vector3(.016f,0,-.002f);
                    var ink = key.GetComponent<Renderer>().localBounds.size;
                    key.transform.localScale = Vector3.one * Mathf.Min(.012f/Mathf.Max(ink.y,.001f), .092f/Mathf.Max(ink.x,.001f));
                }
                filmSkipSymbol.transform.localPosition = new Vector3(onButton ? -.052f : 0,0,-.001f);
                pressed = frame.MenuRightPressed;
                heldNow = frame.MenuRightHeld;
            }
            bool skip = ConfirmFilmSkip(cinema.Shot, focused, pressed, heldNow, Time.unscaledDeltaTime);
            if (!desktop)
            {
                surveyHighlight.localPosition = Vector3.forward*.002f;
                surveyHighlight.gameObject.SetActive(focused);
                filmSkipSymbol.color = skipFocusSeconds >= .65f ? new Color(1f,.91f,.56f) : Color.white;
            }
            return skip;
        }

        bool ConfirmFilmSkip(int shot, bool focused, bool pressed, bool heldNow, float dt)
        {
            if (!focused || skipFocusShot != shot)
            {
                skipFocusSeconds = 0f;
                skipReleased = false;
                skipFocusShot = shot;
                return false;
            }
            skipFocusSeconds += Mathf.Min(dt, .1f);
            if (!heldNow && !pressed) skipReleased = true;
            if (!pressed || !skipReleased || skipFocusSeconds < .65f) return false;
            skipReleased = false;
            return true;
        }

        static int MenuRowAt(Transform panel, Ray ray, float firstY, int count, float halfWidth)
        {
            if (Vector3.Dot(ray.direction, panel.forward) <= 0 ||
                !new Plane(panel.forward,panel.position).Raycast(ray,out float distance)) return 0;
            Vector3 local = panel.InverseTransformPoint(ray.GetPoint(distance));
            int i = Mathf.RoundToInt((firstY-local.y)/.041f);
            return i >= 0 && i < count && Mathf.Abs(local.x) <= halfWidth &&
                Mathf.Abs(local.y-(firstY-i*.041f)) <= .018f ? i+1 : 0;
        }

        void HighlightPauseRow(int row)
        {
            hoveredPauseRow = row;
            pauseHighlight.gameObject.SetActive(row != 0);
            if (row != 0) pauseHighlight.localPosition = new Vector3(0,.084f-row*.041f,.002f);
            for (int i = 1; i < pauseRows.Length; i++)
                pauseRows[i].color = i == row ? new Color(1f,.91f,.56f) : Color.white;
        }

        Transform CreateMenuHighlight(Transform panel, float width)
        {
            var highlight = GameObject.CreatePrimitive(PrimitiveType.Cube);
            highlight.name = "Highlighted menu choice";
            Destroy(highlight.GetComponent<Collider>());
            highlight.transform.SetParent(panel,false);
            highlight.transform.localScale = new Vector3(width,.034f,.001f);
            highlight.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            Tint(highlight.GetComponent<Renderer>(), new Color(.12f,.42f,.47f));
            highlight.SetActive(false);
            return highlight.transform;
        }

        void ShowOpeningLamp()
        {
            if (current == Beat.EnterA && !foundOpeningLamp && fadeStart < 0 && !cinema.Active)
                ShowPartTag(lampGrip.position + Vector3.up * .065f, "缩放灯 · 灯柄");
        }

        string OpeningInstruction(bool mouse, bool leftTracked)
        {
            if (!lampHeld) return mouse ? "指向灯柄，按住鼠标左键（右手）或 Q（左手）拿灯" : "用任一手指向灯柄，亮起后捏合拿灯";
            if (!leftTracked) return "让另一只手回到视野内";
            if (!mouse && !palmOpenForHint) return "摊开另一只手，掌心朝向灯光";
            if (chargeSeconds <= 0) return "照住另一只手张开的掌心，保持 3 秒";
            return LampHint();
        }

        void UpdateHeadsetPrompt(bool leftTracked)
        {
            if (WatchingNight) { if(vrPrompt)vrPrompt.gameObject.SetActive(false); return; }
            if (vrPrompt == null) return;
            string hint = lampHeld && IsTransit(current) ? "\n" + (!leftTracked ? "让另一只手回到视野内" :
                !palmOpenForHint ? "摊开另一只手" : LampHint())
                : held != null ? "\n" + HeldHint() : "";
            if (current == Beat.Align && held == null && turnDegrees > 0 && turnDegrees < 720)
                hint = "\n进度已保留，换个位置接着转";
            vrPrompt.text = current == Beat.EnterA ? OpeningInstruction(false, leftTracked)
                : current == Beat.Victory && CanReplay ? "旅程结束\n再次捏合将从头重玩"
                : Prompts[(int)current] + hint;
            if (surveyOpen) vrPrompt.text = SurveyReport;
            else if (LivingHint() is string living && held == null && !lampHeld) vrPrompt.text += "\n" + living;
            vrPrompt.gameObject.SetActive(fadeStart < 0 && !partTag.gameObject.activeSelf);
            if (vrPrompt.gameObject.activeSelf)
            {
                vrPrompt.text = WrapWorldText(vrPrompt.text);
                SizeWorldText(vrPrompt, promptGlass, 1.1f, 1f);
            }
        }

        string LampHint() => chargeSeconds > 0
            ? $"保持光束照在掌心　{chargeSeconds:0.0} / {LampChargeSeconds:0} 秒"
            : "保持抓灯，把光束对准另一只手张开的掌心";

        string HeldHint()
        {
            if (IsTurn(current))
            {
                if (turnDegrees >= TurnLimit(current) - .01f) return "已到刻线，松手";
                return current == Beat.Align ? $"顺时针转动　{turnDegrees / 360f:0.0} / 2 圈"
                    : "握住外圈，顺时针转到绿刻线";
            }
            return refit >= .86f ? "已到位，松手" : "沿着蓝色标记操作";
        }

        void Recenter(XRInputSubsystem _) => originUpdatePending = true;
        void OnApplicationFocus(bool focus)
        {
            if (SmokeRequested || TownCaptureRunning) return;
            if (!focus) SuspendCampaign();
            else ResumeAfterInterruption();
        }

        void OnApplicationPause(bool suspended)
        {
            if (SmokeRequested || TownCaptureRunning) return;
            applicationSuspended = suspended;
            if (suspended) SuspendCampaign();
            else ResumeAfterInterruption();
        }

        bool applicationSuspended, resumeAfterInterruption;

        void ResumeAfterInterruption()
        {
            if (!resumeAfterInterruption || applicationSuspended || !Application.isFocused) return;
            resumeAfterInterruption = false;
            if (paused) ClosePause();
        }

        void SuspendCampaign()
        {
            if (!started) return;
            clockwork?.Step(default);
            hadSource = false;
            gripArmed = false;
            Cancel();
            hands.Hide();
            if (!paused && clockwork == null && !clockworkLoading)
            {
                OpenPause(false);
                resumeAfterInterruption = !desktop;
                if (resumeAfterInterruption) pausePanel.gameObject.SetActive(false);
            }
        }
        void OnDestroy()
        {
            DisposePicoArt();
            if (filmSkipSymbol != null) Destroy(filmSkipSymbol.sprite);
            if (skipIcon != null) Destroy(skipIcon);
            if (!desktop)
            {
                Application.onBeforeRender -= RefreshRenderedHead;
                if (view != null) XRDevice.DisableAutoXRCameraTracking(view, false);
            }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            StopTownCapture();
#endif
            if (latchClick != null) Destroy(latchClick);
            if (seatingClunk != null) Destroy(seatingClunk);
            quarter?.Dispose();
            if (footsteps != null) Destroy(footsteps);
            if (captionShape != null) Destroy(captionShape);
            if (bridgeFasteners != null) Destroy(bridgeFasteners);
            if (labelGlass != null) Destroy(labelGlass);
            clockwork?.Dispose();
            foreach (var subsystem in trackedSubsystems) subsystem.trackingOriginUpdated -= Recenter;
            hands.Dispose();
        }

        static Vector3 Horizontal(Vector3 value)
        {
            value = Vector3.ProjectOnPlane(value, Vector3.up);
            return value.sqrMagnitude > .001f ? value.normalized : Vector3.forward;
        }

        Transform Marker(string label, float size)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = label;
            marker.transform.SetParent(transform, false);
            marker.transform.localScale = Vector3.one * size;
            marker.GetComponent<Renderer>().sharedMaterial = markerMaterial;
            Destroy(marker.GetComponent<Collider>());
            marker.SetActive(false);
            return marker.transform;
        }

        void GraspCue(Vector3 contact, bool reachable)
        {
            if (lampParts != null)
                graspMarker.gameObject.layer = IsTransit(current) ? desktopToolsLayer : gameObject.layer;
            graspMarker.gameObject.SetActive(reachable);
            partTag.gameObject.SetActive(false);
            if (!reachable)
            {
                if (held == null && !lampHeld) lastLocalHint = null;
                return;
            }
            Vector3 towardEye = (view.transform.position - contact).normalized;
            graspMarker.position = contact + towardEye * .023f;
            string label = current switch
            {
                Beat.Align or Beat.Calibrate or Beat.Focus => "握住外圈",
                Beat.Inspect => "握住滑柄", Beat.FitBridge => "拿起桥板", Beat.Key => "握住定位键",
                Beat.Flag => "握住提手", Beat.OpenHatch or Beat.CloseHatch => "握住盖柄",
                Beat.Wedge => "捏住楔片", Beat.Photo => "捏住底片", Beat.Lens => "拿起物镜", _ => "握住灯柄"
            };
            ShowLocalHint(graspMarker.position, label);
        }

        void ShowLocalHint(Vector3 anchor, string label)
        {
            if (lastLocalHint != label)
            {
                lastLocalHint = label;
                localHintStarted = Time.unscaledTime;
            }
            float alpha = 1f - Mathf.InverseLerp(1.45f, 2.15f, Time.unscaledTime - localHintStarted);
            float distance = Vector3.Distance(anchor, view.transform.position);
            ShowPartTag(anchor + view.transform.up * Mathf.Clamp(distance*.072f,.024f,.057f), label, alpha);
        }

        void ShowPartTag(Vector3 position, string label, float alpha = 1f)
        {
            partTag.gameObject.layer = lampParts != null && IsTransit(current) ? desktopToolsLayer : gameObject.layer;
            partTag.transform.SetPositionAndRotation(position,
                Quaternion.LookRotation(position - view.transform.position, view.transform.up));
            if (partTag.text != label) partTag.text = label;
            partTag.color = new Color(1f,.92f,.76f,alpha);
            partTag.gameObject.SetActive(alpha > .01f);
            if (partTag.gameObject.activeSelf) SizeWorldText(partTag, partGlass, 1.45f, alpha);
        }

        static string WrapWorldText(string value)
        {
            int column = 0;
            for (int i=0; i<value.Length; i++)
            {
                if (value[i]=='\n') { column=0; continue; }
                if (++column <= 22) continue;
                value = value.Insert(i++, "\n");
                column=1;
            }
            return value;
        }

        Transform MakeLabelGlass(TextMesh text)
        {
            if (labelGlass == null)
            {
                labelGlass = new Material(markerMaterial) { renderQueue = (int)RenderQueue.Transparent - 5 };
                labelGlass.SetFloat("_Surface",1);
                labelGlass.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);
                labelGlass.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);
                labelGlass.SetInt("_ZWrite",0);
                labelGlass.SetInt("_Cull",(int)CullMode.Off);
                labelGlass.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            var glass = new GameObject("Caption backing",typeof(MeshFilter),typeof(MeshRenderer)).transform;
            if (captionShape == null)
            {
                // Slight eased corners, common mesh for captions and local tags.
                var vertices = new Vector3[25];
                var indices = new int[72];
                for (int i=0; i<24; i++)
                {
                    float a=(i/6 + (i%6)/5f)*Mathf.PI*.5f;
                    vertices[i+1]=new Vector3((i<6 || i>=18 ? .472f : -.472f)+.028f*Mathf.Cos(a),
                        (i<12 ? .39f : -.39f)+.11f*Mathf.Sin(a),0);
                    indices[3*i+1]=1+(i+1)%24;
                    indices[3*i+2]=i+1;
                }
                captionShape=new Mesh { name="Rounded enamel backing", vertices=vertices, triangles=indices };
                captionShape.RecalculateBounds();
            }
            glass.GetComponent<MeshFilter>().sharedMesh=captionShape;
            glass.name = "Smoked caption glass";
            glass.SetParent(text.transform,false);
            glass.localScale = Vector3.zero;
            var surface = glass.GetComponent<Renderer>();
            surface.sharedMaterial = labelGlass;
            surface.shadowCastingMode = ShadowCastingMode.Off;
            surface.receiveShadows = false;
            return glass;
        }

        void SizeWorldText(TextMesh text, Transform glass, float degrees, float alpha)
        {
            Bounds ink = text.GetComponent<Renderer>().localBounds;
            if (ink.size.y < .0001f) return;
            int rows = 1;
            foreach (char c in text.text) if (c == '\n') rows++;
            float distance = Vector3.Distance(view.transform.position,text.transform.position);
            float height = 2f * distance * Mathf.Tan(degrees*Mathf.Deg2Rad*.5f);
            text.transform.localScale = Vector3.one * (rows*height/ink.size.y);
            float inset = ink.size.y / rows * .18f;
            glass.gameObject.layer = text.gameObject.layer;
            glass.localPosition = ink.center + Vector3.forward * (.08f * inset);
            glass.localScale = new Vector3(ink.size.x+inset*2, ink.size.y+inset, 1);
            Tint(glass.GetComponent<Renderer>(), new Color(.018f,.077f,.085f,.89f*alpha));
            Inlay(glass,alpha);
        }

        void CreateHeadsetPrompt()
        {
            var prompt = new GameObject("PICO Chinese action prompt");
            prompt.transform.SetParent(transform, false);
            vrPrompt = prompt.AddComponent<TextMesh>();
            vrPrompt.font = MillChineseFont.Face;
            if (vrPrompt.font != null) prompt.GetComponent<MeshRenderer>().sharedMaterial = vrPrompt.font.material;
            vrPrompt.fontSize = 56;
            vrPrompt.characterSize = .008f;
            vrPrompt.anchor = TextAnchor.MiddleCenter;
            vrPrompt.alignment = TextAlignment.Center;
            vrSubtitle = Instantiate(prompt, transform).GetComponent<TextMesh>();
            vrSubtitle.characterSize = .006f;
            promptGlass = MakeLabelGlass(vrPrompt);
            captionGlass = MakeLabelGlass(vrSubtitle);
            var curtain = new GameObject("Headset fade", typeof(RectTransform), typeof(Canvas));
            curtain.transform.SetParent(view.transform, false);
            curtain.transform.localPosition = new Vector3(0, 0, .18f);
            curtain.transform.localScale = Vector3.one * .001f;
            curtain.GetComponent<RectTransform>().sizeDelta = new Vector2(1000, 1000);
            var canvas = curtain.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 1000;
            vrFade = curtain.AddComponent<UnityEngine.UI.Image>();
            vrFade.raycastTarget = false;
            vrFade.enabled = false;
        }

        float FadeAlpha()
        {
            float t = Time.unscaledTime - fadeStart;
            return t < .14f ? Mathf.Clamp01(t/.14f) : Mathf.Clamp01((.36f-t)/.22f);
        }

        string ActiveCaption()
        {
            string value=BaseCaption();
            if (!string.IsNullOrWhiteSpace(value)) DialogueCaption(ref value);
            return value;
        }

        string BaseCaption()
        {
            if (!captionsEnabled || paused) return null;
            if (voice.isPlaying && !string.IsNullOrWhiteSpace(spokenCaption)) return spokenCaption;
            if (livingTown != null && livingTown.Speaking && (kitchenCaption == null || !kitchenCaption.gameObject.activeSelf))
                return livingTown.Caption;
            foreach (var conversation in conversations)
                if (conversation.Speaking) return conversation.Caption;
            return null;
        }

        void OnGUI()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            CapturePointerGui();
#endif
            if (paused || WatchingNight) return;
            if (!desktop || view == null || cinema == null) return;
            if (cinema.Active)
            {
                Rect button = SkipButtonRect;
                GUI.Box(button, GUIContent.none);
                var oldColor = GUI.color;
                if (skipFocusSeconds >= .65f) GUI.color = new Color(1f,.91f,.56f);
                GUI.DrawTexture(new Rect(button.center.x-16,button.center.y-12,32,24), SkipIcon());
                GUI.color = oldColor;
                return;
            }
            if (ClockworkGui()) return;
            if (GUI.Button(new Rect(Screen.width-108,75,84,30),"暂停 Esc")) OpenPause(false);
            if (fadeStart >= 0)
            {
                GUI.color = new Color(1,1,1, FadeAlpha());
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height), black);
                GUI.color = Color.white;
                return;
            }
            gui ??= new GUIStyle(GUI.skin.label) { font = MillChineseFont.Face, fontSize = 21,
                alignment = TextAnchor.MiddleLeft, wordWrap = true, padding = new RectOffset(18,18,4,4) };
            gui.normal.textColor = new Color(1,.93f,.79f);
            if (LivingTownGui()) return;
            bool localHint = partTag.gameObject.activeSelf;
            if (!localHint) GUI.Box(new Rect(24,22,Mathf.Min(630,Screen.width-48),91), GUIContent.none);
            string input = current == Beat.Victory ? (CanReplay ? "R  重玩" : "流星雨正在到来") : held != null
                ? HeldHint()
                : lampHeld && current != Beat.Dock
                ? LampHint()
                : IsTransit(current) ? "鼠标左键为右手 · Q 为左手 · 持灯照另一只手"
                : "右手按住鼠标左键 · 左手按住 Q · 移动鼠标搬运 · 松开就位";
            if (!localHint) GUI.Label(new Rect(24,22,Mathf.Min(630,Screen.width-48),91),
                current == Beat.EnterA ? OpeningInstruction(true, true) : Prompts[(int)current] + "\n" + input, gui);
            if (LivingHint() is string living && held == null && !valveHeld)
            {
                var strip = new Rect(24,120,390,35);
                GUI.Box(strip,GUIContent.none);
                GUI.Label(strip,living,gui);
            }
            string speech = ActiveCaption();
            if (desktopHand != null && desktopHand.gameObject.activeSelf && string.IsNullOrWhiteSpace(speech))
            {
                palmLabel ??= new GUIStyle(gui) { fontSize = 18, alignment = TextAnchor.MiddleCenter,
                    padding = new RectOffset(), wordWrap = false };
                Vector3 wrist = view.WorldToScreenPoint(DesktopPalm - view.transform.up * .042f);
                var label = new Rect(wrist.x - 32, Screen.height - wrist.y, 64, 27);
                GUI.Box(label, GUIContent.none);
                GUI.Label(label, useLeftGrip ? "右掌" : "左掌", palmLabel);
            }
            if (!string.IsNullOrWhiteSpace(speech))
            {
                var caption = new Rect(Screen.width * .20f, Screen.height - 120, Screen.width * .60f, 58);
                GUI.Box(caption, GUIContent.none);
                GUI.Label(caption, speech, gui);
            }
            if (current == Beat.EnterA && ClockworkWindow.Available && GUI.Button(
                new Rect(Screen.width - 173, 22, 149, 38), "钟表城窗口", ClockworkButton()))
                StartCoroutine(OpenClockwork(false));
        }
    }
}
