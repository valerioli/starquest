using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR;
using XRUsages = UnityEngine.XR.CommonUsages;

namespace StarQuest
{
    public sealed class MillInteriorStory : MonoBehaviour
    {
        public enum Beat
        {
            Alert, ShrinkFirst, InspectBridge, ReturnFirst, RefitBridge, ShrinkSecond,
            AlignBearing, InsertKey, RaiseFlag, ReturnSecond, ServiceHatch, ShrinkThird,
            Calibrate, Photograph, ReturnThird, FocusLens, Enlarge, Asteroid, Victory
        }

        // In a headset the 19 m worktop is shown at desk size: about 1.4 m wide, eyes ~0.5 m above it.
        private const float HeadsetTableScale = .075f;
        private const float HeadsetBridgeScale = .45f;
        // Before the cut the table grows toward the wrist (shrinking) or falls away (enlarging).
        private const float ShrinkZoom = 3.2f, EnlargeZoom = .3f, CutTime = .59f;

        [SerializeField] private MillInteriorWalkthrough walker;
        [SerializeField] private MillBridgeRepair bridge;
        [SerializeField] private Camera view;
        [SerializeField] private GameObject[] worlds;
        [SerializeField] private Transform tableView, benchView, spaceView, asteroid;
        [SerializeField] private Transform[] stations, tripStarts, tripFacings;
        [SerializeField] private Transform roofSpawn, roofLook, photographer;
        [SerializeField] private Transform flywheel, tableFlywheel, hand, wristMark;
        [SerializeField] private Vector3 flywheelAxis;
        [SerializeField] private GameObject serviceFlag, tableSpan, tableWedge, lens, fragments;
        [SerializeField] private Vector3 authoredLooseSpanPosition;
        [SerializeField] private Quaternion authoredLooseSpanRotation;
        [SerializeField] private Shader transitionShader;
        private readonly MillDriveRepair drive = new();
        private Transform scalePivot, anchor, tableRoot;
        private ScaleTransition transition;
        private MillCinematics cinematics;
        private MillSpokenDialogue spokenDialogue;
        private MillDialogNpc[] speakers;
        private readonly MillPicoHandModels trackedHands = new();
        private MillBridgeLook bridgeLook;
        private MillHatchMount hatchMount;
        private Transform bridgeArrival;
        [SerializeField] private Transform eastStairFoot;
        private Vector3 asteroidStart, handStart, tableOrigin, tableOriginScale, wristInTable, spanStart;
        private Vector3 impactOrigin, fragmentsHome;
        private Vector2 impactDirection;
        private Gamepad impactPad;
        private bool impactActive, impactBroken;
        private const float ImpactHold = .075f, ImpactRecovery = .45f;
        private Quaternion spanStartRotation, asteroidStartRotation;
        private Vector3[] fragmentStarts;
        private Quaternion wheelStart, tableWheelStart;
        private Vector3 mouseDown;
        private Vector3 controllerFlickStart, trackingOrigin;
        private Quaternion controllerFlickRotation, trackingYaw = Quaternion.identity;
        private Vector2 gamepadAim;
        private GameObject xrCard;
        private Text xrPrompt;
        private bool trackingReady, controllerFlickPrimed, headsetLayout, subscribedRecenter;
        private float phaseTime, feedbackUntil, transitionTime, alignment, restartArmedUntil;
        private int transitionFrom, transitionTo;
        private bool reduced, paused, pressedAsteroid, waitingForArrival, onRoof;
        private string feedback;
        private GUIStyle heading, body, hint;
        private readonly List<XRInputSubsystem> inputSubsystems = new();
        [SerializeField] private MillCityLife life;
        [SerializeField] private Material citySky, roofSky;

        public void SetSkies(Material city, Material roof) { citySky = city; roofSky = roof; }

        [SerializeField] private MillHandsOn handsOn;
        [SerializeField] private Transform bridgeSeat, bridgeView;
        [SerializeField] private GameObject bridgeGuide;
        private float bridgeRevealUntil, openingFilmAt;
        private InputAction keyboardInteract, lampAction, replayAction, pointerAction;
        private bool keyboardTap, lampTap, replayTap, pausedOnFocusLoss;
        private Beat? pendingLamp;
        private Vector2? pointerDown, pointerUp;
        private bool BridgeCloseup => Current is Beat.Alert or Beat.ShrinkFirst or Beat.RefitBridge || bridgeRevealUntil > 0f;
        private float celebrateUntil;
        public void AttachHandsOn(MillHandsOn hands) => handsOn = hands;
        public Transform BridgeSeat => bridgeSeat;
        public Vector3 SpanSeatLocal => bridgeSeat != null ? bridgeSeat.localPosition : spanStart;
        internal Pose LooseSpanPose => Quaternion.Dot(authoredLooseSpanRotation, authoredLooseSpanRotation) > .5f
            ? new Pose(authoredLooseSpanPosition, authoredLooseSpanRotation)
            : new Pose(tableSpan.transform.localPosition, tableSpan.transform.localRotation);
        public void SetBridgeAssembly(Transform seat, Transform shot, GameObject guide)
        {
            bridgeSeat = seat;
            bridgeView = shot;
            bridgeGuide = guide;
        }
        // A short scripted moment (the city lighting up): input and HUD pause while it plays.
        public void Celebrate(float seconds) => celebrateUntil = Time.unscaledTime + seconds;
        private bool Celebrating => Time.unscaledTime < celebrateUntil;
        // Timed controls still used by the flag, the hatch and the roof hoist.
        private const float HoldTime = .85f;
        private float hold, wheelSpeed, orbitYaw, orbitPitch, orbitZoom = 1f, orbitIdle;
        private bool holdLatched;
        private int holdTicks;
        // Desktop mouse controls: on-screen action buttons, a one-time orbit hint, a first-arrival controls card.
        private readonly List<Rect> uiRects = new();
        private bool dragArmed, orbitHintDone, controlsDone;
        private float orbitHintUntil, controlsUntil;
        private Vector3 controlsFrom;
        private GUIStyle button, buttonKey;

        public event System.Action<string> Cue;
        public int CurrentWorld => World(Current);
        internal Transform InteriorRoot => worlds[1].transform;
        private bool PlayingCutscene => cinematics != null && cinematics.Active;
        public bool Transitioning => waitingForArrival || PlayingCutscene || impactActive || Celebrating || bridgeRevealUntil > 0f;
        public bool IsPaused => paused;
        internal bool RooftopReached => onRoof;
        internal bool ImpactPlaying => impactActive;
        internal int ReadableTitle => cinematics != null ? cinematics.ReadableTitle : 0;
        internal bool InteriorReturnReady => World(Current) == 1 && UsesLamp(Current);
        internal bool AtBridgeInspection => Current == Beat.InspectBridge && CanInteract(walker.transform.position);

        public bool VerifyFallenBridgeSupport()
        {
            bool visible = worlds[1].activeSelf;
            worlds[1].SetActive(true);
            Physics.SyncTransforms();
            try { return bridge.VerifyFallenPlacement(); }
            finally { worlds[1].SetActive(visible); }
        }

        public void Attach(MillCityLife cityLife) => life = cityLife;

        public void Announce(string message, string cue)
        {
            Notice(message);
            Cue?.Invoke(cue);
        }

        private bool HoldBeat => Current == Beat.ServiceHatch && drive.Phase == MillDrivePhase.WedgeRemoved
            || Current == Beat.Photograph && !onRoof;

        public Beat Current { get; private set; }
        public int Departures { get; private set; }
        public bool ReducedMotion => reduced;
        public bool InInterior => World(Current) == 1 && !paused && !Transitioning;
        public Transform Target => Current == Beat.Photograph && onRoof ? photographer : stations[(int)Current];
        internal Transform BearingStation => stations[(int)Beat.AlignBearing];
        private Transform GuidanceTarget => handsOn?.RepairBench ?? (Current == Beat.InspectBridge && eastStairFoot != null
            && Target != null && walker.transform.position.y < Target.position.y - 2f ? eastStairFoot : Target);
        public void SetBridgeRoute(Transform stairFoot) => eastStairFoot = stairFoot;
        public bool DriveRunning => drive.IsRunning;
        public bool AdjustingStation => Adjustable && CanInteract(walker.transform.position);
        internal Transform BearingLanding => handsOn?.BearingLanding;
        internal Transform RepairBench => handsOn?.RepairBench;
        internal GameObject FlagModel => serviceFlag;
        internal bool ServiceHatchCloseup => Current == Beat.ServiceHatch && hatchMount != null;
        internal bool HoldingRepairPart => handsOn != null && handsOn.HoldingRepairPart;
        internal bool NearRepairBench => InInterior && handsOn != null
            && MillHandsOn.WithinRepairReach(view.transform.position, handsOn.RepairBench);

        public void Configure(MillInteriorWalkthrough walkthrough, MillBridgeRepair repair, Camera camera,
            GameObject[] sceneWorlds, Transform tabletopCamera, Transform workbenchCamera, Transform cosmosCamera,
            Transform rock, Transform[] actionStations, Transform[] tripStartPoints, Transform[] tripFacingPoints,
            Transform wheel, Transform scaleWheel, Vector3 axis,
            GameObject flag, GameObject span, GameObject wedge,
            GameObject optics, GameObject shower, Transform reachingHand, Transform mark, Shader shader,
            Transform roofEntry, Transform roofDirection, Transform cameraStation)
        {
            walker = walkthrough; bridge = repair; view = camera; worlds = sceneWorlds;
            tableView = tabletopCamera; benchView = workbenchCamera; spaceView = cosmosCamera; asteroid = rock;
            stations = actionStations; tripStarts = tripStartPoints; tripFacings = tripFacingPoints;
            flywheel = wheel; tableFlywheel = scaleWheel; flywheelAxis = axis;
            serviceFlag = flag; tableSpan = span; tableWedge = wedge; lens = optics;
            authoredLooseSpanPosition = span.transform.localPosition;
            authoredLooseSpanRotation = span.transform.localRotation;
            fragments = shower; hand = reachingHand; wristMark = mark; transitionShader = shader;
            roofSpawn = roofEntry; roofLook = roofDirection; photographer = cameraStation;
            RememberStage();
        }

        private void RememberStage()
        {
            tableRoot = worlds[0].transform;
            tableOrigin = tableRoot.position;
            tableOriginScale = tableRoot.localScale;
            wristInTable = wristMark != null ? tableRoot.InverseTransformPoint(wristMark.position) : Vector3.zero;
            asteroidStart = asteroid.localPosition;
            asteroidStartRotation = asteroid.localRotation;
            handStart = hand.localPosition;
            fragmentsHome = fragments.transform.localPosition;
            Pose loose = LooseSpanPose;
            spanStart = loose.position;
            spanStartRotation = loose.rotation;
            fragmentStarts = new Vector3[fragments.transform.childCount];
            for (int i = 0; i < fragmentStarts.Length; i++)
                fragmentStarts[i] = fragments.transform.GetChild(i).localPosition;
            if (flywheel != null)
                wheelStart = flywheel.localRotation;
            if (tableFlywheel != null)
                tableWheelStart = tableFlywheel.localRotation;
        }

