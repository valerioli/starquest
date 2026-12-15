using System;
using System.IO;
using System.Linq;
using StarQuest;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Additive review candidate: does not overwrite the town preview or campaign.
public static class SeatedHeroPreview
{
    const string Folder = "Assets/StarQuest/SeatedScaleStudy/HeroPreviewV6";
    const string Model = Folder + "/npc_hero_victorian_v6.glb";
    const string Scene = Folder + "/SeatedHero.unity";
    const string Evidence = "Temp/SeatedHeroCaptures";
    static void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); }
    public static void VerifyBatch()
    {
        Check(Application.isBatchMode, "Combined regression requires a dedicated batch Editor.");
        SeatedScalePrototypeChecks.Verify();
        Create();
    }
    [MenuItem("StarQuest/Create isolated hero preview")]
    public static void Create()
    {
        Check(Application.isBatchMode || !EditorSceneManager.GetActiveScene().isDirty, "Save current scene first.");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/StarQuest/SeatedScaleStudy", "HeroPreviewV6");
        TownExportCopy.Ensure(Path.GetFullPath("../Art/Working/SeatedTown/npc-rig-v6/npc_hero_victorian_v6.glb"), Model);
        AssetDatabase.ImportAsset(Model, ImportAssetOptions.ForceSynchronousImport);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene) == null)
        {
            EditorSceneManager.OpenScene("Assets/StarQuest/SeatedScaleStudy/TownPreviewV18/SeatedTown.unity");
            var study = Object.FindFirstObjectByType<SeatedScalePrototype>();
            var hero = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model), study.cityRoot, false);
            hero.name = "ReviewHeroV6";
            // Gallery top from authored core-v18; keep clear of the repair rail.
            hero.transform.localPosition = new Vector3(3.45f, -.95f, 2f);
            hero.transform.localRotation = Quaternion.identity;
            hero.transform.localScale = Vector3.one;
            var clips = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().ToArray();
            var animator = hero.GetComponentInChildren<Animator>();
            Check(animator != null, "Missing imported Animator.");
            string path = Folder + "/HeroReview.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(path);
                var machine = controller.layers[0].stateMachine;
                var idle = machine.AddState("Idle"); idle.motion = clips.Single(c => c.name == "Idle");
                var greet = machine.AddState("Greet"); greet.motion = clips.Single(c => c.name == "Greet");
                machine.defaultState = idle;
                controller.AddParameter("Greet", AnimatorControllerParameterType.Trigger);
                var enter = idle.AddTransition(greet); enter.hasExitTime = false; enter.duration = .15f;
                enter.AddCondition(AnimatorConditionMode.If, 0, "Greet");
                var leave = greet.AddTransition(idle); leave.hasExitTime = true; leave.exitTime = 1; leave.duration = .15f;
            }
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            Verify(study, hero, false);
            Check(EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), Scene, true), "Save failed.");
        }
        EditorSceneManager.OpenScene(Scene);
        var candidate = GameObject.Find("ReviewHeroV6");
        // Upgrade only this newly generated review candidate, preserving all prior town scenes.
        if (candidate.transform.localPosition == new Vector3(2.8f, -2.025f, 3f))
        { candidate.transform.localPosition = new Vector3(3.45f, -.95f, 2f); EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()); }
        var previewStudy = Object.FindFirstObjectByType<SeatedScalePrototype>();
        // Imported glTF faces +Z. Greet the workstation rather than the rear gallery.
        var towardWorkstation = previewStudy.PivotLocal - candidate.transform.localPosition;
        towardWorkstation.y = 0;
        candidate.transform.localRotation = Quaternion.LookRotation(towardWorkstation, Vector3.up);
        Check(EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene()), "Save hero orientation failed.");
        Verify(previewStudy, candidate, false);
        stage = settled = 0; lastFrame = -1; greeted = returned = false;
        SessionState.SetBool("HeroReviewRunning", true);
        EditorApplication.EnterPlaymode();
        Debug.Log("HERO V6 STRUCTURE PASS; awaiting advancing Play Mode evidence.");
    }
    static void Verify(SeatedScalePrototype study, GameObject hero, bool capture)
    {
        Check(hero != null && hero.transform.parent == study.cityRoot, "Hero must share CityRoot.");
        Check(study.FocusWorkstation(), "Missing workstation."); study.ResetTask();
        var skins = hero.GetComponentsInChildren<SkinnedMeshRenderer>();
        Check(skins.Length == 1, "Expected one skinned hero mesh.");
        var skin = skins[0];
        Debug.Log("Hero mesh bounds: " + skin.localBounds);
        Check(skin.sharedMesh.triangles.Length / 3 == 17408 && skin.bones.Length == 20, "Mesh/rig mismatch.");
        Check(skin.sharedMaterials.Length == 9, "Material slots missing.");
        foreach (var m in skin.sharedMaterials) Check(m != null && m.shader.isSupported && m.shader.name != "Hidden/InternalErrorShader", "Unsupported material.");
        var clips = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().Where(c => c.name == "Idle" || c.name == "Greet").ToArray();
        Check(clips.Length == 2, "Missing animations.");
        var animator = hero.GetComponentInChildren<Animator>();
        Check(animator.runtimeAnimatorController != null && !animator.applyRootMotion, "Invalid controller.");
        var local = hero.transform.localPosition; var eye = study.view.transform.localToWorldMatrix;
        foreach (var clip in clips)
        {
            Check(clip.length > 0, "Empty clip."); clip.SampleAnimation(animator.gameObject, 0);
            var start = skin.bones.Select(b => b.localRotation).ToArray(); bool moved = false;
            foreach (float t in new[] { .25f, .5f, .75f, 1f })
            {
                clip.SampleAnimation(animator.gameObject, t * clip.length);
                moved |= skin.bones.Where((b, i) => Quaternion.Angle(b.localRotation, start[i]) > .01f).Any();
                Check(Vector3.Distance(local, hero.transform.localPosition) < .00001f, "Clip moved placement.");
            }
            Check(moved, "Clip does not drive bones: " + clip.name);
        }
        foreach (float scale in new[] { .024f, .058f, .14f, .374f, 1f })
        {
            study.BeginScale(scale);
            for (int frame = 0; study.Moving && frame < 400; frame++)
            {
                study.Step(1f / 60);
                Check(study.view.transform.localToWorldMatrix == eye, "Eye moved.");
                Check(Vector3.Distance(study.cityRoot.TransformPoint(study.PivotLocal), study.anchor) < .00001f, "Pivot drift.");
                Check(hero.transform.localPosition == local && hero.transform.localScale == Vector3.one, "Hero scale detached.");
            }
            Check(!study.Moving, "Transition did not finish.");
            if (capture) CapturePose(skin, study.view, "town-" + Mathf.RoundToInt(scale * 1000));
        }
        Check(study.BeginGrip(study.grip.position), "Grip failed.");
        study.MoveGrip(study.cityRoot.TransformPoint(study.PivotLocal + Vector3.right * .06f)); study.ReleaseGrip(true);
        Check(study.Seated && Mathf.Abs(study.Slide - .06f) < .00001f, "Rail regression.");
        if (capture)
        {
            var go = new GameObject("Temporary hero detail camera");
            try
            {
                var camera = go.AddComponent<Camera>(); camera.CopyFrom(study.view);
                camera.transform.position = hero.transform.position + new Vector3(-.6f, 1.05f, -2.6f);
                camera.transform.LookAt(hero.transform.position + Vector3.up * .95f);
                foreach (var clip in clips) foreach (float t in new[] { 0f, .25f, .5f, .75f })
                { clip.SampleAnimation(animator.gameObject, t * clip.length); CapturePose(skin, camera, clip.name + "-" + Mathf.RoundToInt(t * 100)); }
            }
            finally { Object.DestroyImmediate(go); }
        }
        clips.Single(c => c.name == "Idle").SampleAnimation(animator.gameObject, 0);
        study.ResetTask();
    }
    static int stage, lastFrame = -1, settled;
    static float stageTime;
    static bool greeted, returned;
    static Camera detail;
    static Vector3 eyePosition;
    static Quaternion eyeRotation;
    static readonly float[] ReviewScales = { .024f, .058f, .14f, .374f, 1f };
    [InitializeOnLoadMethod]
    static void ResumeReview()
    {
        EditorApplication.update -= ReviewFrame;
        EditorApplication.update += ReviewFrame;
    }
    static void ReviewFrame()
    {
        if (!SessionState.GetBool("HeroReviewRunning", false) || !EditorApplication.isPlaying
            || EditorApplication.isPaused || Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        try
        {
            var study = Object.FindFirstObjectByType<SeatedScalePrototype>();
            var hero = GameObject.Find("ReviewHeroV6");
            var skin = hero.GetComponentInChildren<SkinnedMeshRenderer>();
            var animator = hero.GetComponentInChildren<Animator>();
            if (stage == 0)
            {
                // Deterministic review stepping only; preserve runtime focus policy.
                study.enabled = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                skin.updateWhenOffscreen = true;
                eyePosition = study.view.transform.position; eyeRotation = study.view.transform.rotation;
                study.BeginScale(ReviewScales[0]); stage = 1;
                return;
            }
            Check(study.view.transform.position == eyePosition && study.view.transform.rotation == eyeRotation, "Play eye moved.");
            Check(Vector3.Distance(study.cityRoot.TransformPoint(study.PivotLocal), study.anchor) < .00001f, "Play pivot drift.");
            if (stage <= ReviewScales.Length)
            {
                if (study.Moving) { study.Step(1f / 60f); settled = 0; return; }
                if (++settled < 5) return;
                CapturePose(skin, study.view, "town-" + Mathf.RoundToInt(ReviewScales[stage-1] * 1000));
                settled = 0; stage++;
                if (stage <= ReviewScales.Length) study.BeginScale(ReviewScales[stage-1]);
                else
                {
                    detail = new GameObject("Temporary runtime detail camera").AddComponent<Camera>();
                    detail.CopyFrom(study.view);
                    detail.transform.position = hero.transform.position + new Vector3(-.6f, 1.05f, -2.6f);
                    detail.transform.LookAt(hero.transform.position + Vector3.up * .95f);
                    CapturePose(skin, detail, "Idle-before");
                    animator.SetTrigger("Greet"); stageTime = Time.time;
                }
                return;
            }
            var state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName("Greet")) greeted = true;
            if (greeted && state.IsName("Idle") && !animator.IsInTransition(0)) returned = true;
            if (++settled % 15 == 0)
            {
                Debug.Log($"HERO PLAY frame={Time.frameCount} time={Time.time:F3} state={state.shortNameHash} normalized={state.normalizedTime:F3}");
                CapturePose(skin, detail, "motion-" + settled.ToString("D4"));
            }
            if (returned)
            {
                CapturePose(skin, detail, "Idle-returned");
                Debug.Log("HERO PLAY PASS: advancing native skin, five scales, fixed eye/pivot, trigger Idle-Greet-Idle. Desktop evidence only.");
                SessionState.SetBool("HeroReviewRunning", false);
                EditorApplication.Exit(0);
            }
            Check(Time.time - stageTime < 15, "Idle-Greet-Idle transition timed out.");
        }
        catch (Exception e)
        {
            Debug.LogException(e); SessionState.SetBool("HeroReviewRunning", false); EditorApplication.Exit(1);
        }
    }
    // Measure evaluated geometry after real Play Mode frames; render the native skin.
    // No parented snapshot and no second application of CityRoot scale.
    static void CapturePose(SkinnedMeshRenderer skin, Camera camera, string name)
    {
        Check(Application.isPlaying, "Pose capture requires advancing Play Mode.");
        var mesh = new Mesh();
        try
        {
            skin.BakeMesh(mesh, false);
            // Imported root-bone BakeMesh output already includes the uniform town scale.
            float height = mesh.bounds.size.y;
            float scale = skin.transform.lossyScale.y;
            Debug.Log($"HERO POSE {name} frame={Time.frameCount} bakedWorldHeight={height:F6} unscaledEquiv={height / scale:F6} scale={scale:F6}");
            Check(height > 1.5f * scale && height < 2.1f * scale, "Evaluated hero world height invalid.");
            Capture(camera, name);
        }
        finally { Object.DestroyImmediate(mesh); }
    }
    static void Capture(Camera camera, string name)
    {
        Directory.CreateDirectory(Evidence);
        var old = camera.targetTexture; var active = RenderTexture.active; bool async = ShaderUtil.allowAsyncCompilation;
        var target = new RenderTexture(1280, 720, 24); var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            ShaderUtil.allowAsyncCompilation = false; camera.targetTexture = target; camera.Render(); camera.Render();
            RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); pixels.Apply();
            File.WriteAllBytes(Path.Combine(Evidence, name + ".png"), pixels.EncodeToPNG());
        }
        finally
        { camera.targetTexture = old; RenderTexture.active = active; ShaderUtil.allowAsyncCompilation = async; Object.DestroyImmediate(pixels); target.Release(); Object.DestroyImmediate(target); }
    }
}
