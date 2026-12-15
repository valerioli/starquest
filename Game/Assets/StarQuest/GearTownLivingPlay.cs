using UnityEngine;
using UnityEngine.InputSystem;

namespace StarQuest
{
    public sealed partial class GearTownCampaign
    {
        [SerializeField] GearTownLife livingTown;

        bool valveHeld, surveyOpen, surveyBridge, surveyStall, followLuz;
        Vector3 valveStart, valveDragAxis, surveyEye, surveyCity, surveySlide, approachEye;
        float valveTravel, valveDepth, steamRestoredAt = -999f, surveyAngle, surveyZoom;
        Quaternion surveyEyeRotation, surveyCityRotation, approachRotation;
        bool surveyShell, surveyLamp, surveyCradle;
        float surveyFov, surveyNear, approachFov, approachTime;
        Vector2 desktopLean;
        Transform surveyPanel;
        Transform surveyHighlight;
        bool surveyMenuArmed;
        PauseAim surveyAim;
        TextMesh[] surveyKeys;
        readonly GameObject[] surveyPlates = new GameObject[5];
        TextMesh kitchenCaption;
        Transform kitchenCaptionGlass;

        bool CanSurvey => livingTown != null && Place(current) == 0 && fadeStart < 0 && !cinema.Active && !paused &&
            !lampHeld && held == null;
        bool StallNearby => livingTown != null && Place(current) == 1;
        string BridgeReport => repaired
            ? livingTown.Crossed == 0 ? "桥已接通 · 居民正在过桥" : $"桥已接通 · {livingTown.Crossed} 位居民已过桥"
            : livingTown.Waiting == 0 ? "检修桥断开 · 居民正赶来" : $"检修桥断开 · {livingTown.Waiting} 位居民在等";
        string SurveyReport => !surveyStall ? BridgeReport : livingTown.SteamOpen
            ? "汤铺有蒸汽了 · 吴师傅正在盛汤" : "从窗洞看汤铺 · 黄铜杆能接通蒸汽";

        public void ConfigureLivingTown(GearTownLife town) => livingTown = town;

        void ResetLivingTown()
        {
            CloseTownSurvey();
            steamRestoredAt = -999f;
            followLuz = false;
            livingTown?.ResetTown();
        }

        void AdvanceTownLife(float dt)
        {
            if (livingTown == null || Place(current) == 5 && !townEnding) return;
            livingTown.Advance(dt, (StallNearby || surveyOpen && surveyStall) && fadeStart < 0,
                PromptSpeaking || ResidentSpeechActive());
            PresentKitchenCaption();
        }

        bool ResidentSpeechActive()
        {
            foreach (var pair in conversations)
                if (pair.Speaking) return true;
            return false;
        }

        void PresentKitchenCaption()
        {
            bool visible = captionsEnabled && fadeStart < 0 && !cinema.Active &&
                (StallNearby || surveyOpen && surveyStall) && livingTown.Speaking && !string.IsNullOrEmpty(livingTown.Caption);
            if (!visible)
            {
                if (kitchenCaption != null) kitchenCaption.gameObject.SetActive(false);
                return;
            }
            if (kitchenCaption == null)
            {
                kitchenCaption = new GameObject("Wu · spatial Mandarin subtitles").AddComponent<TextMesh>();
                kitchenCaption.transform.SetParent(transform,false);
                kitchenCaption.font = MillChineseFont.Face;
                if (kitchenCaption.font != null) kitchenCaption.GetComponent<Renderer>().sharedMaterial = kitchenCaption.font.material;
                kitchenCaption.fontSize=54;
                kitchenCaption.characterSize=.006f;
                kitchenCaption.anchor=TextAnchor.MiddleCenter;
                kitchenCaption.alignment=TextAlignment.Center;
                kitchenCaption.color=new Color(.98f,.87f,.65f);
                kitchenCaptionGlass=MakeLabelGlass(kitchenCaption);
            }
            Transform cook = livingTown.CookStand;
            float scale = city.localScale.x;
            Vector3 point = cook.position + Vector3.up*(1.87f*scale);
            point += (view.transform.position-point).normalized*(.22f*scale);
            kitchenCaption.transform.SetPositionAndRotation(point,
                Quaternion.LookRotation(point-view.transform.position,Vector3.up));
            string label = WrapWorldText(livingTown.Caption);
            if (kitchenCaption.text != label) kitchenCaption.text=label;
            kitchenCaption.gameObject.SetActive(true);
            SizeWorldText(kitchenCaption,kitchenCaptionGlass,1.25f,1f);
        }