        private void Start()
        {
#if UNITY_ANDROID
            Debug.Log("STARQUEST: campaign scene loaded.");
#endif
            keyboardInteract = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            keyboardInteract.AddBinding("<Keyboard>/enter");
            keyboardInteract.performed += _ => keyboardTap = true;
            keyboardInteract.Enable();
            lampAction = new InputAction("Scale lamp", InputActionType.Button, "<Keyboard>/q");
            lampAction.AddBinding("<Gamepad>/buttonEast");
            lampAction.performed += _ => lampTap = true;
            lampAction.Enable();
            replayAction = new InputAction("Replay", InputActionType.Button, "<Keyboard>/r");
            replayAction.AddBinding("<Gamepad>/select");
            replayAction.performed += _ => replayTap = true;
            replayAction.Enable();
            pointerAction = new InputAction("HUD pointer", InputActionType.Button, "<Mouse>/leftButton");
            pointerAction.performed += context => pointerDown = ((Mouse)context.control.device).position.ReadValue();
            pointerAction.canceled += context =>
            {
                if (context.control?.device is Mouse pointer)
                    pointerUp = pointer.position.ReadValue();
            };
            pointerAction.Enable();
            RememberStage();
            scalePivot = new GameObject("Lamp transition pivot").transform;
            scalePivot.SetParent(transform);
            if (transitionShader != null)
            {
                transition = gameObject.AddComponent<ScaleTransition>();
                transition.Attach(view, transitionShader);
            }
            cinematics = gameObject.AddComponent<MillCinematics>();
            cinematics.Attach(view);
            spokenDialogue = GetComponent<MillSpokenDialogue>();
            speakers = FindObjectsByType<MillDialogNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            bridgeLook = MillBridgeLook.Attach(bridgeSeat, bridgeGuide, stations?[(int)Beat.InspectBridge]);
            foreach (var marker in InteriorRoot.GetComponentsInChildren<Transform>(true))
                if (marker.name == "SQ_PathBridgeTurn")
                {
                    bridgeArrival = marker;
                    break;
                }
            Application.onBeforeRender += ApplyHeadPose;
            ResetRun();
        }

