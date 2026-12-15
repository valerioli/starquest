using System;
using StarQuest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class SeatedScalePrototypeChecks
{
    const string Folder = "Assets/StarQuest/SeatedScaleStudy";
    static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
    static void Advance(SeatedScalePrototype s, float seconds)
    {
        for (float remaining = seconds; remaining > 0; remaining -= 1f / 60)
            s.Step(Mathf.Min(remaining, 1f / 60));
    }
    static void VerifyStall(SeatedScalePrototype s)
    {
        s.ResetTask(); s.BeginScale(1); s.Step(30);
        float stalled = s.cityRoot.localScale.x;
        Check(s.Moving, "Stall jumped to scale endpoint");
        s.ResetTask(); s.BeginScale(1); s.Step(.05f);
        Check(Mathf.Abs(stalled - s.cityRoot.localScale.x) < .000001f, "Stall exceeded 50ms budget");
        s.Step(float.NaN); s.Step(float.PositiveInfinity); s.Step(-1);
        Check(Mathf.Abs(stalled - s.cityRoot.localScale.x) < .000001f, "Invalid delta changed scale");
        Advance(s, 3); Check(!s.Moving && Mathf.Abs(s.cityRoot.localScale.x - 1) < .00001f, "Stall recovery failed");
        s.ResetTask();
        Debug.Log("ROUND 18 STALL PASS: 30s stall capped to 50ms, invalid deltas ignored, normal frames reach endpoint. Synthetic only.");
    }
    [MenuItem("StarQuest/Create isolated seated scale study")]
    public static void Create()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (AssetDatabase.IsValidFolder(Folder)) throw new InvalidOperationException("Study already exists; refusing to overwrite edits.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        AssetDatabase.CreateFolder("Assets/StarQuest", "SeatedScaleStudy");
        var s = new GameObject("Seated scale study - DESKTOP ONLY").AddComponent<SeatedScalePrototype>();
        s.cityRoot = new GameObject("CityRoot").transform;
        var observer = new GameObject("Observer - unit scale, no locomotion").transform;
        s.view = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
        s.view.transform.SetParent(observer, false);
        s.view.transform.position = new Vector3(0, 1.25f, 0);
        s.view.transform.LookAt(s.anchor);
        s.view.nearClipPlane = .025f;
        s.view.clearFlags = CameraClearFlags.SolidColor;
        s.view.backgroundColor = new Color(.035f, .05f, .075f);
        s.view.tag = "MainCamera";
        var brass = Mat("Brass", new Color(.72f, .42f, SeatedScalePrototype.OverviewScale));
        var dark = Mat("Workshop", new Color(.10f, .19f, .22f));
        var blue = Mat("Grip", new Color(.15f, .7f, .8f));
        Part(s.cityRoot, "Open workbench", new Vector3(0, -.055f, SeatedScalePrototype.OverviewScale), new Vector3(.6f, .04f, .4f), dark);
        Part(s.cityRoot, "Slider rail", new Vector3(.03f, -.015f, 0), new Vector3(.14f, .015f, .025f), brass);
        s.grip = Part(s.cityRoot, "Pinch grip - 6cm travel", Vector3.zero, Vector3.one * .03f, blue);
        Part(s.cityRoot, "Seat", new Vector3(.06f, -.015f, 0), new Vector3(.008f, .025f, .045f), brass);
        for (int i = 0; i < 5; i++) Part(s.cityRoot, "City silhouette " + i, new Vector3((i - 2) * SeatedScalePrototype.OverviewScale, .045f, .25f), new Vector3(.075f, .16f + .025f * i, .08f), dark);
        var light = new GameObject("Workshop light", typeof(Light)).GetComponent<Light>();
        light.type = LightType.Directional; light.intensity = 1.8f; light.transform.rotation = Quaternion.Euler(40, -25, 0);
        RenderSettings.ambientLight = new Color(.4f, .4f, .45f);
        s.SetScale(SeatedScalePrototype.OverviewScale);
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Folder + "/SeatedScale.unity");
        AssetDatabase.SaveAssets();
        Verify();
    }
    static Material Mat(string name, Color color)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
        AssetDatabase.CreateAsset(m, Folder + "/" + name + ".mat"); return m;
    }
    static Transform Part(Transform root, string name, Vector3 position, Vector3 scale, Material material)
    {
        var p = GameObject.CreatePrimitive(PrimitiveType.Cube); p.name = name;
        p.transform.SetParent(root, false); p.transform.localPosition = position; p.transform.localScale = scale;
        p.GetComponent<Renderer>().sharedMaterial = material; return p.transform;
    }
    public static void CaptureViews()
    {
        Verify();
        var s = UnityEngine.Object.FindFirstObjectByType<SeatedScalePrototype>();
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-studyCaptures");
        if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Supply -studyCaptures directory");
        System.IO.Directory.CreateDirectory(args[index + 1]);
        var oldTarget = s.view.targetTexture;
        var oldActive = RenderTexture.active;
        var rt = new RenderTexture(1000, 700, 24);
        var image = new Texture2D(1000, 700, TextureFormat.RGB24, false);
        try
        {
            s.view.targetTexture = rt;
            foreach (float scale in new[] { SeatedScalePrototype.OverviewScale, .4f, 1f })
            {
                s.SetScale(scale);
                s.view.Render(); RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, 1000, 700), 0, 0); image.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(args[index + 1], "scale-" + Mathf.RoundToInt(scale * 100) + ".png"), image.EncodeToPNG());
            }
            foreach (string state in new[] { "held", "ready", "seated", "lost" })
            {
                s.ResetTask(); s.SetScale(1); s.BeginGrip(s.grip.position);
                if (state != "held") s.MoveGrip(s.cityRoot.TransformPoint(s.PivotLocal + Vector3.right * .057f));
                if (state == "seated" || state == "lost") s.ReleaseGrip(state == "seated");
                s.view.Render(); RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, 1000, 700), 0, 0); image.Apply();
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(args[index + 1], state + ".png"), image.EncodeToPNG());
            }
        }
        finally
        {
            s.view.targetTexture = oldTarget; RenderTexture.active = oldActive;
            UnityEngine.Object.DestroyImmediate(image); rt.Release(); UnityEngine.Object.DestroyImmediate(rt);
        }
        Debug.Log("SEATED SCALE CAPTURES: desktop camera only, three scale endpoints.");
    }
    const string PlayCheckKey = "StarQuest.Round13.PlayCheck";
    public static void VerifyPlayMode()
    {
        EditorSceneManager.OpenScene(Folder + "/SeatedScale.unity");
        SessionState.SetInt(PlayCheckKey, 1);
        EditorApplication.EnterPlaymode();
    }
    [InitializeOnLoadMethod]
    static void RegisterPlayCheck() { EditorApplication.playModeStateChanged += OnPlayCheck; }
    static void OnPlayCheck(PlayModeStateChange state)
    {
        int phase = SessionState.GetInt(PlayCheckKey, 0);
        if (phase == 0) return;
        if (state == PlayModeStateChange.EnteredEditMode && phase >= 2)
        {
            SessionState.EraseInt(PlayCheckKey);
            EditorApplication.Exit(phase == 2 ? 0 : 1); return;
        }
        if (state != PlayModeStateChange.EnteredPlayMode || phase != 1) return;
        try
        {
            var s = UnityEngine.Object.FindFirstObjectByType<SeatedScalePrototype>();
            Check(Mathf.Abs(s.cityRoot.localScale.x - SeatedScalePrototype.OverviewScale) < .00001f, "Awake overview migration failed");
            Check(s.seatVisual != null && !s.Seated && !s.Held, "Awake state initialization failed");
            Check(s.Calibrated, "Awake calibration failed" );
            VerifyStall(s);
            VerifyCalibration(s);
            VerifyTownScaleStops(s);
            VerifyTrackedStartup(s.view);
            VerifyAdapter(s);
            s.BeginScale(1); Advance(s, 3);
            Check(s.BeginGrip(s.grip.position), "Play Mode grab failed");
            s.MoveGrip(s.cityRoot.TransformPoint(s.PivotLocal + Vector3.right * .057f));
            CheckColor(s.seatVisual, Color.green, "Play Mode ready feedback");
            s.ReleaseGrip(true); Check(s.Seated, "Play Mode release failed");
            s.ResetTask(); Check(!s.Seated && !s.Moving, "Play Mode reset failed");
            Debug.Log("ROUND 13 PLAY MODE PASS: Awake overview/seat binding, scale, synthetic pinch-slide-release, rendered property feedback and reset. No wearer or keyboard input simulated.");
            SessionState.SetInt(PlayCheckKey, 2);
        }
        catch (Exception error) { Debug.LogException(error); SessionState.SetInt(PlayCheckKey, 3); }
        EditorApplication.ExitPlaymode();
    }
    static void VerifyTrackedStartup(Camera desktopCamera)
    {
        var host = new GameObject("Untracked startup check");
        var city = new GameObject("Untracked CityRoot");
        try
        {
            host.SetActive(false);
            var s = host.AddComponent<SeatedScalePrototype>();
            s.cityRoot = city.transform;
            s.grip = new GameObject("Pinch grip").transform;
            s.grip.SetParent(s.cityRoot, false);
            s.view = desktopCamera;
            var serialized = new SerializedObject(s);
            serialized.FindProperty("useTrackedHead").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            Vector3 originalAnchor = s.anchor;

            host.SetActive(true);
            Check(!s.Calibrated && s.anchor == originalAnchor, "Tracked mode captured the desktop camera at Awake");
            Check(!s.CalibrateFromView() && !s.CalibrateSeat(Vector3.zero, Vector3.forward), "Desktop calibration bypassed tracking");
            Check(!s.CalibrateTrackedSeat(false, Vector3.zero, Vector3.forward), "Untracked origin calibrated the seat");
            Check(!s.CalibrateTrackedSeat(true, Vector3.zero, Vector3.zero), "Invalid tracked heading calibrated the seat");
            s.BeginScale(1);
            Check(!s.Moving && !s.Calibrated && s.anchor == originalAnchor, "Untracked startup changed state");

            var eye = new Vector3(.2f, 1.2f, -.3f);
            Check(s.CalibrateTrackedSeat(true, eye, Vector3.forward), "First tracked pose failed");
            Vector3 anchor = s.anchor;
            Check(!s.CalibrateTrackedSeat(false, Vector3.zero, Vector3.back) && s.anchor == anchor, "Untracked recenter changed the seat");
            Check(s.CalibrateTrackedSeat(true, eye, Vector3.back) && s.anchor != anchor, "Tracked recenter failed");
            s.CycleScale(); Advance(s, 3);
            Check(Mathf.Abs(s.cityRoot.localScale.x - .4f) < .00001f, "First tracked cycle did not advance");
            Debug.Log("TRACKED STARTUP PASS: synthetic tracked/untracked poses, Awake gate and recenter call boundary. No XR device used.");
        }
        finally
        {
            UnityEngine.Object.Destroy(host);
            UnityEngine.Object.Destroy(city);
        }
    }
    static void VerifyAdapter(SeatedScalePrototype s)
    {
        s.ResetTask();
        var adapter = s.gameObject.AddComponent<SeatedScaleXrAdapter>();
        adapter.enabled = false;
        adapter.Initialize();
        var observerBefore = s.view.transform.parent.localToWorldMatrix;
        var eye = new Vector3(.2f, 1.3f, -.4f);
        var forward = Quaternion.Euler(0, 75, 0) * Vector3.forward;
        void Frame(bool head = true, bool grip = true, bool down = false, bool held = false,
            bool up = false, bool cycle = false, bool recenter = false, float slide = 0)
        {
            adapter.ProcessTrackedFrame(head, eye, forward, grip,
                s.cityRoot.TransformPoint(s.PivotLocal + Vector3.right * slide),
                down, held, up, cycle, recenter);
        }
        Frame(head: false, down: true, held: true, cycle: true);
        Check(!s.Calibrated && !s.Held && !s.Moving, "Adapter accepted untracked startup");
        Frame(); Check(s.Calibrated, "Adapter first tracked pose failed");
        s.SetScale(1);
        Frame(down: true, held: true); Check(!s.Held, "Startup pinch was not gated");
        Frame(); Frame(down: true, held: true); Frame(held: true, slide: .057f);
        Check(s.Held && s.Slide >= .056f, "Adapter slide failed");
        Frame(grip: false, up: true); Check(!s.Seated && !s.Held && s.Slide == 0, "Lost grip committed");
        Frame(down: true, held: true); Check(!s.Held, "Loss allowed stale pinch");
        Frame(); Frame(down: true, held: true); Frame(held: true, slide: .057f);
        Frame(head: false, up: true); Check(!s.Seated && !s.Held, "Lost head committed");
        Frame(); Frame(down: true, held: true); Frame(held: true, slide: .057f);
        adapter.RequestRecenter();
        Check(!s.Calibrated && !s.Held && s.Slide == 0, "Recenter did not invalidate partial task");
        eye += Vector3.right;
        Frame(head: false); Check(!s.Calibrated, "Untracked recenter calibrated");
        Frame(up: true); Check(s.Calibrated && !s.Seated, "Recenter release committed");
        Frame(); Frame(down: true, held: true); Frame(up: true, slide: .057f);
        Check(s.Seated, "Fresh tracked release failed");
        Frame(cycle: true); Advance(s, .1f); float scale = s.cityRoot.localScale.x;
        Frame(recenter: true); Frame(); Advance(s, 5);
        Check(s.Seated && !s.Moving && Mathf.Abs(s.cityRoot.localScale.x - scale) < .00001f,
            "Recenter lost completion or failed to freeze scale");
        Check(observerBefore == s.view.transform.parent.localToWorldMatrix, "Adapter scaled/moved observer");
        UnityEngine.Object.DestroyImmediate(adapter);
        var serialized = new SerializedObject(s);
        serialized.FindProperty("useTrackedHead").boolValue = false;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        s.CalibrateFromView(); s.ResetTask();
        Debug.Log("ROUND 17 ADAPTER PASS: untracked startup, first pose, stale-pinch gates, tracked midpoint slide/release, hand/head loss rollback, recenter invalidation, completion preservation and scale freeze; synthetic only, no device evidence.");
    }
    static void CheckColor(Renderer renderer, Color expected, string message)
    {
        Check(renderer != null, message + " missing renderer");
        var block = new MaterialPropertyBlock(); renderer.GetPropertyBlock(block);
        Check(block.GetColor("_BaseColor") == expected, message);
    }
    static void VerifyCalibration(SeatedScalePrototype s)
    {
        var originalAnchor = s.anchor;
        var originalRotation = s.cityRoot.rotation;
        var cameraPose = s.view.transform.localToWorldMatrix;
        var observerPose = s.view.transform.parent.localToWorldMatrix;
        var eye = new Vector3(2.1f, 1.42f, -1.3f);
        var heading = Quaternion.Euler(0, 123, 0) * Vector3.forward;
        s.ResetTask();
        Check(s.CalibrateSeat(eye, heading + Vector3.down * .8f), "Calibration rejected valid pitched pose");
        var expected = eye + heading * .44f - Vector3.up * .25f;
        Check(s.Calibrated && Vector3.Distance(s.anchor, expected) < .00001f, "Calibrated anchor wrong");
        Check(Vector3.Distance(s.cityRoot.forward, heading) < .00001f && Vector3.Distance(s.cityRoot.up, Vector3.up) < .00001f, "Workstation yaw/level wrong");
        s.BeginScale(1);
        for (int frame = 0; frame < 145; frame++)
        {
            s.Step(1f / 60);
            Check(Vector3.Distance(s.cityRoot.TransformPoint(s.PivotLocal), expected) < .00001f, "Calibrated pivot drift");
            Check(cameraPose == s.view.transform.localToWorldMatrix && observerPose == s.view.transform.parent.localToWorldMatrix, "Calibration moved observer");
        }
        Check(!s.CalibrateSeat(eye, Vector3.up) && !s.CalibrateSeat(new Vector3(float.NaN, 0, 0), heading)
            && !s.CalibrateSeat(eye, new Vector3(float.PositiveInfinity, 0, 0)), "Invalid calibration accepted");
        Check(Vector3.Distance(s.anchor, expected) < .00001f, "Rejected calibration mutated anchor");
        Check(s.BeginGrip(s.grip.position), "Calibrated grab failed");
        s.MoveGrip(s.cityRoot.TransformPoint(s.PivotLocal + Vector3.right * .057f));
        Check(s.CalibrateSeat(eye + Vector3.right, Vector3.back), "Held recalibration rejected");
        s.ReleaseGrip(true);
        Check(!s.Held && !s.Seated && s.Slide == 0, "Recalibration committed held gesture");
        Check(s.BeginGrip(s.grip.position), "Recalibrated regrab failed");
        s.MoveGrip(s.cityRoot.TransformPoint(s.PivotLocal + Vector3.right * .057f)); s.ReleaseGrip(true);
        s.BeginScale(.4f); Advance(s, .1f); float interruptedScale = s.cityRoot.localScale.x;
        Check(s.CalibrateSeat(eye, heading), "Moving recalibration rejected"); Advance(s, 5);
        Check(!s.Moving && Mathf.Abs(s.cityRoot.localScale.x - interruptedScale) < .00001f && s.Seated && Mathf.Abs(s.Slide - .06f) < .00001f, "Recalibration lost scale/task state");
        s.CycleScale(); Advance(s, 3);
        Check(Mathf.Abs(s.cityRoot.localScale.x - 1) < .00001f, "Cycle skipped the next stop after a downward freeze");
        s.CycleScale(); Advance(s, 3);
        Check(Mathf.Abs(s.cityRoot.localScale.x - SeatedScalePrototype.OverviewScale) < .00001f, "Cycle did not wrap to overview");
        s.CycleScale(); Advance(s, .3f);
        Check(s.CalibrateSeat(eye, heading), "Upward moving recalibration rejected");
        s.CycleScale(); Advance(s, 3);
        Check(Mathf.Abs(s.cityRoot.localScale.x - .4f) < .00001f, "Cycle skipped the unfinished stop after an upward freeze");
        s.ResetTask();
        Check(Vector3.Distance(s.anchor, expected) < .00001f, "Reset erased calibration");
        var savedViewRotation = s.view.transform.rotation;
        s.view.transform.rotation = Quaternion.Euler(0, -65, 0); Advance(s, 1);
        Check(Vector3.Distance(s.anchor, expected) < .00001f, "Looking around moved calibration");
        Check(s.CalibrateFromView(), "Explicit view calibration failed");
        Check(Vector3.Distance(s.anchor, s.view.transform.position + s.view.transform.forward * .44f - Vector3.up * .25f) < .00001f, "View calibration wrong");
        s.view.transform.rotation = savedViewRotation;
        s.anchor = originalAnchor; s.cityRoot.rotation = originalRotation; s.ResetTask();
        Debug.Log("ROUND 14 CALIBRATION PASS: offset eye, pitched 123-degree heading, 145 scale samples, fixed observer, invalid pose rejection, held cancellation, completed-state preservation, interrupted-scale freeze, explicit recapture and stable look-around. Synthetic poses only; no XR recenter event or wearer evidence.");
    }
    static void VerifyTownScaleStops(SeatedScalePrototype s)
    {
        const float tabletop = .045f;
        const float intermediate = .20f;
        const float coreWidth = 22.4f;
        var properties = new SerializedObject(s);
        var tabletopProperty = properties.FindProperty("tabletopScale");
        var intermediateProperty = properties.FindProperty("intermediateScale");
        float originalTabletop = tabletopProperty.floatValue;
        float originalIntermediate = intermediateProperty.floatValue;
        try
        {
            tabletopProperty.floatValue = tabletop;
            intermediateProperty.floatValue = intermediate;
            properties.ApplyModifiedPropertiesWithoutUndo();
            s.ResetTask();
            Check(Mathf.Abs(s.cityRoot.localScale.x * coreWidth - 1f) < .02f, "Town tabletop width did not fit one metre");

            var cameraPose = s.view.transform.localToWorldMatrix;
            foreach (float expected in new[] { intermediate, 1f, tabletop })
            {
                s.CycleScale();
                for (int frame = 0; s.Moving && frame < 300; frame++)
                {
                    s.Step(1f / 60);
                    Check(Vector3.Distance(s.cityRoot.TransformPoint(s.PivotLocal), s.anchor) < .00001f, "Town pivot moved during scaling");
                    Check(s.view.transform.localToWorldMatrix == cameraPose, "Town scaling moved the observer");
                }
                Check(!s.Moving && Mathf.Abs(s.cityRoot.localScale.x - expected) < .00001f, "Town cycle stop incorrect");
            }
            s.BeginScale(1);
            Advance(s, .1f);
            s.ResetTask();
            Check(!s.Moving && Mathf.Abs(s.cityRoot.localScale.x - tabletop) < .00001f, "Town reset lost tabletop scale");
            s.CycleScale(); s.CycleScale(); s.CycleScale();
            Check(!s.Moving && Mathf.Abs(s.cityRoot.localScale.x - tabletop) < .00001f, "Fast full cycle locked an idle tabletop");
            s.BeginScale(1); Advance(s, .3f);
            Check(s.CalibrateFromView(), "Town recalibration failed");
            s.CycleScale(); Advance(s, 4);
            Check(!s.Moving && Mathf.Abs(s.cityRoot.localScale.x - intermediate) < .00001f, "Town recalibration skipped the next visible stop");
            s.SetScale(float.NaN);
            Check(Mathf.Abs(s.cityRoot.localScale.x - tabletop) < .00001f, "Nonfinite scale damaged the town transform");
            s.cityRoot.localScale = Vector3.zero;
            s.BeginScale(1); Advance(s, 4);
            Check(!s.Moving && Mathf.Abs(s.cityRoot.localScale.x - 1) < .00001f, "Zero scale did not recover");
            s.BeginScale(1);
            Check(!s.Moving && s.BeginGrip(s.grip.position), "A same-scale command delayed the full-scale grip");
            s.CancelGrip();
            tabletopProperty.floatValue = 0;
            intermediateProperty.floatValue = 1;
            properties.ApplyModifiedPropertiesWithoutUndo();
            s.ResetTask();
            Check(Mathf.Abs(s.cityRoot.localScale.x - .001f) < .00001f, "Nonpositive tabletop was not bounded");
            s.SetScale(.99f); s.CycleScale(); Advance(s, 1);
            Check(Mathf.Abs(s.cityRoot.localScale.x - 1) < .00001f, "Intermediate scale collided with full scale");
            Debug.Log("TOWN SCALE STOPS PASS: tabletop width, fixed observer and pivot, reset, recalibration, fast cycling, finite scale recovery and immediate grip at the same full-scale target.");
        }
        finally
        {
            tabletopProperty.floatValue = originalTabletop;
            intermediateProperty.floatValue = originalIntermediate;
            properties.ApplyModifiedPropertiesWithoutUndo();
            s.ResetTask();
        }
    }
    public static void Verify()
    {
        EditorSceneManager.OpenScene(Folder + "/SeatedScale.unity");
        var s = UnityEngine.Object.FindFirstObjectByType<SeatedScalePrototype>();
        Check(s.FocusWorkstation(), "Initial workstation focus failed");
        s.ResetTask();
        var observer = s.view.transform.parent;
        var before = observer.localToWorldMatrix;
        var eye = s.view.transform.position;
        var renderers = s.cityRoot.GetComponentsInChildren<Renderer>();
        foreach (float scale in new[] { 1f, .4f, SeatedScalePrototype.OverviewScale, 1f, SeatedScalePrototype.OverviewScale, 1f })
        {
            s.BeginScale(scale); Check(!s.BeginGrip(s.grip.position), "Grab during transition");
            for (int frame = 0; frame < 145; frame++)
            {
                s.Step(1f / 60);
                Check(Vector3.Distance(s.cityRoot.TransformPoint(s.PivotLocal), s.anchor) < .00001f, "Anchor drift");
                Check(observer.localToWorldMatrix == before && s.view.transform.position == eye, "Observer moved");
                foreach (var r in renderers)
                {
                    Check(r != null && r.enabled && r.gameObject.activeInHierarchy, "Asset swapped/hidden");
                    Check(Vector3.Distance(r.bounds.ClosestPoint(eye), eye) > s.view.nearClipPlane, "Geometry inside eye near sphere");
                }
            }
            Check(!s.Moving && Mathf.Abs(s.cityRoot.localScale.x - scale) < .00001f, "Scale endpoint incorrect");
        }
        s.BeginScale(SeatedScalePrototype.OverviewScale); Advance(s, .7f); float interrupted = s.cityRoot.localScale.x;
        s.BeginScale(1); s.Step(0); Check(Mathf.Abs(s.cityRoot.localScale.x - interrupted) < .00001f, "Reversal jumped"); Advance(s, 3);
        s.SetScale(.8f); s.BeginScale(1); Advance(s, .3f);
        Check(!s.Moving && Mathf.Abs(s.cityRoot.localScale.x - 1) < .00001f, "Short transition too slow");
        foreach (var offset in new[] { new Vector3(.06f, .036f, 0), new Vector3(.06f, 0, -.036f), new Vector3(.1f, 0, 0) })
        {
            Check(s.BeginGrip(s.grip.position), "Regrab rejected");
            s.MoveGrip(s.cityRoot.TransformPoint(offset));
            s.MoveGrip(s.cityRoot.TransformPoint(Vector3.right * .06f)); s.ReleaseGrip(true);
            Check(!s.Held && !s.Seated && s.Slide == 0, "Off-rail gesture completed or resumed");
        }
        Check(s.BeginGrip(s.grip.position), "Valid tolerance grab rejected");
        s.MoveGrip(s.cityRoot.TransformPoint(new Vector3(.057f, .02f, -.02f))); s.ReleaseGrip(true);
        Check(s.Seated && Mathf.Abs(s.Slide - .06f) < .00001f && Vector3.Distance(s.grip.localPosition, Vector3.right * .06f) < .00001f, "Seat did not snap");
        s.ResetTask(); s.SetScale(1);
        Check(!s.BeginGrip(s.grip.position + Vector3.one), "Distant grab accepted");
        Check(s.BeginGrip(s.grip.position), "Near grab rejected");
        s.MoveGrip(s.grip.position + Vector3.right * .02f); s.ReleaseGrip(true);
        Check(!s.Seated && s.Slide == 0, "Short release bypass");
        s.BeginGrip(s.grip.position); s.MoveGrip(s.grip.position + Vector3.right * .06f); s.ReleaseGrip(false);
        Check(!s.Seated && s.Slide == 0, "Tracking loss completed task");
        s.BeginGrip(s.grip.position); s.MoveGrip(s.grip.position + Vector3.right * .06f); s.ReleaseGrip(true);
        Check(s.Seated, "Valid release failed");
        float reach = Vector2.Distance(new Vector2(eye.x, eye.z), new Vector2(s.grip.position.x, s.grip.position.z));
        Check(reach >= .32f && reach <= .55f && eye.y - s.grip.position.y >= .15f && eye.y - s.grip.position.y <= .35f, "Reach outside envelope");
        s.BeginScale(SeatedScalePrototype.OverviewScale); Advance(s, 3); s.BeginScale(1); Advance(s, 3); Check(s.Seated, "Cross-scale state lost");
        s.BeginScale(.4f); Advance(s, .1f); s.ResetTask(); Advance(s, 5);
        Check(!s.Seated && !s.Held && !s.Moving && s.Slide == 0 && Mathf.Abs(s.cityRoot.localScale.x - SeatedScalePrototype.OverviewScale) < .00001f, "Reset failed");
        s.CycleScale(); Advance(s, 3);
        Check(Mathf.Abs(s.cityRoot.localScale.x - .4f) < .00001f, "First cycle after reset did not advance to .4");
        s.ResetTask();
        // Translate the actual workbench geometry, then rotate the city to expose
        // origin-only pivots and world-axis rail bugs that a zero pivot hides.
        var stationOffset = new Vector3(.7f, .2f, -.3f);
        foreach (Transform child in s.cityRoot) child.localPosition += stationOffset;
        s.cityRoot.rotation = Quaternion.Euler(0, 37, 0);
        Check(s.FocusWorkstation(), "Offset workstation focus failed");
        Check(Vector3.Distance(s.PivotLocal, stationOffset) < .00001f, "Wrong local pivot");
        s.BeginScale(1);
        Check(!s.FocusWorkstation(), "Focus changed during scale motion");
        for (int frame = 0; frame < 145; frame++)
        {
            s.Step(1f / 60);
            Check(Vector3.Distance(s.cityRoot.TransformPoint(stationOffset), s.anchor) < .00001f, "Rotated stationOffset anchor drift");
            Check(observer.localToWorldMatrix == before, "Offset focus moved observer");
        }
        Check(s.BeginGrip(s.grip.position), "Offset rail grab failed");
        Check(!s.FocusWorkstation(), "Focus changed during grab");
        CheckColor(s.grip.GetComponent<Renderer>(), Color.yellow, "Held feedback");
        s.MoveGrip(s.cityRoot.TransformPoint(stationOffset + Vector3.right * .057f));
        CheckColor(s.seatVisual, Color.green, "Ready feedback");
        Check(!s.Seated, "Preview completed task before release");
        s.ReleaseGrip(false);
        CheckColor(s.seatVisual, new Color(.72f, .42f, .12f), "Loss cleared ready feedback");
        Check(s.BeginGrip(s.grip.position), "Offset regrab failed");
        s.MoveGrip(s.cityRoot.TransformPoint(stationOffset + Vector3.right * .06f)); s.ReleaseGrip(true);
        Check(s.Seated && Vector3.Distance(s.grip.position, s.anchor + s.cityRoot.right * .06f) < .00001f, "Offset snap failed");
        CheckColor(s.grip.GetComponent<Renderer>(), Color.green, "Seated feedback");
        s.ResetTask();
        Check(Vector3.Distance(s.grip.localPosition, stationOffset) < .00001f, "Reset lost stationOffset rail origin");
        CheckColor(s.grip.GetComponent<Renderer>(), new Color(.15f, .7f, .8f), "Reset feedback");
        foreach (Transform child in s.cityRoot) child.localPosition -= stationOffset;
        s.cityRoot.rotation = Quaternion.identity; s.FocusWorkstation(); s.ResetTask();
        VerifyStall(s);
        VerifyCalibration(s);
        VerifyTownScaleStops(s);
        VerifyAdapter(s);
        Debug.Log("ROUND 13 PASS: rotated nonzero workstation pivot / 145 samples, fixed observer, selection gates, offset rail and snap, tracking-loss feedback rollback, ready vs seated feedback, reset and 0.22 overview.");
        Debug.Log("ROUND 12 PASS: off-rail y/z/overshoot cancellation, no gesture resurrection, fresh regrab, tolerance, seat snap, short transition, reset during motion and cycle index.");
        Debug.Log("SEATED SCALE STUDY PASS: six transitions / 870 samples, fixed observer and anchor, renderer identity, near-sphere geometry, reversal, grab gates, short release, tracking-loss rollback, 6cm travel, state persistence and reset. Desktop geometry only; no XR/comfort evidence.");
    }
}