        bool HandleStall(ActionFrame frame, bool giant = false)
        {
            if ((!giant && !StallNearby) || livingTown.SteamOpen || held != null || lampHeld) return false;
            Transform grip = giant ? livingTown.GiantGrip : livingTown.ValveGrip;
            float travelNeeded = giant ? .024f : .078f;
            bool near = !valveHeld && NearGrab(frame, grip, giant ? .016f : .047f) &&
                livingTown.VisibleThroughShop(view.transform.position,grip.position);
            if (!valveHeld && !near)
            {
                if (giant) HideGuides();
                return false;
            }

            if (!valveHeld && gripArmed && frame.Press)
            {
                valveHeld = true;
                valveTravel = 0;
                valveDepth = Vector3.Dot(grip.position - frame.Cursor.origin, view.transform.forward);
                valveStart = frame.Desktop ? DesktopGrip(frame.Cursor, valveDepth) : frame.Right;
                var axis = livingTown.ValveAxis;
                valveDragAxis = frame.Desktop ? Vector3.ProjectOnPlane(axis, view.transform.forward).normalized : axis;
                HideGuides();
            }
            if (!valveHeld)
            {
                GraspCue(grip.position, true);
                if (giant)
                {
                    graspMarker.localScale = Vector3.one * .004f;
                    graspMarker.position = grip.position + (view.transform.position-grip.position).normalized*.0015f;
                }
                ShowPartTag(grip.position + Vector3.up * (giant ? .016f : .058f), "握住黄铜汽门");
                return true;
            }

            Vector3 hand = frame.Desktop ? DesktopGrip(frame.Cursor, valveDepth) : frame.Right;
            if ((!frame.Held && !frame.Release) || (!frame.Desktop && Vector3.Distance(hand, grip.position) > (giant ? .048f : .16f)))
            {
                CancelStall();
                return true;
            }
            valveTravel = Mathf.Clamp01(Vector3.Dot(hand - valveStart, valveDragAxis) / travelNeeded);
            livingTown.SetValve(valveTravel);
            bool opened = valveTravel >= .92f;
            ShowPartTag(grip.position + Vector3.up * (giant ? .014f : .064f), opened ? "松手送汽" : "顺着杆扳开汽门");
            if (!frame.Release) return true;
            valveHeld = false;
            HideGuides();
            if (opened)
            {
                livingTown.OpenSteam();
                SoundAt(grip.position, latchClick, .56f);
                steamRestoredAt = Time.unscaledTime;
            }
            else livingTown.SetValve(0f);
            return true;
        }

        void CancelStall()
        {
            if (!valveHeld) return;
            valveHeld = false;
            livingTown.SetValve(0f);
            HideGuides();
        }

        string LivingHint()
        {
            if (livingTown == null) return null;
            if (surveyOpen || current is Beat.FitBridge or Beat.EnterB) return BridgeReport;
            if (StallNearby && !livingTown.SteamOpen) return "左前方的吴师傅 · 可以帮他扳开汽门";
            if (StallNearby && Time.unscaledTime - steamRestoredAt < 4f) return "蒸汽通了 · 吴师傅开始给居民盛汤";
            return null;
        }