        // Leaving the window mid-walk pauses, so returning never finds the player wandering or the cursor trapped.
        private void OnApplicationFocus(bool focused)
        {
            if (focused || !Application.isPlaying || Application.isEditor || Application.runInBackground || MillPlayerInput.Read().IsXr)
                return;
            if (InInterior)
            {
                pausedOnFocusLoss = true;
                paused = true;
            }
            StopImpactRumble();
            dragArmed = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void OnDestroy()
        {
            keyboardInteract?.Dispose();
            lampAction?.Dispose();
            replayAction?.Dispose();
            pointerAction?.Dispose();
            hatchMount?.ReleaseGraphics();
            StopImpactRumble();
            Application.onBeforeRender -= ApplyHeadPose;
            trackedHands.Dispose();
            foreach (var subsystem in inputSubsystems)
                subsystem.trackingOriginUpdated -= Recenter;
        }

        public void ResetRun()
        {
            if (cinematics != null)
                cinematics.Stop();
            StopImpactRumble();
            impactActive = impactBroken = false;
            Current = Beat.Alert; Departures = 0; drive.Reset(); bridge.SetInstalled(true);
            phaseTime = 0; feedbackUntil = 0; restartArmedUntil = 0; paused = false; waitingForArrival = false;
            pressedAsteroid = false; onRoof = false; alignment = .82f;
            controllerFlickPrimed = false;
            hold = 0; holdLatched = false; wheelSpeed = 0;
            orbitHintDone = false; controlsDone = false; orbitHintUntil = controlsUntil = 0;
            epilogueAt = -1f;
            bridgeRevealUntil = openingFilmAt = 0f;
            pausedOnFocusLoss = false;
            keyboardTap = lampTap = replayTap = false;
            pendingLamp = null;
            pointerOn = 0;
            pointerDown = pointerUp = null;
            orbitYaw = orbitPitch = 0; orbitZoom = 1f;
            gamepadAim = new Vector2(.5f,.5f);
            asteroid.localPosition = asteroidStart;
            asteroid.localRotation = asteroidStartRotation;
            hand.localPosition = handStart;
            fragments.transform.localPosition = fragmentsHome;
            for (int i = 0; i < fragmentStarts.Length; i++)
                fragments.transform.GetChild(i).localPosition = fragmentStarts[i];
            if (flywheel != null)
                flywheel.localRotation = wheelStart;
            if (tableFlywheel != null)
                tableFlywheel.localRotation = tableWheelStart;
            Cue?.Invoke("reset");
            RefreshStage();
            MoveCamera(0);
        }

        private float epilogueAt = -1f;

        private bool PlayCutscene(int shot) => cinematics != null && cinematics.TryPlay(shot, headsetLayout);

        private static int World(Beat beat) => beat switch
        {
            Beat.InspectBridge or Beat.ReturnFirst or Beat.AlignBearing or Beat.InsertKey or Beat.RaiseFlag or
            Beat.ReturnSecond or Beat.Calibrate or Beat.Photograph or Beat.ReturnThird => 1,
            Beat.Asteroid or Beat.Victory => 2,
            _ => 0
        };

        private static bool UsesLamp(Beat beat) => beat is Beat.ShrinkFirst or Beat.ShrinkSecond or Beat.ShrinkThird
            or Beat.ReturnFirst or Beat.ReturnSecond or Beat.ReturnThird or Beat.Enlarge;

        public bool CanInteract(Vector3 position)
        {
            if (Transitioning || UsesLamp(Current) || Current >= Beat.Asteroid)
                return false;
            if (World(Current) != 1)
                return true;
            if (Target == null)
                return false;
            Vector3 difference = Target.position - position;
            if (Current == Beat.InspectBridge)
                return Mathf.Abs(difference.y) <= 2f && new Vector2(difference.x, difference.z).sqrMagnitude <= 3.6f * 3.6f;
            return Mathf.Abs(difference.y) < 1.8f && new Vector2(difference.x, difference.z).sqrMagnitude < 2.2f * 2.2f;
        }

        private MillDialogNpc NearbySpeaker()
        {
            if (!InInterior || speakers == null)
                return null;
            MillDialogNpc closest = null;
            Vector3 feet = walker.transform.position;
            float best = 2.2f * 2.2f;
            foreach (var speaker in speakers)
            {
                if (speaker == null || !speaker.isActiveAndEnabled)
                    continue;
                Vector3 offset = speaker.transform.position - feet;
                float distance = offset.sqrMagnitude;
                if (distance >= best || Mathf.Abs(offset.y) > .8f)
                    continue;
                // Only a real wall between you blocks talking (rails, posts and bridge trusses do not).
                Vector3 eye = feet + Vector3.up * 1.5f, them = speaker.transform.position + Vector3.up * 1.5f;
                bool walled = false;
                foreach (var hit in Physics.RaycastAll(eye, them - eye, Vector3.Distance(eye, them), 1 << 2, QueryTriggerInteraction.Ignore))
                {
                    // House walls and the mill's outer shell; door frames, rails, trusses and props never block a chat.
                    var owner = hit.collider.transform.parent;
                    string group = owner != null && owner.parent != null ? owner.parent.name : "";
                    bool house = owner != null && owner.name.StartsWith("SQ_Home_", System.StringComparison.Ordinal)
                        || hit.collider.name.StartsWith("SQ_Home_", System.StringComparison.Ordinal);
                    bool shell = group.Contains("shell") || group.Contains("rear wall") || group.Contains("Front service end");
                    if (house || shell)
                    {
                        walled = true;
                        break;
                    }
                }
                if (walled)
                    continue;
                closest = speaker;
                best = distance;
            }
            return closest;
        }

        private void PlayerInteract()
        {
            var input = MillPlayerInput.Read();
            if (input.UsesHands && AtBridgeInspection && Target != null
                && Vector3.Angle(view.transform.forward, Target.position + Vector3.up * .25f - view.transform.position) > 29f
                && (!bridge.HasFallenSpan || Vector3.Angle(view.transform.forward, bridge.FallenSpanPoint - view.transform.position) > 29f))
            {
                Notice("看向桥头铜牌或下方掉落的桥件，再捏合检查。", 2.5f);
                return;
            }
            if (Current == Beat.RefitBridge)
            {
                Notice("拿起桥件，移到两道发光的桥座之间再松手。");
                return;
            }
            Vector3 position = walker.transform.position;
            if (CanInteract(position))
            {
                if (HoldBeat && !holdLatched && hold < .12f)
                    Notice("保持操作，等进度环填满。", 2f);
                if (!HoldBeat)
                    Interact(position, Adjustable ? alignment : Calibration);
                return;
            }
            if (Current >= Beat.Asteroid)
                return;
            var speaker = NearbySpeaker();
            if (speaker != null)
            {
                float duration = spokenDialogue != null ? spokenDialogue.TalkTo(speaker) : 0f;
                speaker.Respond(duration > 0 ? duration : 3f);
                if (duration <= 0)
                    Notice(speaker.Greeting);
                return;
            }
            var resident = InInterior ? MillStreetLife.Nearest(position, 2.4f, out _) : null;
            if (resident != null)
            {
                spokenDialogue?.TalkToResident(resident, position);
                return;
            }
            if (InteriorReturnReady)
                Notice(MillPlayerInput.Read().UsesHands ? "右手捏合回到桌面。"
                    : InputDeviceUsesController() ? "按 B 回到桌面。" : "按 Q 或点击返回按钮回到桌面。");
            else if (Current == Beat.InspectBridge && Target != null && position.y < Target.position.y - 2f)
                Notice(MillPlayerInput.Read().UsesHands
                    ? "看向东侧楼梯，左手捏合前往。接着选楼梯和平台。"
                    : "上东侧楼梯，检查传动桥的黄铜控制器。");
            else if (World(Current) == 1 && Target != null)
                Notice($"前往标记的工作台，距离 {Vector3.Distance(position, Target.position):0} 米。");
        }

        public bool Interact(Vector3 position, float calibration)
        {
            if (!CanInteract(position))
                return false;
            switch (Current)
            {
                case Beat.Alert:
                case Beat.RefitBridge: return false;
                case Beat.AlignBearing: return false;
                case Beat.InsertKey: return false;
                case Beat.RaiseFlag: return false;
                case Beat.ServiceHatch:
                    if (drive.Phase == MillDrivePhase.ServiceFlagRaised)
                    {
                        Notice("先抓住楔块，向外拔出，再关上检修盖。");
                        return false;
                    }
                    if (!drive.TryCloseHatch()) return false;
                    break;
                case Beat.Calibrate:
                    if (calibration < .37f || calibration > .68f)
                    {
                        Notice("稳住灯，指针进入黄铜色区间时确认。");
                        Cue?.Invoke("reject");
                        return false;
                    }
                    break;
                case Beat.Photograph:
                    if (!onRoof)
                    {
                        onRoof = true;
                        walker.MoveTo(roofSpawn, roofLook);
                        RefreshStage();
                        if (headsetLayout)
                            trackingReady = false;
                        Cue?.Invoke("advance");
                        PlayCutscene(8);
                        return true;
                    }
                    if (!Aligned(calibration))
                    {
                        Notice("移动第二张底片，直到固定星点重合。");
                        Cue?.Invoke("reject");
                        return false;
                    }
                    break;
                case Beat.FocusLens:
                    if (!Aligned(calibration))
                    {
                        Notice("调整镜片，直到光斑聚焦。");
                        Cue?.Invoke("reject");
                        return false;
                    }
                    break;
            }
            int shot = Current switch
            {
                Beat.InspectBridge => 3,
                Beat.ServiceHatch => 6,
                Beat.Calibrate => 7,
                _ => 0,
            };
            Advance();
            Cue?.Invoke("advance");
            if (shot != 0)
                PlayCutscene(shot);
            return true;
        }

        public bool IsAtBridgeSeat(Vector3 position, bool directHand = false)
        {
            if (bridgeSeat == null)
                return false;
            if (directHand)
            {
                Vector3 delta = position - bridgeSeat.position;
                return Vector3.ProjectOnPlane(delta, Vector3.up).sqrMagnitude <= .08f * .08f
                    && Mathf.Abs(delta.y) <= .10f;
            }
            Vector3 offset = bridgeSeat.InverseTransformPoint(position);
            return new Vector2(offset.x, offset.z).sqrMagnitude < .105f * .105f
                && Mathf.Abs(offset.y) < .20f;
        }

        internal bool TryTablePointer(MillPlayerInput input, out Ray pointer)
        {
            pointer = default;
            if (input.UsesHands)
            {
                Vector3 pointerDirection = view.transform.forward;
                if (trackingReady && view.transform.parent != null)
                {
                    Vector3 aim = input.HasGaze ? input.GazeForward
                        : input.HasRightPose ? input.RightRotation * Vector3.forward : Vector3.zero;
                    aim = view.transform.parent.TransformDirection(trackingYaw * aim);
                    if (Vector3.Dot(pointerDirection, aim) > .35f)
                        pointerDirection = aim;
                }
                pointer = new Ray(view.transform.position, pointerDirection);
                return true;
            }
            if (!input.HasRightPose || !trackingReady || view.transform.parent == null)
                return false;
            var parent = view.transform.parent;
            Vector3 origin = parent.TransformPoint(ViewOffset() + trackingYaw * (input.RightPosition - trackingOrigin));
            Vector3 direction = parent.TransformDirection(trackingYaw * input.RightRotation * Vector3.forward);
            pointer = new Ray(origin, direction);
            return true;
        }

        internal void SetBridgeFit(bool ready) => bridgeLook?.SetReady(ready);
        internal void SetBridgeFitPhase(MillBridgeFit.Phase phase, float progress) => bridgeLook?.SetPhase(phase, progress);
        internal void SetBridgePickupHint(Bounds bounds, bool shown) => bridgeLook?.SetPickupHint(bounds, shown);
        internal void PulseBridgeFit() => Cue?.Invoke("hold");

        internal bool IsOpeningSpanClear(Vector3 position, bool directHand)
        {
            if (bridgeSeat == null)
                return false;
            Vector3 offset = position - bridgeSeat.position;
            // Bare hands lift the part clear. A flat pointer can slide it clear of the socket instead.
            return directHand ? offset.y >= .06f
                : Vector3.ProjectOnPlane(offset, Vector3.up).sqrMagnitude >= Mathf.Pow(.19f * bridgeSeat.lossyScale.y, 2f);
        }

        internal bool TryRemoveOpeningSpan(Vector3 position, bool directHand)
        {
            if (Current != Beat.Alert || paused || Transitioning || !bridge.IsInstalled || !IsOpeningSpanClear(position, directHand))
                return false;
            bridge.SetInstalled(false);
            Advance();
            Cue?.Invoke("bridge-fall");
            if (Application.isPlaying)
                openingFilmAt = Time.unscaledTime + 1.6f;
            return true;
        }

        public bool TrySeatBridge(Vector3 position, bool directHand = false)
        {
            if (Current != Beat.RefitBridge || Transitioning || paused || !IsAtBridgeSeat(position, directHand))
                return false;
            SetBridgeFit(true);
            if (Application.isPlaying)
                bridgeRevealUntil = Time.unscaledTime + 1f;
            bridge.SetInstalled(true);
            Advance();
            Cue?.Invoke("advance");
            return true;
        }

        public bool UseLamp(bool animate)
        {
            if (!UsesLamp(Current) || Transitioning)
                return false;
            transitionFrom = World(Current);
            int shot = Current switch { Beat.ShrinkFirst => 2, Beat.ReturnFirst => 4, Beat.Enlarge => 9, _ => 0 };
            bool becomingLarge = Current is Beat.ReturnFirst or Beat.ReturnSecond or Beat.ReturnThird or Beat.Enlarge;
            Current++;
            transitionTo = World(Current);
#if UNITY_ANDROID
            Debug.Log($"STARQUEST: scale lamp advanced to {Current}.");
#endif
            if (transitionTo == 1)
                Departures++;
            phaseTime = 0;
            if (animate && !reduced && shot != 0 && PlayCutscene(shot))
            {
                MoveCamera(transitionTo);
                RefreshStage();
                return true;
            }
            if (!animate || transition == null)
            {
                MoveCamera(transitionTo);
                RefreshStage();
                return true;
            }
            waitingForArrival = true;
            Cue?.Invoke("lamp");
            transitionTime = 0;
            scalePivot.localPosition = Vector3.zero;
            scalePivot.localScale = Vector3.one;
            transition.Begin(scalePivot, Vector3.zero, becomingLarge ? .35f : 2.8f, reduced);
            if (wristMark != null && transitionFrom == 0)
                wristMark.gameObject.SetActive(true);
            return true;
        }

        private void RequestLamp(MillPlayerInput input)
        {
            if (!UsesLamp(Current) || (paused && !pausedOnFocusLoss))
            {
                if (InInterior)
                    Notice(Current == Beat.InspectBridge ? "先检查上层传动桥，再回桌面。"
                        : "完成当前维修后，就能回桌面。");
                return;
            }
            if (input.IsXr && Current == Beat.Enlarge && !(input.UsesHands ? input.LeftPinchHeld : PointsAtWrist(input)))
            {
                Notice(input.UsesHands ? "先捏住左手，再用右手捏一下，把光束照到自己身上。"
                    : "让右手柄指向左手腕，再按 B。");
                return;
            }
            pendingLamp = Current;
        }

        private bool UsePendingLamp()
        {
            if (pendingLamp != Current)
            {
                pendingLamp = null;
                return false;
            }
            if (paused || Transitioning)
                return false;
            pendingLamp = null;
            return UseLamp(true);
        }

        public bool Flick(Vector2 motion, bool startedOnRock)
        {
            if (Transitioning || Current != Beat.Asteroid || !startedOnRock || motion.sqrMagnitude < 26f * 26f)
                return false;
            impactActive = Application.isPlaying;
            impactBroken = false;
            impactOrigin = asteroid.localPosition;
            impactDirection = motion.normalized;
            Advance();
            if (impactActive)
            {
                Cue?.Invoke("impact");
                var input = MillPlayerInput.Read();
                if (input.IsXr)
                {
                    var right = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
                    if (right.TryGetHapticCapabilities(out var capabilities) && capabilities.supportsImpulse)
                        right.SendHapticImpulse(0, .72f, .1f);
                }
                else if (input.HasController && Gamepad.current != null)
                {
                    impactPad = Gamepad.current;
                    impactPad.SetMotorSpeeds(.65f, .36f);
                }
            }
            // Let the live shower develop before the epilogue plays.
            epilogueAt = 6.5f;
            return true;
        }

        private void StepAsteroidImpact()
        {
            Vector3 swipe = new(impactDirection.x, impactDirection.y, .18f);
            if (!impactBroken && phaseTime >= ImpactHold)
            {
                impactBroken = true;
                asteroid.gameObject.SetActive(false);
                fragments.transform.localPosition = impactOrigin + swipe * .11f;
                fragments.SetActive(true);
                Cue?.Invoke("fracture");
            }
            else if (!impactBroken)
            {
                asteroid.localPosition = impactOrigin + swipe * (.075f * phaseTime / ImpactHold);
            }

            float recoil = Mathf.Clamp01(1f - phaseTime / ImpactRecovery);
            hand.localPosition = handStart + swipe * (.23f * recoil) - Vector3.forward * (.095f * recoil);
            if (!headsetLayout)
            {
                float kick = reduced ? 0f : Mathf.Max(0f, 1f - phaseTime / .19f);
                view.transform.localPosition = -swipe * (.055f * kick * kick);
            }
            if (phaseTime >= .13f)
                StopImpactRumble();
            if (phaseTime >= ImpactRecovery)
            {
                impactActive = false;
                Cue?.Invoke("victory");
            }
        }

        private void StopImpactRumble()
        {
            if (impactPad != null)
            {
                impactPad.SetMotorSpeeds(0f, 0f);
                impactPad = null;
            }
        }

        private void Advance()
        {
            Current++;
            phaseTime = 0;
            alignment = .82f;
            RefreshStage();
            if (Application.isPlaying && InteriorReturnReady && !headsetLayout)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void RefreshStage()
        {
            bool flagRaised = drive.Phase == MillDrivePhase.ServiceFlagRaised;
            if (hatchMount != null)
                hatchMount.SetRaised(flagRaised);
            else
                serviceFlag.SetActive(flagRaised);
            tableSpan.SetActive(bridge.IsInstalled || Current == Beat.RefitBridge);
            tableSpan.transform.localPosition = bridge.IsInstalled && bridgeSeat != null ? bridgeSeat.localPosition : spanStart;
            tableSpan.transform.localRotation = bridge.IsInstalled && bridgeSeat != null ? bridgeSeat.localRotation : spanStartRotation;
            if (bridgeGuide != null)
                bridgeGuide.SetActive(BridgeCloseup);
            bridgeLook?.SetOpeningGap(Current == Beat.ShrinkFirst);
            tableWedge.SetActive(drive.Phase < MillDrivePhase.WedgeRemoved && (hatchMount == null || flagRaised));
            lens.SetActive(Current >= Beat.FocusLens);
            bool holdingImpact = impactActive && !impactBroken;
            asteroid.gameObject.SetActive(Current != Beat.Victory || holdingImpact);
            fragments.SetActive(Current == Beat.Victory && !holdingImpact);
            if (wristMark != null)
                wristMark.gameObject.SetActive(UsesLamp(Current));
            if (Application.isPlaying)
                RenderSettings.fog = World(Current) == 1 && !onRoof;
            if (World(Current) == 1 && roofSky != null)
                RenderSettings.skybox = onRoof ? roofSky : citySky;
        }

        private Transform EnsureAnchor()
        {
            if (anchor != null)
                return anchor;
            anchor = transform.Find("Camera anchor");
            if (anchor == null)
            {
                anchor = new GameObject("Camera anchor").transform;
                anchor.SetParent(transform, false);
            }
            return anchor;
        }

        private Transform TableShot()
        {
            if (ServiceHatchCloseup)
                return hatchMount.View;
            if (BridgeCloseup && bridgeView != null)
                return bridgeView;
            return headsetLayout || Current == Beat.Alert || benchView == null ? tableView : benchView;
        }

        private static Quaternion Level(Quaternion rotation)
        {
            Vector3 forward = Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up);
            return forward.sqrMagnitude < 1e-4f ? Quaternion.identity : Quaternion.LookRotation(forward, Vector3.up);
        }

        private void ApplyTableZoom(float zoom)
        {
            if (tableRoot == null)
                return;
            float layoutScale = headsetLayout ? (BridgeCloseup || ServiceHatchCloseup ? HeadsetBridgeScale : HeadsetTableScale) : 1f;
            Vector3 baseScale = tableOriginScale * layoutScale;
            Vector3 pivot = tableOrigin + tableRoot.rotation * Vector3.Scale(baseScale, wristInTable);
            tableRoot.localScale = baseScale * zoom;
            tableRoot.position = pivot + (tableOrigin - pivot) * zoom;
        }

        private void MoveCamera(int world)
        {
            var input = Application.isPlaying ? MillPlayerInput.Read() : default;
            headsetLayout = input.IsXr;
            for (int i = 0; i < worlds.Length; i++)
                worlds[i].SetActive(i == world);
            ApplyTableZoom(1f);
            if (world == 1)
            {
                int trip = Mathf.Clamp(Departures - 1, 0, 2);
                bool hasTrip = tripStarts != null && tripStarts.Length > trip && tripStarts[trip] != null
                    && tripFacings != null && tripFacings.Length > trip && tripFacings[trip] != null;
                if (Application.isPlaying && trip == 0 && Current == Beat.InspectBridge)
                {
                    Physics.SyncTransforms();
                    bridge.RevealFallenSpan();
                }
                if (input.UsesHands && trip == 0 && Current == Beat.InspectBridge && bridgeArrival != null && Target != null)
                {
                    walker.EnterInterior(bridgeArrival, Target);
                }
                else if (hasTrip)
                    walker.EnterInterior(tripStarts[trip], tripFacings[trip]);
                else
                    walker.EnterInterior();
            }
            else
            {
                Transform stage = world == 0 ? TableShot() : spaceView;
                var root = EnsureAnchor();
                // A headset never inherits the shot's pitch or roll: the horizon stays level.
                root.SetPositionAndRotation(stage.position, headsetLayout ? Level(stage.rotation) : stage.rotation);
                if (world == 0 && (input.UsesHands || input.IsXr && ServiceHatchCloseup)
                    && handsOn != null && handsOn.TryReachFocus(out var gripArea))
                    root.position = gripArea + Vector3.up * .31f - root.forward * (BridgeCloseup || ServiceHatchCloseup ? .42f : .48f);
                view.transform.SetParent(root, false);
                view.transform.localPosition = Vector3.zero;
                view.transform.localRotation = Quaternion.identity;
            }
            view.nearClipPlane = world == 1 ? .045f : headsetLayout && world == 0 ? .02f : .025f;
            view.farClipPlane = world == 2 ? 150 : 110;
            if (!headsetLayout)
                view.fieldOfView = world == 1 ? 66 : world == 0 ? 46 : 57;
            view.backgroundColor = world == 2 ? new Color(.015f,.024f,.059f) : new Color(.18f,.235f,.28f);
            // The city's vault openings look out on daylit sky rather than a flat void.
            view.clearFlags = world != 0 && RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            RenderSettings.fog = world == 1 && !onRoof;
            if (headsetLayout)
                trackingReady = false;
            if (Application.isPlaying)
            {
                Cursor.lockState = world == 1 ? CursorLockMode.Locked : CursorLockMode.None;
                Cursor.visible = world != 1;
            }
        }

        private void Update()
        {
            var input = MillPlayerInput.Read();
            input.Interact |= keyboardTap;
            input.Lamp |= lampTap;
            input.Restart |= replayTap;
            keyboardTap = lampTap = replayTap = false;
            if (input.UsesHands)
            {
                if (input.Interact)
                    Debug.Log($"STARQUEST HANDS: right pinch at {Current}.");
                input.Lamp |= !paused && input.Interact && UsesLamp(Current);
                input.Restart |= !paused && input.Interact && Current == Beat.Victory;
                bool grabbing = handsOn != null && handsOn.HasPartToGrab;
                if (UsesLamp(Current) || Current >= Beat.Asteroid || grabbing || paused)
                    input.Interact = input.InteractHeld = false;
            }
            var mouse = Mouse.current;
            if (input.Restart && HandleRestart())
                return;
            if (pausedOnFocusLoss && Application.isFocused && (input.Interact || input.Lamp))
                SetPaused(false);
            if (input.Lamp)
                RequestLamp(input);
            // Keep the on-screen action live through a cosmetic overlay. A button click is consumed
            // by the button, so its down edge cannot also act as a generic cutscene skip.
            Beat beforePointer = Current;
            bool overAction = HandlePointer(input);
            if (beforePointer != Current)
                return;
            if (PlayingCutscene)
            {
                cinematics.ShowHeadsetControls(input.IsXr && InteriorReturnReady && Current != Beat.Victory
                    ? (input.UsesHands ? "右手捏合回桌面" : "B  回桌面") : null);
                cinematics.Step(pendingLamp == Current || input.Pause || (input.IsXr || input.HasController) && input.Interact
                    || (!input.IsXr && Keyboard.current?.spaceKey.wasPressedThisFrame == true));
                UsePendingLamp();
                return;
            }
            if (bridgeRevealUntil > 0f)
            {
                if (Time.unscaledTime >= bridgeRevealUntil)
                {
                    bridgeRevealUntil = 0f;
                    RefreshStage();
                    MoveCamera(0);
                    PlayCutscene(5);
                }
                return;
            }
            if (input.ReducedMotion)
            {
                reduced = !reduced;
                Notice(reduced ? "已开启舒缓动效，减少速度线和缩放运镜。" : "已关闭舒缓动效。");
            }
            if (waitingForArrival)
            {
                StepTransition(input);
                return;
            }
            if (input.IsXr != headsetLayout && World(Current) != 1)
                MoveCamera(World(Current));
            if (input.Pause)
                SetPaused(!paused);
            if (UsePendingLamp())
                return;
            if (paused)
            {
                StopImpactRumble();
                return;
            }
            if (openingFilmAt > 0f && Time.unscaledTime >= openingFilmAt)
            {
                openingFilmAt = 0f;
                if (Current == Beat.ShrinkFirst && PlayCutscene(1))
                    return;
            }
            phaseTime += Time.deltaTime;
            FollowTableShot();
            if (Adjustable && CanInteract(walker.transform.position))
            {
                float direction = Mathf.Clamp(input.Adjust.x,-1,1);
                alignment = Mathf.Clamp01(alignment + direction*Time.unscaledDeltaTime*.46f);
            }
            // The engine spins up from rest instead of starting at full speed.
            wheelSpeed = Mathf.MoveTowards(wheelSpeed, drive.IsRunning ? 48f : 0f, Time.deltaTime * 11f);
            if (wheelSpeed > 0f)
            {
                var currentWheel = World(Current) == 1 ? flywheel : tableFlywheel;
                if (currentWheel != null)
                    currentWheel.Rotate(flywheelAxis, Time.deltaTime*wheelSpeed, Space.World);
            }
            var beatBeforeHold = Current;
            StepHold(input);
            if (input.Interact && Current == beatBeforeHold)
                PlayerInteract();
            if (Current == Beat.Asteroid)
            {
                asteroid.localPosition = asteroidStart + Vector3.back * Mathf.Min(phaseTime * .12f, 1.25f);
                asteroid.Rotate(Vector3.up, Time.deltaTime * 12f, Space.World);
                if (input.HasController || input.UsesHands)
                    HandleControllerFlick(input);
                if (!input.IsXr && !input.HasController && mouse != null && mouse.leftButton.wasPressedThisFrame)
                {
                    mouseDown = mouse.position.ReadValue();
                    Vector3 center = view.WorldToScreenPoint(asteroid.position);
                    pressedAsteroid = ((Vector2)(center - mouseDown)).sqrMagnitude < Mathf.Pow(Screen.height * .14f, 2);
                }
                if (!input.IsXr && !input.HasController && mouse != null && mouse.leftButton.wasReleasedThisFrame)
                {
                    if (!overAction && !Flick(mouse.position.ReadValue() - (Vector2)mouseDown, pressedAsteroid))
                        Notice("从小行星的位置开始，向侧边挥击。");
                    pressedAsteroid = false;
                }
            }
            if (Current == Beat.Victory && epilogueAt > 0 && phaseTime >= epilogueAt)
            {
                epilogueAt = -1f;
                PlayCutscene(10);
            }
            if (impactActive)
                StepAsteroidImpact();
            if (Current == Beat.Victory && fragments.activeSelf)
            {
                float speed = 4f * Mathf.Exp(-phaseTime * .45f);
                Vector3 deflection = new(impactDirection.x, impactDirection.y, 0);
                deflection *= 3f * Mathf.Exp(-phaseTime * 6f);
                foreach (Transform fragment in fragments.transform)
                    fragment.localPosition += (fragment.forward * speed + deflection) * Time.deltaTime;
            }
        }

        internal bool CompleteBearingSlide()
        {
            if (Current != Beat.AlignBearing || paused || Transitioning || !drive.TryAlignBearing())
                return false;
            Advance();
            return true;
        }

        internal bool CompleteKeyInsertion()
        {
            if (Current != Beat.InsertKey || paused || Transitioning || !drive.TrySeatKey())
                return false;
            Advance();
            Cue?.Invoke("advance");
            return true;
        }

        internal bool CompleteFlagRaise()
        {
            if (Current != Beat.RaiseFlag || paused || Transitioning || !drive.TryRaiseFlag())
                return false;
            if (hatchMount == null && bridgeSeat != null)
            {
                hatchMount = MillHatchMount.Attach(InteriorRoot, bridgeSeat.parent, serviceFlag.transform, tableWedge.transform);
                if (hatchMount != null)
                    handsOn?.RememberWedgeRest();
            }
            Advance();
            Cue?.Invoke("advance");
            return true;
        }

        // Called after MillHandsOn validates the released wedge's pull distance.
        internal bool CompleteWedgePull()
        {
            if (Current != Beat.ServiceHatch || paused || Transitioning || !drive.TryRemoveWedge())
                return false;
            hold = 0;
            holdTicks = 0;
            holdLatched = true;
            RefreshStage();
            Notice(MillPlayerInput.Read().UsesHands ? "楔块已取出。右手长捏，关上检修盖。" : "楔块已取出。按住确认键关上检修盖。");
            Cue?.Invoke("advance");
            return true;
        }

        private void StepHold(MillPlayerInput input)
        {
            if (!input.InteractHeld)
                holdLatched = false;
            if (!HoldBeat || holdLatched || !input.InteractHeld)
            {
                hold = Mathf.MoveTowards(hold, 0, Time.unscaledDeltaTime * 3f);
                holdTicks = 0;
                return;
            }
            if (World(Current) == 1 && !CanInteract(walker.transform.position))
            {
                if (input.Interact)
                {
                    Notice("先到亮起的标记处。");
                    Cue?.Invoke("reject");
                }
                holdLatched = true;
                return;
            }
            hold += Time.unscaledDeltaTime / HoldTime;
            // Ratchet clicks while the remaining timed mechanisms move.
            int ticks = Mathf.FloorToInt(hold * 5);
            if (ticks > holdTicks)
            {
                holdTicks = ticks;
                Cue?.Invoke("hold");
            }
            if (hold < 1f)
                return;
            hold = 0;
            holdTicks = 0;
            holdLatched = true;
            Interact(walker.transform.position, Calibration);
        }

        private void StepTransition(MillPlayerInput input)
        {
            float previous = transitionTime;
            transitionTime += Time.unscaledDeltaTime;
            transition.Step(Time.unscaledDeltaTime);
            if (previous < CutTime && transitionTime >= CutTime)
            {
                MoveCamera(transitionTo);
                RefreshStage();
            }
            if (!reduced)
            {
                if (transitionFrom == 0 && transitionTime < CutTime)
                {
                    float travel = Smoother(transitionTime / CutTime);
                    ApplyTableZoom(Mathf.Pow(transitionTo == 1 ? ShrinkZoom : EnlargeZoom, travel));
                }
                else if (transitionTo == 0 && transitionTime >= CutTime)
                {
                    float travel = Smoother((transitionTime - CutTime) / (ScaleTransition.Duration - CutTime));
                    ApplyTableZoom(Mathf.Pow(ShrinkZoom, 1f - travel));
                }
            }
            waitingForArrival = transition.IsRunning;
            if (!waitingForArrival)
                ApplyTableZoom(1f);
        }

        private static float Smoother(float time)
        {
            time = Mathf.Clamp01(time);
            return time * time * time * (time * (time * 6f - 15f) + 10f);
        }

        private bool HandleRestart()
        {
            if (Current == Beat.Victory)
            {
                if (impactActive || epilogueAt > 0 || PlayingCutscene) return false;
                ResetRun();
                return true;
            }
            if (!paused)
            {
                Notice("先暂停，再重开游戏。");
                return false;
            }
            if (Time.unscaledTime < restartArmedUntil)
            {
                ResetRun();
                return true;
            }
            restartArmedUntil = Time.unscaledTime + 3f;
            return false;
        }

        private void SetPaused(bool value)
        {
            paused = value;
            pausedOnFocusLoss = false;
            restartArmedUntil = 0;
            bool lockCursor = InInterior && !InteriorReturnReady;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;
        }

        // On a desktop the giant can look around the scale model: drag (or the right stick) to orbit, scroll to
        // lean in. After a few idle seconds the view settles back on the framed shot.
        private void FollowTableShot()
        {
            if (World(Current) != 0 || headsetLayout || anchor == null || view.transform.parent != anchor)
                return;
            Transform shot = TableShot();
            if (BridgeCloseup || ServiceHatchCloseup)
                return;
            var input = MillPlayerInput.Read();
            var mouse = Mouse.current;
            Vector2 drag = input.HasController ? input.Look * (Time.unscaledDeltaTime * 60f) : Vector2.zero;
            float scroll = 0;
            if (mouse != null && !input.HasController)
            {
                if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                    dragArmed = !OverUi(mouse.position.ReadValue()) && !(handsOn != null && handsOn.Holding);
                if (handsOn != null && handsOn.Holding)
                    dragArmed = false;
                if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed)
                    dragArmed = false;
                if (dragArmed)
                    drag += mouse.delta.ReadValue() * .18f;
                if (!OverUi(mouse.position.ReadValue()))
                    scroll = mouse.scroll.ReadValue().y;
            }
            if (drag.sqrMagnitude > .01f || Mathf.Abs(scroll) > .01f)
                orbitHintDone = true;
            if (drag.sqrMagnitude > .0001f || Mathf.Abs(scroll) > .01f)
                orbitIdle = 0;
            else
                orbitIdle += Time.unscaledDeltaTime;
            orbitYaw = Mathf.Clamp(orbitYaw + drag.x, -42f, 42f);
            orbitPitch = Mathf.Clamp(orbitPitch - drag.y * .7f, -12f, 16f);
            orbitZoom = Mathf.Clamp(orbitZoom * (1f - scroll * .0009f), .62f, 1.2f);
            if (orbitIdle > 7f)
            {
                float settle = 1f - Mathf.Exp(-Time.unscaledDeltaTime * .8f);
                orbitYaw = Mathf.Lerp(orbitYaw, 0, settle);
                orbitPitch = Mathf.Lerp(orbitPitch, 0, settle);
                orbitZoom = Mathf.Lerp(orbitZoom, 1, settle);
            }
            // Orbit around the point the shot looks at on the worktop.
            Vector3 forward = shot.forward;
            float down = Mathf.Max(.15f, -forward.y);
            float tableHeight = tableRoot != null ? tableRoot.position.y + .45f : shot.position.y - 5f;
            Vector3 pivot = shot.position + forward * ((shot.position.y - tableHeight) / down);
            Quaternion turn = Quaternion.AngleAxis(orbitYaw, Vector3.up) * Quaternion.AngleAxis(orbitPitch, shot.right);
            Vector3 eye = pivot + turn * (shot.position - pivot) * orbitZoom;
            Quaternion look = turn * shot.rotation;
            float blend = reduced ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 3.2f);
            anchor.SetPositionAndRotation(Vector3.Lerp(anchor.position, eye, blend), Quaternion.Slerp(anchor.rotation, look, blend));
        }

