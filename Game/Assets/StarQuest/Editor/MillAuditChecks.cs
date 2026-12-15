using System;
using System.Linq;
using System.Reflection;
using StarQuest;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Read-only scene regression checks: changes stay in memory and are never saved.
public static class MillAuditChecks
{
    const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    static object Get(object obj, string name) => obj.GetType().GetField(name, Private).GetValue(obj);
    static void Set(object obj, string name, object value) => obj.GetType().GetField(name, Private).SetValue(obj, value);
    static object Call(object obj, string name, params object[] args) => obj.GetType().GetMethod(name, Private).Invoke(obj, args);
    static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/StarQuest/GeneratedInterior/MillInterior.unity");
        var story = Object.FindFirstObjectByType<MillInteriorStory>(FindObjectsInactive.Include);
        var hands = Object.FindFirstObjectByType<MillHandsOn>(FindObjectsInactive.Include);
        Call(story, "RememberStage");
        AttachBridgeLook(story);
        int captures = Array.IndexOf(Environment.GetCommandLineArgs(), "-starquestAuditCaptures");
        string folder = captures < 0 ? null : Environment.GetCommandLineArgs()[captures + 1];
        typeof(MillInteriorScene).GetMethod("VerifyCampaign", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { story, Get(story, "view"), folder });
        hands.VerifyBridgeFit();
        VerifyHover(story, hands);
        VerifyPointing();
        Debug.Log("STARQUEST AUDIT PASS: campaign, physical opening pickup, bearing slide, positioning key, service flag, wedge pull and reset, pause/transition hover, NPC target cone and 30-degree shoulder cap. No hardware evidence.");
    }

    public static void VerifyBearing(MillInteriorStory story)
    {
        Check(story.Current == MillInteriorStory.Beat.AlignBearing, "Bearing test starts at wrong beat.");
        Check(!story.Interact(story.Target.position, .5f), "Generic confirmation bypassed bearing slide.");
        Check(!(bool)story.GetType().GetProperty("HoldBeat", Private).GetValue(story), "Bearing still uses timer.");
        var hands = Object.FindFirstObjectByType<MillHandsOn>(FindObjectsInactive.Include);
        var slide = Get(hands, "bearing");
        const BindingFlags methods = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        object Invoke(string method, params object[] args) => slide.GetType().GetMethod(method, methods).Invoke(slide, args);
        void Attempt(float travel, bool valid, bool expected)
        {
            Invoke("Cancel");
            Invoke("Begin", 0f);
            Invoke("Move", travel);
            Check((bool)Invoke("Release", valid) == expected, "Bearing release gate incorrect.");
        }
        Invoke("Ensure", story.Target);
        var rail = (Transform)Get(slide, "rail");
        float nearest = float.MaxValue;
        string nearestName = "";
        foreach (var marker in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (marker.name is "SQ_Path_RepairWest" or "SQ_Probe_Inspection")
            {
                float distance = Vector2.Distance(new Vector2(marker.position.x, marker.position.z),
                    new Vector2(rail.position.x, rail.position.z));
                if (distance < nearest) { nearest = distance; nearestName = marker.name; }
            }
        Check(nearest <= .45f, "Bearing grip is outside the seated landing reach envelope.");
        Debug.Log($"BEARING GEOMETRY: nearest comfort landing {nearestName}, horizontal distance {nearest:F3} m.");
        int captureIndex = Array.IndexOf(Environment.GetCommandLineArgs(), "-starquestAuditCaptures");
        if (captureIndex >= 0)
        {
            var camera = (Camera)Get(story, "view");
            string folder = Environment.GetCommandLineArgs()[captureIndex + 1];
            typeof(MillInteriorScene).GetMethod("Capture", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null,
                new object[] { camera, rail.TransformPoint(new Vector3(.15f, .38f, -.65f)), rail.position,
                    System.IO.Path.Combine(folder, "Bearing-slide.png"), 54f, 1050, 656 });
        }
        // Exercise Step itself: a seated head can be beyond the obsolete station gate.
        var view = (Camera)Get(story, "view");
        var originalPosition = view.transform.position;
        var inputType = typeof(MillInteriorStory).Assembly.GetType("StarQuest.MillPlayerInput");
        object Input(bool useHands, bool confirm = false, bool pinch = false)
        {
            var input = Activator.CreateInstance(inputType);
            inputType.GetField("UsesHands").SetValue(input, useHands);
            inputType.GetField("Interact").SetValue(input, confirm);
            inputType.GetField("InteractHeld").SetValue(input, pinch);
            inputType.GetField("HasRightGrip").SetValue(input, useHands);
            var point = view.transform.parent.InverseTransformPoint(rail.position) - (Vector3)Call(story, "ViewOffset");
            inputType.GetField("RightGripPoint").SetValue(input, point);
            return input;
        }
        bool Held() => (bool)slide.GetType().GetProperty("Held", methods).GetValue(slide);
        float Travel() => (float)slide.GetType().GetProperty("Travel", methods).GetValue(slide);
        var trackingReady = Get(story, "trackingReady");
        var trackingYaw = Get(story, "trackingYaw");
        var trackingOrigin = Get(story, "trackingOrigin");
        try
        {
            view.transform.position = rail.position - rail.forward * .75f + Vector3.up * .35f;
            Check(!story.CanInteract(view.transform.position), "Regression pose no longer crosses old station gate.");
            Invoke("Step", story, view, Input(false));
            Check(Held(), "Seated lean still cancels at obsolete station distance.");
            Invoke("Move", .06f);
            Invoke("Step", story, view, Input(false, true));
            Check(story.Current == MillInteriorStory.Beat.AlignBearing && Travel() == 0f,
                "Short release advanced or failed to reset.");
            Check(((string)Get(story, "feedback")).Contains("滑块还没对齐"), "Failed release feedback missing.");
            Set(story, "trackingReady", true);
            Set(story, "trackingYaw", Quaternion.identity);
            Set(story, "trackingOrigin", Vector3.zero);
            Invoke("Step", story, view, Input(false));
            Invoke("Move", .06f);
            Invoke("Step", story, view, Input(true, false, true));
            Check(!Held() && Travel() == 0f, "Desktop grab survived switch to tracked hands.");
            Invoke("Step", story, view, Input(true, false, true));
            Check(!Held(), "Already-held pinch bypassed a fresh grab.");
            Invoke("Begin", 0f); Invoke("Move", .12f);
            Invoke("Step", story, view, Input(false, true));
            Check(!Held() && Travel() == 0f && story.Current == MillInteriorStory.Beat.AlignBearing,
                "Hand grab survived switch to desktop confirmation.");
            view.transform.position = rail.position + rail.forward * 1.2f;
            Invoke("Begin", 0f); Invoke("Move", .12f);
            Invoke("Step", story, view, Input(false, true));
            Check(!Held() && Travel() == 0f, "Distant slide could still be completed.");
            var desktopPrompt = Call(story, "Prompt", Input(false)).ToString();
            Check(desktopPrompt.Contains("方向输入") && desktopPrompt.Contains("← / →"), "Desktop bearing prompt missing.");
            Debug.Log("BEARING BOUNDARIES PASS: seated lean, distant rejection, both input switches, fresh pinch gate, short-release feedback, desktop prompt.");
        }
        finally
        {
            view.transform.position = originalPosition;
            Set(story, "trackingReady", trackingReady);
            Set(story, "trackingYaw", trackingYaw);
            Set(story, "trackingOrigin", trackingOrigin);
            Invoke("Cancel");
        }
        Attempt(0f, true, false);
        Attempt(.07f, true, false);
        Attempt(.18f, true, false);
        Attempt(.12f, false, false);
        Invoke("Begin", 0f); Invoke("Move", .12f); Invoke("Cancel");
        Check(!(bool)Invoke("Release", true), "Cancelled bearing grab completed on reacquisition.");
        Attempt(.12f, true, true);
        Check((bool)Call(story, "CompleteBearingSlide"), "Valid slide failed to advance.");
        Check(story.Current == MillInteriorStory.Beat.InsertKey, "Slide did not enter key step.");
        Check(!(bool)Call(story, "CompleteBearingSlide"), "Repeated bearing completion advanced twice.");
        Call(hands, "ResetOnCue", "reset");
        Check((float)slide.GetType().GetProperty("Travel", methods).GetValue(slide) == 0f,
            "Replay left bearing offset behind.");
        Debug.Log("BEARING SLIDE PASS: idle, short, overshoot, cancel/lost tracking, valid release, duplicate completion, replay.");
    }

    public static Transform VerifyKeyInsertion(MillInteriorStory story)
    {
        Check(story.Current == MillInteriorStory.Beat.InsertKey, "Key test starts at wrong beat.");
        Check(!story.Interact(story.Target.position, .5f), "Generic confirmation bypassed the positioning key.");
        Check(!(bool)story.GetType().GetProperty("HoldBeat", Private).GetValue(story), "The positioning key still uses the hold timer.");
        var hands = Object.FindFirstObjectByType<MillHandsOn>(FindObjectsInactive.Include);
        VerifyKeyBenchBoundaries(story, hands);
        var key = Get(hands, "positioningKey");
        var bench = (Transform)Get(Get(hands, "bearing"), "rail");
        Call(key, "Ensure", bench);
        Call(key, "Show", true);
        var models = (Transform[])Get(key, "keys");
        Vector3 socket = new(.09f, .016f, -.025f);
        Vector3 above = socket + Vector3.up * .07f;
        void Grab(int index) => Call(key, "Begin", index, models[index].localPosition);
        void Move(Vector3 pose) => Call(key, "Move", pose);
        void Finish() => Call(key, "Finish", story);
        void StillNeedsKey() => Check(story.Current == MillInteriorStory.Beat.InsertKey, "Invalid key movement advanced the campaign.");

        Grab(1); Move(above); Move(socket); Finish(); StillNeedsKey();
        Grab(0); Move(socket); Finish(); StillNeedsKey();
        Grab(0); Move(above); Move(socket + Vector3.up * .026f); Finish(); StillNeedsKey();
        Grab(0); Move(above); Move(above + Vector3.right * .055f); Move(socket); Finish(); StillNeedsKey();
        Grab(0); Move(above); Move(socket); Call(key, "Cancel");
        Check(!(bool)Call(key, "Release", true), "Tracking loss was treated as a valid release.");
        StillNeedsKey();
        Grab(0); Move(above); Move(socket); StillNeedsKey(); Finish();
        Check(story.Current == MillInteriorStory.Beat.RaiseFlag, "A matched, seated key did not advance to the flag.");
        Check(Vector3.Distance(models[0].localPosition, socket) < .001f, "The key did not remain in its slot.");
        Check(!(bool)Call(story, "CompleteKeyInsertion"), "Duplicate key completion skipped the flag.");
        Debug.Log("POSITIONING KEY PASS: wrong profile, side entry, shallow insertion, off-axis withdrawal, tracking loss, seated release and duplicate guard.");
        return (Transform)Get(key, "bench");
    }

    static void VerifyKeyBenchBoundaries(MillInteriorStory story, MillHandsOn originalHands)
    {
        var root = new GameObject("Audit cold key entry");
        var fresh = root.AddComponent<MillHandsOn>();
        var view = (Camera)Get(story, "view");
        var originalPosition = view.transform.position;
        Set(fresh, "story", story);
        Set(fresh, "view", view);
        Set(story, "handsOn", fresh);
        try
        {
            Check(Get(Get(fresh, "bearing"), "rail") == null, "Cold-entry test already has a rail.");
            var bench = (Transform)fresh.GetType().GetProperty("RepairBench", Private).GetValue(fresh);
            var rail = (Transform)Get(Get(fresh, "bearing"), "rail");
            Check(bench != null && rail != null && !rail.gameObject.activeSelf,
                "Direct key entry failed to create its bench or left bearing geometry visible.");
            Check(Vector3.Distance(bench.position, rail.position + rail.right * .16f) < .001f,
                "Cold-entry key bench lost its authored offset.");
            Check((Transform)story.GetType().GetProperty("GuidanceTarget", Private).GetValue(story) == bench,
                "Key guidance still targets the bearing bench.");
            var key = Get(fresh, "positioningKey");
            var inputType = typeof(MillInteriorStory).Assembly.GetType("StarQuest.MillPlayerInput");
            var input = Activator.CreateInstance(inputType);
            inputType.GetField("Interact").SetValue(input, true);
            bool Near() => (bool)story.GetType().GetProperty("NearRepairBench", Private).GetValue(story);
            bool Held() => (bool)key.GetType().GetProperty("Held", Private).GetValue(key);
            foreach (float distance in new[] { .84f, .86f })
            {
                view.transform.position = bench.position + bench.right * distance + Vector3.up * .35f;
                bool expected = distance < .85f;
                Check(Near() == expected, "Key turn suppression has a mismatched horizontal boundary.");
                Call(key, "Cancel");
                Call(key, "Step", story, view, input, rail);
                Check(Held() == expected, "Key interaction differs from turn suppression at the offset edge.");
            }
            view.transform.position = bench.position + Vector3.up * 1.51f;
            Call(key, "Begin", 0, new Vector3(-.14f, .026f, -.025f));
            Call(key, "Step", story, view, input, rail);
            Check(!Near() && !Held(), "Height boundary differs between key interaction and turning.");
            Debug.Log("KEY BENCH BOUNDARIES PASS: cold direct entry, canonical bearing anchor, hidden rail, key guidance, offset edge 0.84/0.86 m, height rejection.");
        }
        finally
        {
            Set(story, "handsOn", originalHands);
            view.transform.position = originalPosition;
            Object.DestroyImmediate(root);
        }
    }

    public static Transform VerifyServiceFlag(MillInteriorStory story)
    {
        Check(story.Current == MillInteriorStory.Beat.RaiseFlag, "Flag test starts at the wrong beat.");
        Check(!story.Interact(story.Target.position, .5f), "Generic confirmation bypassed the flag hoist.");
        Check(!(bool)story.GetType().GetProperty("HoldBeat", Private).GetValue(story), "The flag still uses a hold timer.");
        var hands = Object.FindFirstObjectByType<MillHandsOn>(FindObjectsInactive.Include);
        var flag = Get(hands, "flag");
        var bench = (Transform)hands.GetType().GetProperty("RepairBench", Private).GetValue(hands);
        var view = (Camera)Get(story, "view");
        Vector3 earlier = view.transform.position;
        bool Near() => (bool)story.GetType().GetProperty("NearRepairBench", Private).GetValue(story);
        bool Holding() => (bool)story.GetType().GetProperty("HoldingRepairPart", Private).GetValue(story);
        bool Locked() => (bool)flag.GetType().GetProperty("Locked", Private).GetValue(flag);
        Check(bench != null, "Flag station did not initialize from its own beat.");
        try
        {
            view.transform.position = bench.position + Vector3.up * .65f - bench.forward * .72f;
            Check(Near(), "The flag station does not reserve the XR adjustment stick inside its reach zone.");
            view.transform.position -= bench.forward * .20f;
            Check(!Near(), "The flag station reserves the stick outside its reach zone.");
            view.transform.position += bench.forward * .20f;

            Call(flag, "Begin", 0f);
            Check(Holding(), "The flag hoist does not suppress locomotion during a grab.");
            Call(flag, "Move", .09f);
            Call(flag, "Finish", story);
            Check(!Holding() && !Locked() && story.Current == MillInteriorStory.Beat.RaiseFlag, "A short pull raised the flag.");
            Call(flag, "Cancel");

            var inputType = typeof(MillInteriorStory).Assembly.GetType("StarQuest.MillPlayerInput");
            object input = Activator.CreateInstance(inputType);
            inputType.GetField("HasController").SetValue(input, true);
            Call(flag, "Begin", 0f); Call(flag, "Move", .147f);
            Call(flag, "Step", story, view, input);
            Check(!Holding() && !Locked(), "Switching to gamepad preserved a completed pull.");

            input = Activator.CreateInstance(inputType);
            inputType.GetField("UsesHands").SetValue(input, true);
            Call(flag, "Step", story, view, input);
            Call(flag, "Begin", 0f); Call(flag, "Move", .147f);
            Call(flag, "Step", story, view, input);
            Check(!Holding() && !Locked(), "Tracking loss was accepted as a flag release.");

            Call(flag, "Begin", 0f); Call(flag, "Move", .147f);
            Set(story, "paused", true);
            Call(hands, "Update");
            Check(!Holding() && !Locked(), "Pausing preserved a completed pull.");
            Set(story, "paused", false);

            Call(flag, "Begin", 0f); Call(flag, "Move", .147f);
            Check(!Locked() && story.Current == MillInteriorStory.Beat.RaiseFlag, "Position alone advanced before release.");
            Call(flag, "Finish", story);
            Check(Locked() && !Holding() && story.Current == MillInteriorStory.Beat.ReturnSecond, "A valid released pull did not raise the flag.");
            Check(!(bool)Call(story, "CompleteFlagRaise"), "A repeated flag release moved the story twice.");
        }
        finally
        {
            Set(story, "paused", false);
            view.transform.position = earlier;
        }
        Debug.Log("SERVICE FLAG PASS: physical latch, short pull, tracking loss, pause, controller switch, reach and duplicate guard.");
        return bench;
    }

    public static void VerifyHatchSignal(MillInteriorStory story)
    {
        var mount = Get(story, "hatchMount");
        Check(mount != null, "The tabletop service mount did not match the original city's hatch mesh.");
        var flag = (GameObject)Get(story, "serviceFlag");
        var wedge = (GameObject)Get(story, "tableWedge");
        var dock = (Transform)mount.GetType().GetProperty("Dock", Private).GetValue(mount);
        var hatch = (Transform)mount.GetType().GetProperty("Hatch", Private).GetValue(mount);
        var cityFlag = GameObject.Find("City service flag") ?? Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(node => node.name == "City service flag")?.gameObject;
        Check(story.Current == MillInteriorStory.Beat.ServiceHatch && flag.activeInHierarchy && wedge.activeInHierarchy,
            "The exterior flag and wedge are not visible together at the service stage.");
        Check(flag.transform.parent == dock && wedge.transform.parent == dock && hatch.parent == dock.parent,
            "The flag and wedge are not attached to the miniature hatch face.");
        Check(cityFlag != null && cityFlag.GetComponentInChildren<MeshFilter>(true).sharedMesh
            == flag.GetComponentInChildren<MeshFilter>(true).sharedMesh, "The city and exterior flags use different meshes.");
        var view = (Camera)Get(story, "view");
        foreach (var prop in new[] { flag, wedge })
        {
            var visible = view.WorldToViewportPoint(prop.transform.position);
            Check(visible.z > 0f && visible.x > .05f && visible.x < .95f && visible.y > .05f && visible.y < .95f,
                prop.name + " is outside the exterior close-up.");
        }
        Debug.Log("EXTERIOR FLAG PASS: exact hatch mesh, shared flag mesh, flag and wedge framed by the close-up camera.");
    }

    public static void VerifyFlagReset(MillInteriorStory story)
    {
        var hands = Object.FindFirstObjectByType<MillHandsOn>(FindObjectsInactive.Include);
        Call(hands, "ResetOnCue", "reset");
        var flag = Get(hands, "flag");
        Check(!(bool)flag.GetType().GetProperty("Locked", Private).GetValue(flag)
            && (float)flag.GetType().GetProperty("Travel", Private).GetValue(flag) == 0f,
            "Replay left the city flag raised.");
        Check(!((GameObject)Get(story, "serviceFlag")).activeSelf, "Replay left the exterior flag extended.");
    }

    public static Action PreserveFlagAuthoring(MillInteriorStory story)
    {
        var poses = new[] { (GameObject)Get(story, "serviceFlag"), (GameObject)Get(story, "tableWedge") }
            .Select(prop => (prop.transform, prop.transform.parent, prop.transform.localPosition,
                prop.transform.localRotation, prop.transform.localScale, prop.activeSelf)).ToArray();
        return () =>
        {
            foreach (var (item, parent, at, rotation, scale, active) in poses)
            {
                item.SetParent(parent, false);
                item.SetLocalPositionAndRotation(at, rotation);
                item.localScale = scale;
                item.gameObject.SetActive(active);
            }
            var mount = Get(story, "hatchMount");
            if (mount != null)
            {
                var dock = (Transform)mount.GetType().GetProperty("Dock", Private).GetValue(mount);
                Call(mount, "RestoreAuthoredHatch");
                Object.DestroyImmediate(dock.gameObject);
                Call(mount, "ReleaseGraphics");
                Set(story, "hatchMount", null);
            }
            var hands = Object.FindFirstObjectByType<MillHandsOn>(FindObjectsInactive.Include);
            Call(hands, "RememberWedgeRest");
            Call(Get(hands, "flag"), "Dispose");
        };
    }

    public static void VerifyOpeningSpan(MillInteriorStory story)
    {
        var hands = Object.FindFirstObjectByType<MillHandsOn>(FindObjectsInactive.Include);
        var span = (Transform)Get(hands, "span");
        var bridge = (MillBridgeRepair)Get(story, "bridge");
        Vector3 socket = story.BridgeSeat.position;
        var validLift = socket + Vector3.up * .07f;
        void Drop(Vector3 position, bool release, bool directHand)
        {
            Set(hands, "held", span);
            Set(hands, "heldRestLocal", story.SpanSeatLocal);
            span.position = position;
            Call(hands, "Drop", release, directHand);
        }

        Check(bridge.IsInstalled && span.gameObject.activeInHierarchy && Vector3.Distance(span.position, socket) < .001f,
            "Opening must start with the same span visibly seated.");
        Check(!story.Interact(Vector3.zero, .5f) && Call(story, "TableAction") == null,
            "Opening span could be removed by generic confirmation.");
        Drop(validLift, false, true);
        Drop(socket + Vector3.up * .04f, true, true);
        Drop(socket + Vector3.right * .09f * span.lossyScale.y, true, false);
        Check(story.Current == MillInteriorStory.Beat.Alert && bridge.IsInstalled, "An incomplete grab removed the span.");
        story.ResetRun();
        var camera = (Camera)Get(story, "view");
        Vector3 centre = span.GetComponentInChildren<MeshRenderer>().bounds.center;
        Vector3 visible = camera.WorldToViewportPoint(centre);
        Check(visible.z > 0f && visible.x > 0f && visible.x < 1f && visible.y > 0f && visible.y < 1f,
            "The opening span is outside the desktop camera.");
        Ray PointAt(Vector3 position) => new Ray(camera.transform.position, position - camera.transform.position);
        Call(hands, "Table", PointAt(centre), true, false, "left mouse");
        Check((Transform)Get(hands, "held") == span, "The desktop pointer could not grab the visible span.");
        Call(hands, "Table", PointAt(centre + camera.transform.right * (.32f * span.lossyScale.y)), false, true, "left mouse");
        Check(story.Current == MillInteriorStory.Beat.ShrinkFirst && !bridge.IsInstalled, "Pointer drag did not remove the span.");
        story.ResetRun();
        Drop(validLift, true, true);
        Check(story.Current == MillInteriorStory.Beat.ShrinkFirst && !bridge.IsInstalled && !span.gameObject.activeSelf,
            "Successful hand lift did not open the same gap in both scales.");
    }

    public static void VerifyWedgePull(MillInteriorStory story)
    {
        var hands = Object.FindFirstObjectByType<MillHandsOn>(FindObjectsInactive.Include);
        Call(hands, "RememberParts");
        var wedge = (Transform)Get(hands, "wedge");
        var rest = wedge.localPosition;
        bool Confirm() => story.Interact(story.Target != null ? story.Target.position : Vector3.zero, .5f);
        void Pull(float distance, bool released)
        {
            Set(hands, "held", wedge);
            Set(hands, "heldRestLocal", rest);
            wedge.position = wedge.parent.TransformPoint(rest) + Vector3.right * distance * wedge.lossyScale.y;
            Call(hands, "Drop", released, true);
        }
        Check(!Confirm(), "Generic confirmation bypassed the wedge.");
        Check(!(bool)story.GetType().GetProperty("HoldBeat", Private).GetValue(story), "Wedge still uses hold timer.");
        Check(Call(story, "TableAction") == null, "Desktop offers a button to bypass physical wedge removal.");
        Pull(.3f, true);
        Check(!Confirm() && wedge.gameObject.activeSelf, "Short pull removed wedge.");
        Pull(.8f, false);
        Check(!Confirm() && wedge.gameObject.activeSelf, "Tracking loss removed wedge.");
        wedge.localPosition = rest;
        var camera = (Camera)Get(story, "view");
        Vector3 start = wedge.GetComponentInChildren<Renderer>().bounds.center;
        Vector3 across = Vector3.ProjectOnPlane(camera.transform.right, Vector3.up).normalized;
        Ray Aim(Vector3 point) => new(camera.transform.position, point - camera.transform.position);
        Call(hands, "Table", Aim(start), true, false, "left mouse");
        Check(hands.Holding, "A ray through the visible wedge did not pick it up.");
        Call(hands, "Table", Aim(start + across * wedge.lossyScale.y), false, true, "left mouse");
        Check(!wedge.gameObject.activeSelf, "The exterior camera's desktop pull did not remove the wedge.");
        Check((bool)story.GetType().GetProperty("HoldBeat", Private).GetValue(story), "Closing hatch lost hold action.");
        wedge.localPosition = rest + Vector3.right * .1f;
        Set(hands, "returning", wedge);
        Call(hands, "ResetOnCue", "reset");
        Check((Transform)Get(hands, "returning") == null && Vector3.Distance(wedge.localPosition, rest) < .001f,
            "Wedge replay did not clear the return motion and restore its authored position.");
        Check(Confirm() && story.DriveRunning, "Cannot close hatch after physical pull.");
    }

    static void AttachBridgeLook(MillInteriorStory story)
    {
        var type = typeof(MillInteriorStory).Assembly.GetType("StarQuest.MillBridgeLook");
        var look = type.GetMethod("Attach", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new[] { Get(story, "bridgeSeat"), Get(story, "bridgeGuide"), null });
        Check(look != null, "Bridge look missing.");
        Set(story, "bridgeLook", look);
    }

    static void VerifyHover(MillInteriorStory story, MillHandsOn hands)
    {
        var look = Get(story, "bridgeLook");
        foreach (string reason in new[] { "paused", "waitingForArrival" })
        {
            Call(story, "SetBridgePickupHint", new Bounds(Vector3.zero, Vector3.one), true);
            Check(((LineRenderer)Get(look, "pickupHint")).enabled, "Hover setup failed.");
            Set(story, reason, true);
            Call(hands, "Update");
            Check(!((LineRenderer)Get(look, "pickupHint")).enabled, "Hover survived " + reason);
            Set(story, reason, false);
        }
    }

    static void VerifyPointing()
    {
        var root = new GameObject("Audit pointing rig");
        var target = new GameObject("Audit pointing target").transform;
        var rig = root.AddComponent<MillRigWalker>();
        var arm = new GameObject("Audit shoulder").transform;
        arm.SetParent(root.transform);
        var hand = new GameObject("Audit hand").transform;
        hand.SetParent(arm);
        hand.localPosition = Vector3.down;
        Set(rig, "rightUpperArm", arm);
        rig.PointAt = target;
        foreach (float yaw in new[] { 0f, 90f, 180f })
        {
            root.transform.rotation = Quaternion.Euler(0, yaw, 0);
            foreach (float angle in new[] { 0f, 45f, 90f, -90f, 135f, -135f, 180f })
            {
                target.position = arm.position + root.transform.rotation * Quaternion.Euler(0, angle, 0) * Vector3.forward;
                Vector3 result = (Vector3)Call(rig, "DialogueTarget");
                if (Mathf.Abs(angle) <= 60)
                    Check(Vector3.Distance(result, target.position) < .001f, "Front target lost.");
                else
                    Check(Vector3.Angle(Vector3.ProjectOnPlane(result - arm.position, Vector3.up), root.transform.forward) < .01f, "Side/rear target not redirected.");
                var before = arm.rotation;
                typeof(MillRigWalker).GetMethod("Aim", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, new object[] { arm, hand, result, 1f, 30f });
                Check(Quaternion.Angle(before, arm.rotation) <= 30.01f, "Shoulder cap exceeded.");
                arm.localRotation = Quaternion.identity;
            }
        }
        Object.DestroyImmediate(root);
        Object.DestroyImmediate(target.gameObject);
    }
}