        bool HandleTownSurvey(ActionFrame frame, float dt)
        {
            if (livingTown == null) return false;
            if (frame.Recenter || Place(current) != 0 || fadeStart >= 0 || paused)
            {
                CloseTownSurvey();
                if (surveyPanel != null) surveyPanel.gameObject.SetActive(false);
                return false;
            }
            if (desktop)
            {
                if (!surveyOpen) return false;
                var mouse = Mouse.current;
                if (!valveHeld)
                {
                    if (mouse?.rightButton.isPressed == true) surveyAngle += mouse.delta.ReadValue().x * .34f;
                    surveyZoom = Mathf.Clamp01(surveyZoom + (mouse?.scroll.ReadValue().y ?? 0f) / 480f);
                    if (mouse?.middleButton.isPressed == true)
                    {
                        Vector2 move = mouse.delta.ReadValue();
                        float sensitivity = surveyStall ? .00010f : .00053f;
                        Vector3 slide = Horizontal(view.transform.right)*move.x + Vector3.up*move.y*.65f;
                        surveySlide = Vector3.ClampMagnitude(surveySlide + sensitivity*slide, surveyStall ? .031f : .14f);
                    }
                }
                SetDesktopSurveyView(dt);
                return true;
            }

            if (!surveyOpen && !CanSurvey)
            {
                if (surveyPanel != null) surveyPanel.gameObject.SetActive(false);
                surveyMenuArmed = false;
                return false;
            }
            PlaceSurveyKeys();
            if (surveyOpen && !valveHeld) SetHeadsetSurveyView(dt);
            return HandleSurveyMenu(frame);
        }

        bool HandleSurveyMenu(ActionFrame frame)
        {
            int row = frame.PausePointer == PauseAim.None ? 0 :
                MenuRowAt(surveyPanel, frame.Cursor, 0, surveyOpen ? surveyKeys.Length : 1, .073f);
            surveyHighlight.gameObject.SetActive(row != 0);
            if (row != 0) surveyHighlight.localPosition = surveyKeys[row-1].transform.localPosition + Vector3.forward*.002f;
            if (frame.PausePointer != surveyAim || !frame.MenuRightTracked) surveyMenuArmed = false;
            surveyAim = frame.PausePointer;
            if (frame.MenuRightTracked && !frame.MenuRightPressed && !frame.MenuRightHeld) surveyMenuArmed = true;
            if (!frame.MenuRightPressed || !surveyMenuArmed || row == 0) return surveyOpen;
            surveyMenuArmed = gripArmed = false;
            if (!surveyOpen)
            {
                OpenTownSurvey();
                if (frame.PausePointer == PauseAim.Head) RequestPauseEyePermission();
            }
            else if (row == 5) CloseTownSurvey();
            else if (row == 4) SwitchSurvey(false, false);
            else if (row == 3) SwitchSurvey(!surveyBridge && !surveyStall, surveyBridge);
            else surveyAngle += row == 1 ? -32f : 32f;
            PlaceSurveyKeys();
            surveyHighlight.gameObject.SetActive(false);
            return true;
        }

        void OpenTownSurvey()
        {
            if (!CanSurvey || surveyOpen) return;
            Cancel();
            surveyOpen = true;
            surveyBridge = surveyStall = false;
            surveyAngle = surveyZoom = 0f;
            surveyEye = view.transform.position;
            surveyEyeRotation = view.transform.rotation;
            surveyCity = city.position;
            surveyCityRotation = city.rotation;
            surveyFov = view.fieldOfView;
            surveyNear = view.nearClipPlane;
            if (desktop) view.nearClipPlane = .007f;
            surveySlide = Vector3.zero;
            StartSurveyApproach();
            surveyShell = tabletopRoom != null && tabletopRoom.gameObject.activeSelf;
            surveyLamp = lamp.gameObject.activeSelf;
            surveyCradle = bridgeCradle != null && bridgeCradle.gameObject.activeSelf;
            if (stationPlates != null)
                foreach (var plate in stationPlates) plate.transform.parent.gameObject.SetActive(false);
            if (desktop && tabletopRoom != null) tabletopRoom.gameObject.SetActive(false);
            lamp.gameObject.SetActive(false);
            if (bridgeCradle != null) bridgeCradle.gameObject.SetActive(false);
            if (!repaired) bridge.gameObject.SetActive(false);
        }