        private void HandleControllerFlick(MillPlayerInput input)
        {
            if (!input.IsXr)
            {
                gamepadAim += input.Look * (Time.unscaledDeltaTime*.62f);
                gamepadAim = new Vector2(Mathf.Clamp01(gamepadAim.x),Mathf.Clamp01(gamepadAim.y));
            }
            if (input.FlickDown)
            {
                controllerFlickPrimed = false;
                if (input.IsXr && input.HasRightPose && trackingReady)
                {
                    var parent = view.transform.parent;
                    Vector3 handPoint = parent.TransformPoint(ViewOffset() + trackingYaw*(input.RightPosition-trackingOrigin));
                    Vector3 ray = parent.TransformDirection(trackingYaw*input.RightRotation*Vector3.forward);
                    controllerFlickPrimed = input.UsesHands && TryTablePointer(input, out var aim)
                        ? Vector3.Angle(aim.direction, asteroid.position - aim.origin) < 18f
                        : Vector3.Angle(ray,asteroid.position-handPoint) < 18f;
                    controllerFlickStart = input.RightPosition;
                    controllerFlickRotation = input.RightRotation;
                }
                else if (!input.IsXr)
                {
                    Vector3 center = view.WorldToViewportPoint(asteroid.position);
                    controllerFlickPrimed = center.z > 0 && Vector2.Distance(center,gamepadAim) < .16f;
                    controllerFlickStart = gamepadAim;
                }
            }
            if (!input.FlickUp)
                return;
            bool moved = input.IsXr
                ? input.HasRightPose && (Vector3.Distance(input.RightPosition,controllerFlickStart) > .115f
                    || Quaternion.Angle(input.RightRotation,controllerFlickRotation) > 25f)
                : Vector2.Distance(controllerFlickStart,gamepadAim) > .048f;
            Vector3 displacement = input.IsXr ? trackingYaw * (input.RightPosition - controllerFlickStart)
                : (Vector3)gamepadAim - controllerFlickStart;
            Vector2 direction = new(displacement.x, displacement.y);
            if (direction.sqrMagnitude < .0001f)
                direction = Vector2.right;
            if (!moved || !Flick(direction.normalized * 40f, controllerFlickPrimed))
                Notice(input.UsesHands ? "看向小行星，右手捏住并向侧边挥，再松手。"
                    : "对准小行星后按住扳机，向侧边挥动再松开。");
            controllerFlickPrimed = false;
        }

