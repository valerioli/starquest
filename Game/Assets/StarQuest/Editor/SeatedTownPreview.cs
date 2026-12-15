using System;
using System.IO;
using StarQuest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class SeatedTownPreview
{
    const string Study = "Assets/StarQuest/SeatedScaleStudy";
    const string PrimitiveScene = Study + "/SeatedScale.unity";
    // Round 23 independently accepted V18 for this isolated Editor preview only.
    const int ReviewedCoreVersion = 18;
    static float TabletopScale, IntermediateScale, ExpectedWidth;

    [Serializable] sealed class TownManifest
    {
        public string asset;
        public TownBounds actual_bounds_m;
        public TownStops recommended_scale_stops;
    }
    [Serializable] sealed class TownBounds { public float[] size; }
    [Serializable] sealed class TownStops
    {
        public float tabletop_overview, intermediate_cutaway, full_workstation;
        public float tabletop_width_m_at_recommended, tabletop_width_m_at_0045;
        public float full_scale_grip_travel_m;
    }

    static void ReadScaleManifest(string source, int version)
    {
        var manifest = JsonUtility.FromJson<TownManifest>(File.ReadAllText(Path.Combine(Path.GetDirectoryName(source), "manifest.json")));
        Check(manifest != null && manifest.asset == $"seated_town_core_v{version}", "Manifest asset/version mismatch.");
        var stops = manifest.recommended_scale_stops;
        var size = manifest.actual_bounds_m?.size;
        Check(stops != null && size != null && size.Length == 3, "Manifest bounds or scale stops missing.");
        foreach (float dimension in size)
            Check(!float.IsNaN(dimension) && !float.IsInfinity(dimension) && dimension > 0, "Invalid manifest dimension.");
        Check(stops.tabletop_overview >= .001f && stops.intermediate_cutaway >= stops.tabletop_overview + .01f &&
            stops.intermediate_cutaway <= .99f && stops.full_workstation == 1f, "Invalid ordered manifest scale stops.");
        bool legacy = version >= 2 && version <= 6;
        // Legacy exports omit travel; BindTown and Verify still check the actual rail.
        Check((legacy && stops.full_scale_grip_travel_m == 0f) || Mathf.Abs(stops.full_scale_grip_travel_m - .06f) < .00001f, "Manifest must retain six-centimetre travel.");
        float declaredWidth = legacy ? stops.tabletop_width_m_at_0045 : stops.tabletop_width_m_at_recommended;
        Check(!legacy || Mathf.Abs(stops.tabletop_overview - .045f) < .000001f, "Legacy width requires the authored .045 scale.");
        ExpectedWidth = size[0] * stops.tabletop_overview;
        Check(ExpectedWidth >= .95f && ExpectedWidth <= 1.05f &&
            Mathf.Abs(ExpectedWidth - declaredWidth) < .001f, "Manifest tabletop width does not fit the table.");
        TabletopScale = stops.tabletop_overview;
        IntermediateScale = stops.intermediate_cutaway;
    }

    [MenuItem("StarQuest/Create isolated town preview")]
    public static void CreateAndVerify()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var args = Environment.GetCommandLineArgs();
        int version = ReviewedCoreVersion;
        int versionOption = Array.IndexOf(args, "-townVersion");
        if (versionOption >= 0)
        {
            Check(versionOption + 1 < args.Length && int.TryParse(args[versionOption + 1], out version) && version >= 2,
                "Supply a numbered core export with -townVersion.");
        }
        string previewName = version == 2 ? "TownPreview" : $"TownPreviewV{version}";
        string previewFolder = Study + "/" + previewName;
        string townScene = previewFolder + "/SeatedTown.unity";
        string assetName = $"seated_town_core_v{version}.glb";
        string assetPath = previewFolder + "/" + assetName;
        string source = Path.GetFullPath(Path.Combine(Application.dataPath, $"../../Art/Working/SeatedTown/core-v{version}", assetName));
        ReadScaleManifest(source, version);
        if (!File.Exists(source)) throw new FileNotFoundException("The reviewed town GLB is required.", source);
        if (!AssetDatabase.IsValidFolder(previewFolder)) AssetDatabase.CreateFolder(Study, previewName);
        TownExportCopy.Ensure(source, assetPath);
        // Also retry imports interrupted after the verified file was committed.
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(townScene) == null) CreateScene(townScene, assetPath);
        EditorSceneManager.OpenScene(townScene);
        Verify(Object.FindFirstObjectByType<SeatedScalePrototype>());
    }

    static void CreateScene(string townScene, string assetPath)
    {
        var imported = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        Check(imported != null, "The town GLB did not import as a GameObject.");
        string draft = AssetDatabase.GenerateUniqueAssetPath(townScene.Replace(".unity", ".importing.unity"));
        Check(AssetDatabase.CopyAsset(PrimitiveScene, draft), "The town scene template could not be copied.");
        try
        {
            var scene = EditorSceneManager.OpenScene(draft);
            var study = Object.FindFirstObjectByType<SeatedScalePrototype>();
            Check(study != null, "The copied seated-scale study is missing.");
            BindTown(study, imported);
            Verify(study, capture: false);
            Check(EditorSceneManager.SaveScene(scene), "The preview draft could not be saved.");
            string moveError = AssetDatabase.MoveAsset(draft, townScene);
            Check(string.IsNullOrEmpty(moveError), "The verified town scene could not be placed. " + moveError);
        }
        finally
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(draft) != null)
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset(draft);
            }
        }
    }

    static void BindTown(SeatedScalePrototype study, GameObject imported)
    {
        var previewModel = Object.Instantiate(imported);
        var root = study.cityRoot;
        var modelRoot = Array.Find(previewModel.GetComponentsInChildren<Transform>(true),
            t => t.Find("Repair_Grip") != null && t.Find("Seat") != null);
        Check(modelRoot != null, "The imported town is missing CityRoot.");

        // The GLB importer reverses X. Rotate the authored town forward into the
        // seated Unity rig so its modeled positive-X rail still seats on the right.
        root.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        root.localScale = Vector3.one;
        while (root.childCount > 0) Object.DestroyImmediate(root.GetChild(0).gameObject);
        modelRoot.SetParent(root, false);
        modelRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 180, 0));
        while (modelRoot.childCount > 0) modelRoot.GetChild(0).SetParent(root, true);
        if (modelRoot.gameObject != previewModel) Object.DestroyImmediate(modelRoot.gameObject);
        Object.DestroyImmediate(previewModel);

        study.grip = root.Find("Repair_Grip");
        study.seatVisual = root.Find("Seat")?.GetComponent<Renderer>();
        Check(study.grip != null && study.seatVisual != null, "The imported rail grip or seat is missing.");
        Check(Mathf.Abs(study.seatVisual.transform.localPosition.x - study.grip.localPosition.x - .06f) < .001f,
            "The imported seat is not six centimetres along the right-hand rail.");
        var options = new SerializedObject(study);
        options.FindProperty("tabletopScale").floatValue = TabletopScale;
        options.FindProperty("intermediateScale").floatValue = IntermediateScale;
        options.ApplyModifiedPropertiesWithoutUndo();
        study.name = "Seated Town study";
        study.view.fieldOfView = 52f;
        study.view.transform.LookAt(study.anchor + new Vector3(.03f, -.10f, .85f));
        Check(study.FocusWorkstation(), "Could not bind the imported grip.");
    }

    static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    static void Verify(SeatedScalePrototype study, bool capture = true)
    {
        Check(study != null && study.FocusWorkstation(), "The town study rail could not be initialized.");
        study.ResetTask();
        var renderers = study.cityRoot.GetComponentsInChildren<MeshRenderer>();
        Check(renderers.Length >= 12, "The town imported too few meshes.");
        var materials = new System.Collections.Generic.HashSet<Material>();
        var footprint = renderers[0].bounds;
        foreach (var renderer in renderers)
        {
            var slots = renderer.sharedMaterials;
            Check(slots.Length > 0, "No material slots on " + renderer.name);
            foreach (var material in slots)
            {
                Check(material != null && material.shader != null && material.shader.isSupported &&
                    material.shader.name != "Hidden/InternalErrorShader", "Invalid shader or material on " + renderer.name);
                materials.Add(material);
            }
            footprint.Encapsulate(renderer.bounds);
        }
        Check(materials.Count >= 12, "The material palette did not survive Unity import.");
        Check(Mathf.Abs(footprint.size.x - ExpectedWidth) < .01f, "The actual Unity tabletop mesh is not about one metre wide.");

        var eyePose = study.view.transform.localToWorldMatrix;
        foreach (float scale in new[] { IntermediateScale, 1f, TabletopScale })
        {
            study.CycleScale();
            for (int frame = 0; study.Moving && frame < 300; frame++)
            {
                study.Step(1f / 60);
                Check(study.view.transform.localToWorldMatrix == eyePose, "The imported town moved the eye pose.");
                Check(Vector3.Distance(study.cityRoot.TransformPoint(study.PivotLocal), study.anchor) < .00001f,
                    "The imported town drifted away from its grip anchor.");
            }
            Check(!study.Moving && Mathf.Abs(study.cityRoot.localScale.x - scale) < .00001f, "The imported town missed a scale stop.");
        }
        study.SetScale(1);
        Check(study.BeginGrip(study.grip.position), "The imported grip was not interactable at full scale.");
        study.MoveGrip(study.cityRoot.TransformPoint(study.PivotLocal + Vector3.right * .06f));
        study.ReleaseGrip(true);
        Check(study.Seated && Mathf.Abs(study.Slide - .06f) < .00001f, "The imported grip did not seat at six centimetres.");
        study.ResetTask();

        var args = Environment.GetCommandLineArgs();
        int captureOption = Array.IndexOf(args, "-townCaptures");
        if (capture && captureOption >= 0 && captureOption + 1 < args.Length) Capture(study, args[captureOption + 1]);
        study.ResetTask();
        Debug.Log($"TOWN GLB STUDY PASS: {renderers.Length} meshes, {materials.Count} supported materials, {footprint.size.x:F3} m actual tabletop width, fixed eye and pivot through the configured cycle, six-centimetre authored grip. Editor evidence only.");
    }

    static float LogScale(float from, float to, float t) => Mathf.Exp(Mathf.Lerp(Mathf.Log(from), Mathf.Log(to), t));

    static void Capture(SeatedScalePrototype study, string folder)
    {
        Directory.CreateDirectory(folder);
        var originalTarget = study.view.targetTexture;
        var originalActive = RenderTexture.active;
        bool originalAsyncCompilation = ShaderUtil.allowAsyncCompilation;
        var target = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
        var screenshot = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            study.view.targetTexture = target;
            foreach (float scale in new[] { TabletopScale, LogScale(TabletopScale, IntermediateScale, 1f / 3), LogScale(TabletopScale, IntermediateScale, 2f / 3), IntermediateScale, LogScale(IntermediateScale, 1f, 1f / 3), LogScale(IntermediateScale, 1f, 2f / 3), 1f })
            {
                study.SetScale(scale);
                // Prime render state for the new scale before reading the evidence frame.
                study.view.Render();
                study.view.Render();
                RenderTexture.active = target;
                screenshot.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                screenshot.Apply();
                File.WriteAllBytes(Path.Combine(folder, $"town-{Mathf.RoundToInt(scale * 1000):0000}.png"), screenshot.EncodeToPNG());
            }
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = originalAsyncCompilation;
            study.view.targetTexture = originalTarget;
            RenderTexture.active = originalActive;
            Object.DestroyImmediate(screenshot);
            target.Release();
            Object.DestroyImmediate(target);
        }
    }
}