        void CloseTownSurvey()
        {
            if (!surveyOpen) return;
            surveyOpen = false;
            CancelStall();
            if (desktop) view.transform.SetPositionAndRotation(surveyEye, surveyEyeRotation);
            city.SetPositionAndRotation(surveyCity, surveyCityRotation);
            view.fieldOfView = surveyFov;
            view.nearClipPlane = surveyNear;
            if (tabletopRoom != null) tabletopRoom.gameObject.SetActive(surveyShell);
            if (bridgeCradle != null) bridgeCradle.gameObject.SetActive(surveyCradle);
            bridge.gameObject.SetActive(repaired || surveyCradle);
            lamp.gameObject.SetActive(surveyLamp);
            graspMarker.localScale = Vector3.one * .024f;
            if (stationPlates != null)
                foreach (var plate in stationPlates) plate.transform.parent.gameObject.SetActive(true);
            if (kitchenCaption != null) kitchenCaption.gameObject.SetActive(false);
            gripArmed = false;
        }

        void SetDesktopSurveyView(float dt)
        {
            Vector3 bridgeTarget = livingTown.BridgeCenter.position + Vector3.up * .012f;
            bool follow = surveyBridge && followLuz;
            if (follow) bridgeTarget=livingTown.BridgeResident.position+Vector3.up*.009f;
            Vector3 townTarget = table.position + Vector3.up * .105f;
            Vector3 towardSeat = Horizontal(stops[0].position - bridgeTarget);
            Transform kitchen = livingTown.StallCenter;
            if (surveyStall) towardSeat = (kitchen.forward - kitchen.right*.56f).normalized;
            if (follow)
            {
                Vector3 bridgeSide = Horizontal(bridgeSockets[1].position-bridgeSockets[0].position);
                towardSeat = (Horizontal(stops[0].position-livingTown.BridgeCenter.position) - bridgeSide*.48f).normalized;
            }
            Vector3 fromTarget = Quaternion.AngleAxis(surveyAngle - (follow ? 0f : surveyBridge ? 12f : surveyStall ? 0f : 23f), Vector3.up) * towardSeat;
            Vector3 target = (surveyStall ? kitchen.position : surveyBridge ? bridgeTarget : townTarget) + surveySlide;
            float radius = surveyStall ? Mathf.Lerp(.064f,.039f,surveyZoom) : follow ? Mathf.Lerp(.064f,.034f,surveyZoom)
                : surveyBridge ? Mathf.Lerp(.169f,.102f,surveyZoom) : Mathf.Lerp(1.11f,.60f,surveyZoom);
            float lift = surveyStall ? Mathf.Lerp(.019f,.011f,surveyZoom) : follow ? Mathf.Lerp(.027f,.016f,surveyZoom)
                : surveyBridge ? Mathf.Lerp(.156f,.103f,surveyZoom) : Mathf.Lerp(.72f,.49f,surveyZoom);
            Vector3 eye = target + fromTarget * radius + Vector3.up * lift;
            Quaternion orientation = Quaternion.LookRotation(target-eye);
            float fov = surveyStall || follow ? 46f : surveyBridge ? 50f : 59f;
            if (!reducedMotion && approachTime < 1.18f)
            {
                approachTime += dt;
                float progress = Mathf.SmoothStep(0f,1f,Mathf.Clamp01(approachTime/1.18f));
                Vector3 arc = Vector3.up * (.045f*Mathf.Sin(Mathf.PI*progress));
                view.transform.SetPositionAndRotation(Vector3.Lerp(approachEye,eye,progress)+arc,
                    Quaternion.Slerp(approachRotation,orientation,progress));
                view.fieldOfView = Mathf.Lerp(approachFov,fov,progress);
                return;
            }
            float ease = reducedMotion ? 1f : 1f - Mathf.Exp(-14f * dt);
            view.transform.position = Vector3.Lerp(view.transform.position, eye, ease);
            view.transform.rotation = Quaternion.Slerp(view.transform.rotation,orientation,ease);
            view.fieldOfView = Mathf.Lerp(view.fieldOfView,fov,ease);
        }