        private static bool PointsAtWrist(MillPlayerInput input)
        {
            if (!input.HasRightPose || !input.HasLeftPose)
                return false;
            Vector3 wrist = input.LeftPosition-input.RightPosition;
            return wrist.sqrMagnitude > .008f && wrist.sqrMagnitude < 1.1f
                && Vector3.Angle(input.RightRotation*Vector3.forward,wrist) <= 33f;
        }

        private Vector3 ViewOffset() => World(Current) == 1 && view.transform.parent == walker.transform
            ? Vector3.up*1.53f : Vector3.zero;

        internal bool TryLeftHandRay(MillPlayerInput input, out Ray ray)
        {
            ray = default;
            if (!input.HasLeftPose || !trackingReady || view.transform.parent == null)
                return false;
            var parent = view.transform.parent;
            ray = new Ray(parent.TransformPoint(ViewOffset() + trackingYaw * (input.LeftPosition - trackingOrigin)),
                parent.TransformDirection(trackingYaw * input.LeftRotation * Vector3.forward));
            return true;
        }

        internal bool TryRightGripPoint(MillPlayerInput input, out Vector3 position)
        {
            position = default;
            if (!input.HasRightGrip || !trackingReady || view.transform.parent == null)
                return false;
            position = view.transform.parent.TransformPoint(ViewOffset() + trackingYaw * (input.RightGripPoint - trackingOrigin));
            return true;
        }

        internal void CenterHorizontalTracking()
        {
            var head = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (trackingReady && head.TryGetFeatureValue(XRUsages.devicePosition, out Vector3 position))
            {
                trackingOrigin.x = position.x;
                trackingOrigin.z = position.z;
            }
        }

        private void Recenter(XRInputSubsystem _) => trackingReady = false;

        private void SubscribeRecenter()
        {
            if (subscribedRecenter)
                return;
            SubsystemManager.GetSubsystems(inputSubsystems);
            foreach (var subsystem in inputSubsystems)
                subsystem.trackingOriginUpdated += Recenter;
            subscribedRecenter = inputSubsystems.Count > 0;
        }

        // Called in LateUpdate and again just before rendering, so the head pose is as fresh as the device allows.
        private void ApplyHeadPose()
        {
            var input = MillPlayerInput.Read();
            if (view == null || !input.IsXr)
            {
                trackedHands.Hide();
                return;
            }
            var head = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(XRNode.CenterEye);
            if (!head.TryGetFeatureValue(XRUsages.devicePosition,out Vector3 position)
                || !head.TryGetFeatureValue(XRUsages.deviceRotation,out Quaternion rotation))
                return;
            if (!trackingReady)
            {
                // Each arrival (and each system recenter) puts the player at the shot, facing its direction.
                trackingOrigin = position;
                trackingYaw = Quaternion.Inverse(Level(rotation));
                trackingReady = true;
            }
            view.transform.localPosition = ViewOffset() + trackingYaw*(position-trackingOrigin);
            view.transform.localRotation = trackingYaw*rotation;
            if (input.UsesHands && !PlayingCutscene && World(Current) != 2 && view.transform.parent != null)
                trackedHands.Place(view.transform.parent, ViewOffset() - trackingYaw * trackingOrigin, trackingYaw, input);
            else
                trackedHands.Hide();
        }

        private void LateUpdate()
        {
            var input = MillPlayerInput.Read();
            if (!input.IsXr)
            {
                if (xrCard != null)
                    xrCard.SetActive(false);
                return;
            }
            SubscribeRecenter();
            ApplyHeadPose();
            if (xrPrompt == null)
                CreateXrCard();
            bool showCard = !Transitioning || Current == Beat.Victory && !PlayingCutscene;
            xrCard.SetActive(showCard);
            if (!showCard)
                return;
            PlaceXrCard();
            var (speaker,title,line,action) = Prompt(input);
            if (InInterior && !UsesLamp(Current) && GuidanceTarget != null)
            {
                Vector3 direction = GuidanceTarget.position-view.transform.position;
                float heading = Vector3.SignedAngle(Vector3.ProjectOnPlane(view.transform.forward,Vector3.up),
                    Vector3.ProjectOnPlane(direction,Vector3.up),Vector3.up);
                string turn = Mathf.Abs(heading) < 13 ? "前方" : heading < 0 ? "向左看" : "向右看";
                if (!input.UsesHands || !AtBridgeInspection)
                    action += $"\n{direction.magnitude:0.0} 米  {turn}";
            }
            if (AdjustingStation || Current == Beat.Calibrate && CanInteract(walker.transform.position))
            {
                float value = Current == Beat.Calibrate ? Calibration : alignment;
                bool ready = Current == Beat.Calibrate ? value >= .37f && value <= .68f : Aligned(value);
                action += ready ? (input.UsesHands ? "\n对准了，右手捏合确认" : "\n对准了，按 A 确认") : $"\n{Mathf.RoundToInt(value*100):00}%";
            }
            if (HoldBeat && hold > .02f)
                action += "\n" + new string('|', Mathf.RoundToInt(hold * 12)).PadRight(12, '.');
            if (Time.unscaledTime < feedbackUntil)
                action += "\n"+feedback;
            string status = life != null ? life.Status : null;
            if (status != null)
                action += "\n<color=#ffd27a>" + status + "</color>";
            xrPrompt.text = $"<color=#94d6c7>{speaker}</color>\n<size=27>{title}</size>\n{line}\n<color=#f1be78>{action}</color>";
        }

        private void CreateXrCard()
        {
            xrCard = new GameObject("Headset objective",typeof(RectTransform),typeof(Canvas),typeof(Image));
            var rect = (RectTransform)xrCard.transform;
            rect.sizeDelta = new Vector2(550,200);
            rect.localScale = Vector3.one*.00162f;
            xrCard.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            xrCard.GetComponent<Image>().color = new Color(.026f,.063f,.075f,.91f);
            xrPrompt = new GameObject("Objective text",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            xrPrompt.transform.SetParent(rect,false);
            xrPrompt.rectTransform.sizeDelta = new Vector2(518,174);
            xrPrompt.font = MillChineseFont.Face;
            xrPrompt.fontSize = 19;
            xrPrompt.alignment = TextAnchor.UpperLeft;
            xrPrompt.color = new Color(.99f,.96f,.9f);
            xrPrompt.verticalOverflow = VerticalWrapMode.Overflow;
        }

        // The card floats in the world and only catches up when the player looks well away from it,
        // instead of being bolted to the face.
        private void PlaceXrCard()
        {
            var rect = xrCard.transform;
            Transform cameraTransform = view.transform;
            Vector3 flat = Vector3.ProjectOnPlane(cameraTransform.forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f)
                flat = Vector3.ProjectOnPlane(cameraTransform.up, Vector3.up);
            flat.Normalize();
            Vector3 desired = cameraTransform.position + flat*1.55f + Vector3.up*.28f - Vector3.Cross(Vector3.up,flat)*.22f;
            bool snap = rect.parent != cameraTransform.parent;
            if (snap)
                rect.SetParent(cameraTransform.parent, true);
            Vector3 toCard = Vector3.ProjectOnPlane(rect.position - cameraTransform.position, Vector3.up);
            bool lost = snap || toCard.sqrMagnitude < .25f || Vector3.Angle(toCard, flat) > 32f
                || Mathf.Abs(rect.position.y - desired.y) > .45f;
            float blend = lost ? (snap ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime*5f)) : 0f;
            if (blend > 0f)
                rect.position = Vector3.Lerp(rect.position, desired, blend);
            rect.rotation = Quaternion.LookRotation(rect.position - cameraTransform.position, Vector3.up);
        }

        private float Calibration => Mathf.PingPong(phaseTime * .70f, 1);
        private bool Adjustable => Current == Beat.FocusLens || Current == Beat.Photograph && onRoof;
        private static bool Aligned(float value) => value >= .435f && value <= .565f;
        private void Notice(string message, float seconds = 3f)
        {
            feedback = MillPlayerInput.Read().UsesHands
                ? message.Replace("Press E", "Pinch with your right hand").Replace("press E", "pinch with your right hand")
                    .Replace("Hold E", "Hold a right pinch").Replace("Press B", "Pinch with your right hand")
                : InputDeviceUsesController()
                ? message.Replace("Press E", "Press A").Replace("press E", "press A").Replace("Hold E", "Hold A") : message;
            feedbackUntil = Time.unscaledTime + seconds;
            feedbackAt = Time.unscaledTime;
            Cue?.Invoke("notice");
        }

        private static bool InputDeviceUsesController()
        {
            var input = MillPlayerInput.Read();
            return input.IsXr || input.HasController;
        }

        private void OnGUI()
        {
            var input = MillPlayerInput.Read();
            if (PlayingCutscene && !input.IsXr)
            {
                MillHud.Begin();
                try
                {
                    string skip = input.HasController ? "A  Skip" : "Esc  Skip    Click  Skip";
                    float w = 250;
                    var chip = new Rect(MillHud.Width - w - 24, MillHud.Height - 52, w, 34);
                    var before = GUI.color;
                    GUI.color = new Color(1, 1, 1, .75f);
                    GUI.Box(chip, GUIContent.none, MillHud.Card);
                    MillHud.Chips(chip.x + 14, chip.y + 5, skip, w - 20);
                    GUI.color = before;
                    if (!input.HasController)
                        DrawActionButton();
                }
                finally { MillHud.End(); }
                return;
            }
            if (worlds == null || worlds.Length == 0 || input.IsXr)
                return;
            MillHud.Begin();
            try
            {
                if (!Transitioning)
                    DrawHud(input);
                else if (!input.HasController)
                    DrawActionButton();
            }
            finally { MillHud.End(); }
        }

        // HUD motion state: the objective card slides in when the objective changes, a "new objective" banner
        // announces each step, and toasts rise and fade.
        private string hudTitle;
        private float hudTitleAt = -10f, bannerAt = -10f, feedbackAt = -10f;
        private Beat hudBeat = (Beat)(-1);
        private string bannerTitle, bannerEyebrow;