        void StartSurveyApproach()
        {
            approachEye=view.transform.position;
            approachRotation=view.transform.rotation;
            approachFov=view.fieldOfView;
            approachTime=0;
        }

        void HandleSeatedLean(Mouse mouse)
        {
            if (Place(current) is < 1 or > 4) return;
            if (mouse.middleButton.isPressed && held == null && !lampHeld && !valveHeld)
            {
                desktopLean += mouse.delta.ReadValue()*.0013f;
                desktopLean.x = Mathf.Clamp(desktopLean.x,-.22f,.22f);
                desktopLean.y = Mathf.Clamp(desktopLean.y,-.12f,.12f);
            }
            else if (held == null && !lampHeld && !valveHeld)
                desktopLean = Vector2.MoveTowards(desktopLean,Vector2.zero,.55f*Time.unscaledDeltaTime);
            view.transform.position = seatedEye + Horizontal(view.transform.right)*desktopLean.x + Vector3.up*desktopLean.y;
        }

        void SetHeadsetSurveyView(float dt)
        {
            Vector3 pivot = table.position + Vector3.up * .032f;
            Quaternion turn = Quaternion.AngleAxis(surveyAngle, Vector3.up);
            // Keep head tracking and the real 1:100 scale. Only slide or rotate the physical model on the table.
            Vector3 target = pivot + turn * (surveyCity - pivot)
                - seatedForward * (surveyBridge || surveyStall ? .155f : 0f);
            Quaternion orientation = turn * surveyCityRotation;
            if (surveyStall)
            {
                Vector3 kitchen = city.InverseTransformPoint(livingTown.StallCenter.position) * city.localScale.x;
                target += Vector3.ProjectOnPlane(Anchor(0,-.38f,.43f)-(target + orientation*kitchen),Vector3.up);
            }
            float ease = reducedMotion ? 1f : 1f - Mathf.Exp(-10f*dt);
            city.SetPositionAndRotation(Vector3.Lerp(city.position,target,ease),Quaternion.Slerp(city.rotation,orientation,ease));
        }

        void PlaceSurveyKeys(bool film = false)
        {
            if (surveyPanel == null) CreateSurveyKeys();
            surveyPanel.gameObject.SetActive(true);
            if (film && filmSkipSymbol == null)
            {
                var icon = SkipIcon();
                filmSkipSymbol = new GameObject("Film skip").AddComponent<SpriteRenderer>();
                filmSkipSymbol.transform.SetParent(surveyPanel,false);
                filmSkipSymbol.transform.localPosition = Vector3.back * .001f;
                filmSkipSymbol.sprite = Sprite.Create(icon, new Rect(0,0,icon.width,icon.height), new Vector2(.5f,.5f), 1700, 0, SpriteMeshType.FullRect);
            }
            if (filmSkipSymbol != null) filmSkipSymbol.gameObject.SetActive(film);
            Vector3 direction = Quaternion.AngleAxis(-52f, Vector3.up) * seatedForward;
            surveyPanel.SetPositionAndRotation(seatedEye + direction*.63f - Vector3.up*.035f,
                Quaternion.LookRotation(direction,Vector3.up));
            for (int i = 0; i < surveyKeys.Length; i++)
            {
                var key = surveyKeys[i];
                key.gameObject.SetActive(!film && surveyOpen || i == 0);
                surveyPlates[i].SetActive(key.gameObject.activeSelf);
                if (!key.gameObject.activeSelf) continue;
                string label = film ? "" : !surveyOpen ? "视角菜单" : i switch { 0 => "左转", 1 => "右转", 2 => surveyBridge ? "汤铺" : surveyStall ? "全镇" : "断桥", 3 => "视角归正", _ => "返回" };
                if (key.text == label) continue;
                key.text = label;
                key.transform.localPosition = Vector3.down * (i*.041f);
                var ink = key.GetComponent<Renderer>().localBounds;
                if (ink.size.y > .0001f) key.transform.localScale = Vector3.one * (.015f / ink.size.y);
            }
        }