        private static string VerbFor(string action, string key)
        {
            foreach (var group in action.Split(new[] { "    " }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                int split = group.IndexOf("  ", System.StringComparison.Ordinal);
                if (split <= 0) continue;
                string k = group.Substring(0, split).Trim();
                if (k == key || k == "Hold " + key) return group.Substring(split).Trim();
            }
            return "Interact";
        }

        private void DrawHud(MillPlayerInput input)
        {
            float W = MillHud.Width, H = MillHud.Height, band = MillHud.CaptionTop, now = Time.unscaledTime;
            string confirm = input.IsXr || input.HasController ? "A" : "E";
            var (speaker, title, line, action) = Prompt(input);
            uiRects.Clear();
            if (!paused && Current != hudBeat)
            {
                if ((int)hudBeat >= 0 && Current != Beat.Alert)
                {
                    bannerAt = now;
                    bannerTitle = title;
                    bannerEyebrow = Current == Beat.Victory ? "THE CITY IS SAVED" : "NEW OBJECTIVE";
                }
                hudBeat = Current;
            }
            if (title != hudTitle) { hudTitle = title; hudTitleAt = now; }

            if (paused)
                MillHud.Accent(new Rect(0, 0, W, H), new Color(.01f, .02f, .025f, .62f));

            // ---- Objective card -------------------------------------------------------------------------------------
            float width = Mathf.Min(W - 48, paused ? 520 : 470), inner = width - 48;
            float titleH = MillHud.Title.CalcHeight(new GUIContent(title), inner);
            float lineH = MillHud.Body.CalcHeight(new GUIContent(line), inner);
            float cardH = 22 + 16 + 6 + titleH + 12 + 1 + 12 + lineH + 16 + 26 + 22;
            float enter = MillHud.Ease((now - hudTitleAt) / .45f);
            var card = paused ? new Rect((W - width) * .5f, H * .28f, width, cardH)
                : new Rect(24 - (1 - enter) * 28, 24, width, cardH);
            uiRects.Add(card);
            MillHud.Fade(paused ? 1 : .25f + .75f * enter);
            if (!paused && now - hudTitleAt < 1.2f)
                MillHud.Glow(new Vector2(card.x + 60, card.y + 50), 260, new Color(1f, .75f, .35f, .2f * (1 - (now - hudTitleAt) / 1.2f)));
            MillHud.Plate(card);
            float y = card.y + 22, x = card.x + 24;
            GUI.Label(new Rect(x, y, inner, 16), speaker.ToUpperInvariant(), MillHud.Speaker);
            if (!paused && World(Current) == 1 && Departures > 0)
            {
                var trip = $"TRIP {Mathf.Min(Departures, 3)} OF 3";
                float tw = MillHud.Eyebrow.CalcSize(new GUIContent(trip)).x;
                GUI.Label(new Rect(card.xMax - 24 - tw, y + 1, tw + 2, 16), trip, MillHud.Eyebrow);
            }
            y += 16 + 6;
            GUI.Label(new Rect(x - 1, y, inner, titleH), title, MillHud.Title); y += titleH + 12;
            MillHud.Divider(x, y, inner * .62f, false); y += 1 + 12;
            GUI.Label(new Rect(x, y, inner, lineH), line, MillHud.Body); y += lineH + 16;
            MillHud.Chips(x, y, action, inner);
            if (!paused)
            {
                // Campaign progress along the plate's lower edge.
                float progress = Mathf.Clamp01((int)Current / (float)(int)Beat.Victory);
                var track = new Rect(card.x + 18, card.yMax - 8, card.width - 36, 2);
                MillHud.Accent(track, new Color(1, 1, 1, .07f));
                MillHud.Accent(new Rect(track.x, track.y, track.width * progress, 2), new Color(MillHud.Brass.r, MillHud.Brass.g, MillHud.Brass.b, .8f));
                MillHud.Diamond(new Vector2(track.x + track.width * progress, track.y + 1), 8, MillHud.Gold);
            }
            MillHud.Fade(1);
            if (paused)
                return;

            if (reduced)
            {
                float rw = MillHud.ChipText.CalcSize(new GUIContent("Reduced motion")).x + 28;
                Tag(new Rect(W - rw - 24, 104, rw, 28), "Reduced motion");
            }

            // ---- New-objective banner --------------------------------------------------------------------------------
            float since = now - bannerAt;
            if (since < 3.2f && bannerTitle != null)
            {
                float a = Mathf.Min(MillHud.Ease(since / .35f), Mathf.Clamp01((3.2f - since) / .6f));
                MillHud.Fade(a);
                float cy = H * .2f - (1 - MillHud.Ease(since / .5f)) * 12;
                float tw = Mathf.Min(MillHud.Banner.CalcSize(new GUIContent(bannerTitle)).x, W - 160);
                float sc = MillHud.Scale;
                GUI.matrix = Matrix4x4.identity;
                MillHud.CaptionBackdrop(new Rect((W * .5f - tw * .5f - 150) * sc, (cy - 40) * sc, (tw + 300) * sc, 100 * sc));
                GUI.matrix = Matrix4x4.Scale(new Vector3(sc, sc, 1f));
                var eyebrowStyle = new GUIStyle(MillHud.Speaker) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
                MillHud.Shadowed(new Rect(0, cy - 26, W, 16), bannerEyebrow, eyebrowStyle);
                MillHud.Divider(W * .5f - tw * .5f - 90, cy - 18, 70, false);
                MillHud.Divider(W * .5f + tw * .5f + 20, cy - 18, 70, false);
                MillHud.Shadowed(new Rect(0, cy - 8, W, 40), bannerTitle, MillHud.Banner);
                MillHud.Diamond(new Vector2(W * .5f, cy + 42), 9, MillHud.Brass);
                MillHud.Fade(1);
            }

            // ---- First-person layer: marker, reticle, contextual prompt, hold ring ------------------------------------
            bool firstPerson = InInterior && !InteriorReturnReady;
            Vector2 centre = new(W * .5f, H * .5f);
            bool canUse = InInterior && CanInteract(walker.transform.position);
            if (InInterior && !UsesLamp(Current) && Target != null)
                DrawTarget(confirm, canUse);
            string promptKey = null, promptVerb = null;
            var nearby = NearbySpeaker();
            if (canUse && !UsesLamp(Current))
            {
                promptKey = HoldBeat ? "Hold " + confirm : confirm;
                promptVerb = VerbFor(action, confirm);
            }
            else if (nearby != null)
            {
                promptKey = confirm;
                promptVerb = "Talk to " + nearby.SpeakerName;
            }
            else if (InInterior && MillStreetLife.Nearest(walker.transform.position, 2.4f, out _) is MillStreetLife.Walker resident)
            {
                promptKey = confirm;
                promptVerb = "Talk to " + resident.displayName;
            }
            if (firstPerson)
            {
                bool live = promptKey != null;
                if (live)
                    MillHud.Ring(centre, 24, new Color(1f, .82f, .48f, .75f));
                MillHud.Dot(centre, 6, new Color(0, 0, 0, .55f));
                MillHud.Dot(centre, 3.6f, live ? MillHud.Gold : new Color(1, .97f, .9f, .85f));
            }
            if (HoldBeat && hold > .02f)
                DrawHold(centre);
            if (promptKey != null && (InInterior || World(Current) != 0))
                MillHud.Prompt(W * .5f, H * .5f + 34, promptKey, promptVerb);

            if (!input.HasController)
                DrawActionButton();
            // The orbit tip appears once, the first time looking around the model is useful (after the telegram).
            if (World(Current) == 0 && Current != Beat.Alert && !BridgeCloseup && !orbitHintDone)
            {
                if (orbitHintUntil <= 0)
                    orbitHintUntil = now + 10f;
                if (now > orbitHintUntil)
                    orbitHintDone = true;
                string tipText = input.HasController ? "Right stick  Look around the model" : "Drag  Look around the model    Scroll  Lean in";
                float tw = MillHud.ChipsWidth(tipText);
                var tip = new Rect(W - tw - 64, band - 74, tw + 40, 56);
                uiRects.Add(tip);
                MillHud.Fade(Mathf.Clamp01((orbitHintUntil - now) / .8f));
                MillHud.Plate(tip);
                GUI.Label(new Rect(tip.x + 20, tip.y + 8, 60, 16), "TIP", MillHud.Speaker);
                MillHud.Chips(tip.x + 20, tip.y + 24, tipText, tip.width - 30);
                MillHud.Fade(1);
            }
            // Controls card on the first walkable arrival of a run, until the player has moved a little.
            if (InInterior && !controlsDone && Departures == 1)
            {
                if (controlsUntil <= 0)
                {
                    controlsUntil = now + 14f;
                    controlsFrom = walker.transform.position;
                }
                if (now > controlsUntil || (walker.transform.position - controlsFrom).sqrMagnitude > 9f)
                    controlsDone = true;
                string keys = input.HasController ? "Left stick  Move    Right stick  Look    A  Interact"
                    : "W / A / S / D  Move    Mouse  Look    E  Interact    Esc  Pause";
                float kw = MillHud.ChipsWidth(keys);
                var help = new Rect(W * .5f - (kw + 48) * .5f, band - 104, kw + 48, 86);
                MillHud.Fade(Mathf.Min(MillHud.Ease((now - (controlsUntil - 14f)) / .5f), Mathf.Clamp01((controlsUntil - now) / .8f)));
                MillHud.Plate(help);
                GUI.Label(new Rect(help.x + 24, help.y + 12, 300, 16), "ON FOOT", MillHud.Speaker);
                MillHud.Chips(help.x + 24, help.y + 32, keys, help.width - 40);
                GUI.Label(new Rect(help.x + 24, help.y + 60, help.width - 40, 18), input.HasController
                    ? "Hold A at mechanical stations." : "Hold E at mechanical stations. Click the view to recapture the mouse.", MillHud.Small);
                MillHud.Fade(1);
            }
            if (Current == Beat.Asteroid && input.HasController)
            {
                var aim = new Vector2(gamepadAim.x * W, (1 - gamepadAim.y) * H);
                MillHud.Ring(aim, 26, new Color(1f, .82f, .48f, .85f));
                MillHud.Dot(aim, 4, Color.white);
            }
            if (Current == Beat.Calibrate && InInterior && CanInteract(walker.transform.position))
            {
                var gauge = new Rect(W * .5f - 180, band - 92, 360, 70);
                MillHud.Plate(gauge);
                GUI.Label(new Rect(gauge.x + 20, gauge.y + 12, 200, 16), "CALIBRATION", MillHud.Speaker);
                bool inBrass = Calibration >= .37f && Calibration <= .68f;
                GUI.Label(new Rect(gauge.xMax - 160, gauge.y + 10, 140, 18), inBrass ? $"<color=#ffd27a>Press {confirm} now</color>" : "Wait for the brass",
                    new GUIStyle(MillHud.Small) { alignment = TextAnchor.UpperRight });
                float gx = gauge.x + 20, gy = gauge.y + 42, gw = gauge.width - 40;
                MillHud.Accent(new Rect(gx, gy, gw, 6), new Color(.02f, .04f, .05f, .9f));
                MillHud.Accent(new Rect(gx + gw * .37f, gy, gw * .31f, 6), new Color(MillHud.Brass.r, MillHud.Brass.g, MillHud.Brass.b, inBrass ? 1f : .6f));
                var needle = new Vector2(gx + gw * Calibration, gy + 3);
                MillHud.Glow(needle, 30, new Color(1, .9f, .7f, .35f));
                MillHud.Diamond(needle, 14, Color.white);
            }
            if (Adjustable && CanInteract(walker.transform.position))
            {
                var dial = new Rect(W * .5f - 130, band - 214, 260, 190);
                MillHud.Plate(dial);
                float dx = dial.center.x, cy = dial.y + 76;
                GUI.Label(new Rect(dial.x + 20, dial.y + 14, 220, 16), Current == Beat.Photograph ? "PLATE COMPARATOR" : "SHORT-FOCUS LENS", MillHud.Speaker);
                bool aligned = Aligned(alignment);
                if (Current == Beat.Photograph)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        float offset = -60 + i * 28, height = -22 + i % 3 * 16;
                        MillHud.Dot(new Vector2(dx + offset, cy + height), 7, new Color(.98f, .8f, .46f));
                        MillHud.Dot(new Vector2(dx + offset + 80 * (alignment - .5f), cy + height), 6, new Color(.43f, .83f, 1, .85f));
                    }
                }
                else
                {
                    float aperture = 10 + Mathf.Abs(alignment - .5f) * 110;
                    MillHud.Glow(new Vector2(dx, cy), aperture * 2.2f, new Color(.64f, .91f, .89f, .35f));
                    MillHud.Dot(new Vector2(dx, cy), aperture, new Color(.75f, .97f, .94f, .9f));
                    MillHud.Ring(new Vector2(dx, cy), 24, new Color(1f, .8f, .45f, .8f));
                }
                float sx = dial.x + 30, sw = dial.width - 60, sy = dial.y + 134;
                MillHud.Accent(new Rect(sx, sy, sw, 5), new Color(.02f, .04f, .05f, .9f));
                MillHud.Accent(new Rect(sx + sw * .435f, sy, sw * .13f, 5), MillHud.Brass);
                MillHud.Diamond(new Vector2(sx + sw * alignment, sy + 2.5f), 14, aligned ? MillHud.Gold : Color.white);
                MillHud.Chips(dial.x + 22, dial.y + 152, input.HasController ? "D-pad  Adjust    A  Confirm" : "← / →  Adjust    E  Confirm", dial.width - 30);
            }

            // ---- Toast ------------------------------------------------------------------------------------------------
            if (now < feedbackUntil && !string.IsNullOrEmpty(feedback))
            {
                float age = now - feedbackAt;
                float a = Mathf.Min(MillHud.Ease(age / .25f), Mathf.Clamp01((feedbackUntil - now) / .45f));
                float fw = Mathf.Min(MillHud.Body.CalcSize(new GUIContent(feedback)).x + 60, Mathf.Min(W - 48, 640));
                float fh = MillHud.Body.CalcHeight(new GUIContent(feedback), fw - 60) + 26;
                float bottom = TableAction() != null ? ActionRect().y - 20 : band - 26;
                var note = new Rect(W * .5f - fw * .5f, bottom - fh + (1 - MillHud.Ease(age / .3f)) * 10, fw, fh);
                MillHud.Fade(a);
                MillHud.Plate(note);
                MillHud.Diamond(new Vector2(note.x + 22, note.y + 23), 10, MillHud.Brass);
                GUI.Label(new Rect(note.x + 38, note.y + 13, fw - 56, fh - 18), feedback, MillHud.Body);
                MillHud.Fade(1);
            }
        }

        private static void Tag(Rect rect, string text)
        {
            GUI.Box(rect, GUIContent.none, MillHud.ChipBox);
            GUI.Label(rect, text, MillHud.ChipText);
        }

        private (string speaker,string title,string line,string action) Prompt(MillPlayerInput input)
        {
            bool controller = input.IsXr || input.HasController;
            string confirm = controller ? "A" : "E";
            var (speaker,title,line,action) = MillOnboardingCopy.Objective((int)Current);
            if (Current == Beat.AlignBearing && !input.UsesHands)
                line = "用方向输入移动黄铜滑块，刻线变绿后按确认键。";
            if (input.UsesHands)
            {
                action = Current switch
                {
                    Beat.Alert => "右手捏住发亮的黄铜构件，向上提起后松手",
                    Beat.Enlarge => "左手捏住，再用右手捏一下，把自己放大",
                    Beat.Asteroid => "看向小行星，右手捏住，向侧边挥动后松开",
                    Beat.Victory => "右手捏合再玩一次",
                    Beat.InspectBridge when AtBridgeInspection => "右手捏合检查断桥",
                    Beat.AlignBearing => "右手靠近黄铜滑块，捏住横拉到绿色刻线再松手",
                    Beat.InsertKey => "看槽口的形状，右手拿起相配的键\n从正上方压入，灯变绿后松手",
                    Beat.RaiseFlag => "走到旗台。右手捏住黄铜横杆，沿导轨向上拉\n卡位灯变绿后松手",
                    Beat.RefitBridge => "右手捏住桥件，先卡进左端，再压下右端\n两侧都变绿后松手",
                    Beat.ServiceHatch when handsOn != null && handsOn.HasPartToGrab => "右手靠近楔块，捏住向外拔",
                    Beat.FocusLens when handsOn != null && handsOn.HasPartToGrab => "右手拿起镜片，装到灯前",
                    _ when InteriorReturnReady => "右手捏合回到桌面",
                    _ when UsesLamp(Current) => "右手捏合缩小入城",
                    _ when AdjustingStation => "左手捏住并横移来调整，右手捏合确认",
                    _ when HoldBeat => "看向落点或转向标记，左手捏合前往\n右手保持捏合操作",
                    _ => "看向落点或转向标记，左手捏合前往\n右手捏合互动"
                };
                return paused ? ("摘星", "已暂停", "城里等你回来。", "左手拇指和中指捏合继续")
                    : (speaker,title,line,action);
            }
            if (controller)
            {
                action = Current switch
                {
                    Beat.Alert => input.IsXr ? "指向黄铜构件，扣扳机拖离，再松手" : "右摇杆瞄准，按住 RT 拖离，再松手",
                    Beat.InsertKey => input.IsXr ? "右摇杆选键和移动 · A 拿起／松开"
                        : "方向键选键和移动 · A 拿起／松开",
                    Beat.RaiseFlag => input.IsXr ? "A 抓住横杆 · 右摇杆向上拉 · 绿灯后按 A 松手"
                        : "A 抓住横杆 · 方向键 ↑ 向上拉 · 绿灯后按 A 松手",
                    Beat.Asteroid => input.IsXr ? "Aim controller  ·  Trigger, sweep, release" : "Right stick aim  ·  Hold trigger, sweep, release",
                    Beat.Victory => input.IsXr ? "Y  Play again" : "View  Play again",
                    _ => action.Replace("WASD  ","Left stick  ").Replace("Mouse  Look",input.IsXr ? "Head  Look" : "Right stick  Look")
                        .Replace("E  ", "A  ").Replace("Q  ","B  ").Replace("← / →",input.IsXr ? "Right stick" : "D-pad")
                };
                if (Current == Beat.Enlarge && input.IsXr)
                    action = "Aim right controller at left wrist  ·  B";
            }
            if (paused)
            {
                bool armed = Time.unscaledTime < restartArmedUntil;
                string restart = input.IsXr ? "Y" : input.HasController ? "View" : "R";
                string toggle = input.IsXr ? "X" : input.HasController ? "LB" : "M";
                string resume = input.IsXr ? "Right stick click" : input.HasController ? "Menu" : "Esc";
                return ("STARQUEST", armed ? "Restart the campaign?" : "Paused",
                    armed ? $"Press {restart} again to restart at the workbench. Progress on this run is lost."
                        : $"The city can wait. Reduced motion is {(reduced ? "on" : "off")} ({toggle} to change).",
                    armed ? $"{resume}  Keep playing" : $"{resume}  Resume  ·  {restart}  Restart");
            }
            if (Current == Beat.ServiceHatch)
                action = drive.Phase == MillDrivePhase.WedgeRemoved ? confirm+"  Close the service hatch"
                    : input.IsXr ? "Aim at wedge  ?  Hold trigger  ?  Pull out and release"
                    : input.HasController ? "Right stick aim  ?  Hold RT  ?  Pull out and release"
                    : "Hold left mouse on wedge  ?  Drag out and release";
            if (Current == Beat.RefitBridge)
                action = input.IsXr ? "Aim  ·  Hold trigger  ·  Release"
                    : input.HasController ? "Right stick aim  ·  Hold RT  ·  Release" : action;
            if (Current == Beat.Photograph && !onRoof)
                return ("THE CLOCKMAKER","Take the roof hoist","The photographer is comparing plates above the clock tower.",
                    (controller ? "Left stick" : "WASD")+"  Reach the hoist    Hold "+confirm+"  Go up");
            if (HoldBeat)
                action = action.Replace(confirm+"  ", "Hold "+confirm+"  ");
            if (Current == Beat.Victory && life != null && life.Total > 0)
                line += $"  You found {life.Found} of {life.Total} star shards.";
            return (speaker,title,line,action);
        }

        private bool OverUi(Vector2 pointer)
        {
            var point = MillHud.Pointer(pointer);
            foreach (var rect in uiRects)
                if (rect.Contains(point))
                    return true;
            return false;
        }

        // Layout shared by drawing and by pointer handling (HUD units).
        internal Rect ActionRect()
        {
            float y = Current == Beat.FocusLens ? MillHud.CaptionTop - 270 : MillHud.CaptionTop - 72;
            return new Rect(MillHud.Width * .5f - 190, y, 380, 58);
        }

        private Rect LensRect(int side) => new(MillHud.Width * .5f + (side < 0 ? -186 : 126), MillHud.CaptionTop - 154, 60, 44);

        // Clicks come from the Input System mouse (the player has no legacy input, so IMGUI buttons never fire).
        // A click acts on release inside the button it started on, once.
        private int pointerOn;
        private Beat pointerBeat;

        private bool HandlePointer(MillPlayerInput input)
        {
            Vector2? down = pointerDown;
            Vector2? up = pointerUp;
            pointerDown = pointerUp = null;
            var mouse = Mouse.current;
            var action = TableAction();
            if (mouse == null || input.IsXr || input.HasController || action == null)
            {
                pointerOn = 0;
                return false;
            }
            Vector2 p = MillHud.Pointer(mouse.position.ReadValue());
            Rect actionRect = ActionRect();
            bool overAction = actionRect.Contains(p);
            if (down.HasValue)
            {
                Vector2 press = MillHud.Pointer(down.Value);
                overAction = actionRect.Contains(press);
                pointerBeat = Current;
                pointerOn = overAction ? 1
                    : Current == Beat.FocusLens && LensRect(-1).Contains(press) ? 2
                    : Current == Beat.FocusLens && LensRect(1).Contains(press) ? 3 : 0;
            }
            if (pointerBeat != Current)
                pointerOn = 0;
            if (mouse.leftButton.isPressed)
            {
                if (pointerOn == 2 && LensRect(-1).Contains(p)) alignment = Mathf.Clamp01(alignment - Time.unscaledDeltaTime * .23f);
                if (pointerOn == 3 && LensRect(1).Contains(p)) alignment = Mathf.Clamp01(alignment + Time.unscaledDeltaTime * .23f);
            }
            if (up.HasValue)
            {
                if (pointerOn == 1 && actionRect.Contains(MillHud.Pointer(up.Value)))
                    action.Value.act();
                pointerOn = 0;
            }
            return overAction;
        }

        private (string label, string key, System.Action act)? TableAction()
        {
            if (Current == Beat.Victory)
                return ("Play again", "R", () => HandleRestart());
            if (paused)
                return null;
            if (InteriorReturnReady)
                return ("Return to the table", "Q", () => pendingLamp = Current);
            if (UsesLamp(Current) && World(Current) == 0)
                return Current == Beat.Enlarge ? ("Enlarge yourself", "Q", () => pendingLamp = Current)
                    : ("Shrink into the city", "Q", () => pendingLamp = Current);
            if (Transitioning)
                return null;
            if (World(Current) != 0)
                return null;
            return Current switch
            {
                Beat.ServiceHatch when drive.Phase == MillDrivePhase.WedgeRemoved => ("Close the service hatch",
                    "Hold E", () => Interact(walker.transform.position, Calibration)),
                Beat.FocusLens => ("Fit the lens", "E", () => Interact(walker.transform.position, alignment)),
                _ => null
            };
        }

        private void DrawActionButton()
        {
            var action = TableAction();
            if (action == null)
                return;
            var (label, key, _) = action.Value;
            var mouse = Mouse.current;
            Vector2 p = mouse != null ? MillHud.Pointer(mouse.position.ReadValue()) : Vector2.one * -1;
            var rect = ActionRect();
            uiRects.Add(new Rect(rect.x - 6, rect.y - 6, rect.width + 12, rect.height + 12));
            bool over = rect.Contains(p);
            MillHud.Button(rect, label, key, over, over && pointerOn == 1);
            if (Current == Beat.FocusLens)
                for (int side = -1; side <= 1; side += 2)
                {
                    var arrow = LensRect(side);
                    uiRects.Add(arrow);
                    bool hot = arrow.Contains(p);
                    MillHud.Button(arrow, side < 0 ? "◀" : "▶", "", hot, hot && pointerOn == (side < 0 ? 2 : 3));
                }
        }

        private void DrawHold(Vector2 centre)
        {
            MillHud.Arc(centre, 22, hold, 5, MillHud.Gold, new Color(.05f, .09f, .1f, .7f));
        }

        // The station marker: a brass diamond with a slow glow, its distance under it; when it is off screen, a
        // chevron on an inset ellipse points the way.
        private void DrawTarget(string confirm, bool inReach)
        {
            var guidance = GuidanceTarget;
            if (guidance == null)
                return;
            Vector3 world = guidance.position + Vector3.up * .9f;
            Vector3 point = view.WorldToScreenPoint(world);
            var feet = walker.transform.position;
            float metres = (guidance.position - feet).magnitude;
            float s = MillHud.Scale, W = MillHud.Width, H = MillHud.Height;
            Vector2 at = new(point.x / s, (Screen.height - point.y) / s);
            bool onScreen = point.z > .1f && at.x > 40 && at.x < W - 40 && at.y > 40 && at.y < MillHud.CaptionTop - 20;
            float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 3f);
            var label = new GUIStyle(MillHud.ChipText);
            if (inReach)
                return;                                       // the centre prompt takes over
            if (onScreen)
            {
                MillHud.Glow(at, 54 + pulse * 10, new Color(1f, .74f, .3f, .22f + .12f * pulse));
                MillHud.Diamond(at, 20, new Color(0, 0, 0, .5f));
                MillHud.Diamond(at, 16, MillHud.Gold);
                string text = guidance != Target ? $"East stairs  ·  {metres:0} m" : $"{metres:0} m";
                MillHud.Shadowed(new Rect(at.x - 100, at.y + 12, 200, 20), text, label);
                return;
            }
            Vector2 centre = new(W * .5f, H * .5f);
            Vector2 dir = at - centre;
            if (point.z <= .1f) dir = -dir;
            if (dir.sqrMagnitude < 1e-3f) dir = Vector2.down;
            dir.Normalize();
            Vector2 radii = new(W * .5f - 70, (MillHud.CaptionTop - 40) * .5f - 40);
            Vector2 edge = centre + new Vector2(dir.x * radii.x, dir.y * radii.y);
            float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            MillHud.Glow(edge, 56, new Color(1f, .74f, .3f, .2f + .1f * pulse));
            MillHud.Chevron(edge + dir * 4 * pulse, 30, angle, MillHud.Gold);
            MillHud.Shadowed(new Rect(edge.x - 60, edge.y + 16, 120, 18), $"{metres:0} m", label);
        }

        private static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