        void CreateSurveyKeys()
        {
            surveyPanel = new GameObject("Town survey · seated side controls").transform;
            surveyPanel.SetParent(transform,false);
            surveyHighlight = CreateMenuHighlight(surveyPanel, .146f);
            surveyKeys = new TextMesh[surveyPlates.Length];
            for (int i = 0; i < surveyKeys.Length; i++)
            {
                var key = new GameObject("Survey control").AddComponent<TextMesh>();
                key.transform.SetParent(surveyPanel,false);
                key.font = MillChineseFont.Face;
                if (key.font != null) key.GetComponent<Renderer>().sharedMaterial = key.font.material;
                key.fontSize = 56;
                key.anchor = TextAnchor.MiddleCenter;
                key.color = new Color(.95f,.83f,.61f);
                var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                plate.transform.SetParent(surveyPanel, false);
                plate.transform.localPosition = Vector3.down*(i*.041f) + Vector3.forward*.006f;
                plate.transform.localScale = new Vector3(.153f,.038f,.002f);
                plate.GetComponent<Renderer>().sharedMaterial = markerMaterial;
                Tint(plate.GetComponent<Renderer>(), new Color(.045f,.075f,.085f));
                Destroy(plate.GetComponent<Collider>());
                surveyPlates[i] = plate;
                surveyKeys[i] = key;
            }
        }

        bool LivingTownGui()
        {
            if (!CanSurvey) return false;
            if (!surveyOpen)
            {
                if (GUI.Button(new Rect(Screen.width-315,22,128,38),"巡看小镇",ClockworkButton())) OpenTownSurvey();
                return false;
            }
            if (GUI.Button(new Rect(Screen.width-161,22,137,38),"返回工位",ClockworkButton())) CloseTownSurvey();
            if (GUI.Button(new Rect(Screen.width-305,22,132,38),surveyBridge ? "看全镇" : "近看断桥",ClockworkButton()))
                SwitchSurvey(!surveyBridge,false);
            if (GUI.Button(new Rect(Screen.width-451,22,132,38),surveyStall ? "看全镇" : "窥看汤铺",ClockworkButton()))
                SwitchSurvey(false,!surveyStall);
            if (surveyBridge && GUI.Button(new Rect(Screen.width-583,22,120,38),followLuz ? "返回桥景" : "跟看露兹",ClockworkButton()))
                FocusBridgeResident(!followLuz);
            var box = new Rect(24,22,380,82);
            GUI.Box(box,GUIContent.none);
            GUI.Label(box,SurveyReport + "\n右键环顾  ·  中键侧移  ·  滚轮远近",gui);
            return true;
        }

        void SwitchSurvey(bool bridgeView, bool kitchen)
        {
            CancelStall();
            HideGuides();
            surveyBridge = bridgeView;
            surveyStall = kitchen;
            surveyZoom = 0f;
            surveyAngle = 0f;
            surveySlide = Vector3.zero;
            StartSurveyApproach();
        }

        void FocusBridgeResident(bool follow)
        {
            followLuz=follow;
            surveySlide=Vector3.zero;
            StartSurveyApproach();
        }
    }
}
