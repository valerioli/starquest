using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StarQuest;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class MillInteriorScene
{
    private const string AssetFolder = "Assets/StarQuest/GeneratedInterior";
    private const string ModelPath = AssetFolder + "/MillInterior.fbx";
    private const string ScenePath = AssetFolder + "/MillInterior.unity";

    [Serializable]
    private sealed class MaterialSet
    {
        public Surface[] materials;
        public MaterialBinding[] bindings;
    }

    [Serializable]
    private sealed class Surface
    {
        public string name, baseMap, normalMap;
        public float[] baseColor, emissionColor;
        public float metallic, smoothness, emissionStrength;
    }

    [Serializable]
    private sealed class MaterialBinding
    {
        public string objectName;
        public string[] slots;
    }

    [MenuItem("StarQuest/Open Enclosed Mill Interior")]
    public static void Open()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            return;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            BuildAndVerify();
        else
            EditorSceneManager.OpenScene(ScenePath);
    }

    public static void BuildWindows() => BuildCampaign(BuildTarget.StandaloneWindows64);

    public static void RebuildWindows()
    {
        BuildAndVerify();
        BuildWindows();
    }

    public static void BuildAndroid() => BuildAndroid(rebuildScene: true);

    public static void BuildAndroidPlayer() => BuildAndroid(rebuildScene: false);

    private static void BuildAndroid(bool rebuildScene)
    {
#if UNITY_ANDROID
        var settings = ByteDance.PICO.XR.PXR_Settings.GetSettings();
        if (settings == null || settings.appMode != ByteDance.PICO.XR.PXR_Settings.AppMode.XR
            || ByteDance.PICO.XR.PXR_ProjectSetting.GetProjectConfig().isSpatialAdapter)
            throw new BuildFailedException("Set PICO App Mode to XR before building the campaign.");
#endif
        bool bundle = EditorUserBuildSettings.buildAppBundle;
        bool export = EditorUserBuildSettings.exportAsGoogleAndroidProject;
        // The XR campaign renders with Unity; the Spatial adapter's exported scene copy is unused there
        // and would add ~89 MB to the APK. Park it outside Assets for the build and always put it back.
        const string spatialExport = "Assets/StreamingAssets/SpatialAdapterExport";
        string parked = Path.GetFullPath("SpatialAdapterExport.parked");
        bool moved = false;
        try
        {
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            if (rebuildScene)
                BuildAndVerify();
            if (Directory.Exists(spatialExport))
            {
                if (Directory.Exists(parked))
                    throw new BuildFailedException($"Restore {parked} to {spatialExport} before building.");
                Directory.Move(spatialExport, parked);
                if (File.Exists(spatialExport + ".meta"))
                    File.Move(spatialExport + ".meta", parked + ".meta");
                moved = true;
                AssetDatabase.Refresh();
            }
            BuildCampaign(BuildTarget.Android);
        }
        finally
        {
            if (moved)
            {
                Directory.Move(parked, spatialExport);
                if (File.Exists(parked + ".meta"))
                    File.Move(parked + ".meta", spatialExport + ".meta");
                AssetDatabase.Refresh();
            }
            EditorUserBuildSettings.buildAppBundle = bundle;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = export;
        }
    }

#if UNITY_ANDROID
    public static void ConfigureAndroidXR() => ConfigurePicoXR(handsOnly: false);

    internal static void ConfigureSpaceProHands() => ConfigurePicoXR(handsOnly: true);

    public static void BuildAndroidHands()
    {
        ConfigurePicoXR(handsOnly: true);
        EditorSceneManager.OpenScene(ScenePath);
        var walker = Object.FindFirstObjectByType<MillInteriorWalkthrough>(FindObjectsInactive.Include);
        if (walker == null)
            throw new BuildFailedException("The campaign scene is missing its walkthrough.");
        walker.VerifyComfortRoute();
        VerifyMandarinMedia();
        var hands = Object.FindFirstObjectByType<MillHandsOn>(FindObjectsInactive.Include);
        if (hands == null)
            throw new BuildFailedException("The campaign scene is missing its tabletop hands-on interactions.");
        hands.VerifyBridgeFit();
        var story = Object.FindFirstObjectByType<MillInteriorStory>(FindObjectsInactive.Include);
        if (story == null || !story.VerifyFallenBridgeSupport())
            throw new BuildFailedException("The missing span does not have stable walkable support below the bridge.");
        Debug.Log("STARQUEST BRIDGE: latch, withdrawal, low grip, replay reset and lower-floor support verified.");
        Debug.Log("STARQUEST COMFORT: authored landings validated against the campaign collision meshes.");
        BuildAndroid(rebuildScene: false);
    }

    private static void VerifyMandarinMedia()
    {
        var font = Resources.Load<Font>("StarQuestText/NotoSansSC-Regular");
        if (font == null || !font.HasCharacter('桥') || !font.HasCharacter('摘'))
            throw new BuildFailedException("The Simplified Chinese game font is missing required glyphs.");
        foreach (MillInteriorStory.Beat beat in Enum.GetValues(typeof(MillInteriorStory.Beat)))
            if (Resources.Load<AudioClip>($"StarQuestDialogue/{beat}") == null)
                throw new BuildFailedException($"Missing Mandarin dialogue for {beat}.");
        for (int shot = 1; shot <= 10; shot++)
        {
            var clip = Resources.Load<UnityEngine.Video.VideoClip>($"StarQuestCinematics/{shot:00}");
            if (clip == null || clip.audioTrackCount != 1)
                throw new BuildFailedException($"Missing cinema picture or Mandarin audio track for shot {shot:00}.");
        }
        Debug.Log("STARQUEST MEDIA: 19 campaign beats, 10 voiced films and the Simplified Chinese font verified.");
    }

    private static void ConfigurePicoXR(bool handsOnly)
    {
        const string manifest = "Assets/Plugins/Android/AndroidManifest.xml";
        if (File.Exists(manifest) && File.ReadAllText(manifest).Contains("SpatialAdapterPlayerActivity"))
            throw new BuildFailedException("Preserve the custom Spatial Android manifests outside Assets before switching to XR.");
        var settings = ByteDance.PICO.XR.PXR_Settings.GetSettings();
        if (settings == null)
            throw new BuildFailedException("The Android PICO loader requires its PXR settings asset.");
        settings.appMode = ByteDance.PICO.XR.PXR_Settings.AppMode.XR;
        EditorUtility.SetDirty(settings);
        var project = ByteDance.PICO.XR.PXR_ProjectSetting.GetProjectConfig();
        project.isSpatialAdapter = false;
        if (handsOnly)
        {
            project.handTracking = true;
            project.eyeTracking = true;
            project.handTrackingSupportType = ByteDance.PICO.XR.HandTrackingSupport.HandsOnly;
        }
        ByteDance.PICO.XR.PXR_ProjectSetting.SaveAssets();
        AssetDatabase.SaveAssets();
        ByteDance.PICO.XR.Editor.PXR_Utils.UpdateSDKSymbols();
    }
#endif

    private static void BuildCampaign(BuildTarget target)
    {
        string[] args = Environment.GetCommandLineArgs();
        int option = Array.IndexOf(args, "-buildOutput");
        if (option < 0 || option+1 == args.Length)
            throw new BuildFailedException("Supply -buildOutput with a campaign player path.");
        if (target == BuildTarget.StandaloneWindows64)
        {
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
        }
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[]{ScenePath},
            target = target,
            locationPathName = Path.GetFullPath(args[option+1]),
            options = BuildOptions.CompressWithLz4HC,
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"{target} campaign build ended with {report.summary.result}.");
    }

    // Review captures render with HDR so bloom and tonemapping match the desktop player; the project setting
    // is restored afterwards (the headset runtime chooses its own).
    public static void BuildAndVerify()
    {
        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        bool hdr = pipeline != null && pipeline.supportsHDR;
        if (pipeline != null)
            pipeline.supportsHDR = true;
        try
        {
            BuildAndVerifyScene();
        }
        finally
        {
            if (pipeline != null)
                pipeline.supportsHDR = hdr;
        }
    }

    private static void BuildAndVerifyScene()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        if (prefab == null)
            throw new BuildFailedException("Export the enclosed mill with Art/export_unity_interior.py first.");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var city = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        PrefabUtility.UnpackPrefabInstance(city, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
        city.name = "Enclosed mill city";
        var parts = city.GetComponentsInChildren<Transform>(true);
        Transform Find(string name) => parts.Single(part => part.name == name);
        int homes = parts.Count(part => part.name.StartsWith("SQ_Home_", StringComparison.Ordinal)
            && part.GetComponent<MeshRenderer>() != null);
        if (homes != 66)
            throw new BuildFailedException($"Expected 66 separate British homes, got {homes}.");
        ApplyMaterials(city);
        DressStreetStair(city);

        foreach (var part in parts)
        {
            if (!part.name.StartsWith("SQ_Walk_", StringComparison.Ordinal) &&
                !part.name.StartsWith("SQ_Block_", StringComparison.Ordinal))
                continue;
            var filter = part.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                throw new BuildFailedException($"Missing collision mesh {part.name}");
            part.gameObject.layer = 2;
            part.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            part.GetComponent<Renderer>().enabled = false;
        }
        var visibleSurfaces = city.GetComponentsInChildren<MeshRenderer>(true).Where(renderer => renderer.enabled).ToArray();
        foreach (var renderer in visibleSurfaces)
        {
            if (renderer.sharedMaterials.Length == 0 || renderer.sharedMaterials.Any(material =>
                    material == null || material.shader == null || !material.shader.isSupported))
                throw new BuildFailedException($"Missing supported realtime material on {renderer.name}.");
        }
        Debug.Log($"STARQUEST SURFACES VERIFIED: {visibleSurfaces.Length} renderable city meshes have supported materials.");

        GameObject Group(string name, params string[] members)
        {
            var group = new GameObject(name);
            foreach (var member in members)
                Find(member).SetParent(group.transform, true);
            return group;
        }
        var repair = new GameObject("Transmission bridge repair").AddComponent<MillBridgeRepair>();
        repair.Configure(Group("Removable span visuals", "SQ_Vis_RemovableDeck", "SQ_Vis_RemovableRails"),
            Find("SQ_Walk_RemovableSpan").gameObject,
            Group("West gap barrier", "SQ_Vis_GuardWest", "SQ_Block_GuardWest"),
            Group("East gap barrier", "SQ_Vis_GuardEast", "SQ_Block_GuardEast"));

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.63f, .65f, .69f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = .020f;
        RenderSettings.fogColor = new Color(.18f, .235f, .28f);
        var daylight = new GameObject("High window light", typeof(Light)).GetComponent<Light>();
        daylight.type = LightType.Directional;
        daylight.color = new Color(.89f, .94f, 1f);
        daylight.intensity = 1.85f;
        daylight.shadows = LightShadows.Soft;
        daylight.shadowStrength = .75f;
        daylight.shadowBias = .06f;
        daylight.shadowNormalBias = .32f;
        daylight.transform.rotation = Quaternion.Euler(48f, -34f, 0f);
        RenderSettings.sun = daylight;
        var reflectedLight = new GameObject("Warm workshop bounce", typeof(Light)).GetComponent<Light>();
        reflectedLight.type = LightType.Directional;
        reflectedLight.color = new Color(1f, .89f, .74f);
        reflectedLight.intensity = .86f;
        reflectedLight.transform.rotation = Quaternion.Euler(21f, 154f, 0f);
        var lantern = new Color(1f, .69f, .42f);
        var window = new Color(.57f, .73f, 1f);
        AddPracticalLight(Find("SQ_Light_QuayWest"), lantern, 3.0f, 6.1f);
        AddPracticalLight(Find("SQ_Light_QuayEast"), window, 2.6f, 6.5f);
        AddPracticalLight(Find("SQ_Light_Stair"), lantern, 3.25f, 5.5f);
        AddPracticalLight(Find("SQ_Light_Drive"), lantern, 3.9f, 5.4f);
        AddPracticalLight(Find("SQ_Light_ClockAmber"), lantern, 3.55f, 4.4f);
        AddPracticalLight(Find("SQ_Light_ClockFill"), window, 1.8f, 3.7f);
        bool finish = Array.IndexOf(Environment.GetCommandLineArgs(), "-starquestNoFinish") < 0;
        if (finish)
            MillQuaySurfaces.Apply(city, Find);
        PolishCanal(city, Find, lantern);
        if (finish)
            MillInteriorFinish.Apply(city, Find);

        Debug.Log("STARQUEST BRIDGE REBUILD: " + MillBridgeRebuild.Apply(city, Find));
        Debug.Log("STARQUEST HOUSES: " + MillStoryStages.RebuildInteriorHouses(city, Find));
        Debug.Log("STARQUEST FACADES: " + MillStoryStages.RebuildGrandFacades(city, Find));
        if (finish)
        {
            MillInteriorFinish.RemoveDetachedPipePieces(city);
            var wash = new GameObject("Skylight on the first stone bridge", typeof(Light)).GetComponent<Light>();
            wash.transform.SetParent(city.transform, true);
            Vector3 crown = Find("SQ_Probe_Stone1Crown").position;
            Vector3 east = Vector3.ProjectOnPlane(Find("SQ_Probe_Stone1East").position - crown, Vector3.up).normalized;
            wash.transform.position = crown + east*1.7f + Vector3.up*8.6f;
            wash.transform.rotation = Quaternion.LookRotation(crown + east*2.65f - wash.transform.position, Vector3.forward);
            wash.type = LightType.Spot;
            wash.color = new Color(.66f,.78f,1f);
            wash.range = 13.5f;
            wash.spotAngle = 60f;
            wash.innerSpotAngle = 28f;
            wash.intensity = 5f;
        }
        MillRouteSafety.Apply(city, Find);
        if (finish)
            Debug.Log($"STARQUEST PIPE FINISH: {MillInteriorFinish.FinishVisiblePipes(city)} flanges on visible pipe runs.");
        var start = Find("SQ_Spawn");
        var toward = Find("SQ_Look");
        var player = new GameObject("Interior desktop walkthrough", typeof(CharacterController));
        var control = player.GetComponent<CharacterController>();
        control.radius = .21f;
        control.height = 1.61f;
        control.center = Vector3.up * .805f;
        control.stepOffset = .27f;
        control.slopeLimit = 55;
        player.transform.SetPositionAndRotation(start.position, Quaternion.LookRotation(
            Vector3.ProjectOnPlane(toward.position - start.position, Vector3.up)));

        var camera = new GameObject("Player camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        camera.tag = "MainCamera";
        camera.transform.SetParent(player.transform, false);
        camera.transform.localPosition = Vector3.up * 1.53f;
        camera.nearClipPlane = .045f;
        camera.farClipPlane = 110f;
        camera.fieldOfView = 66f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = RenderSettings.fogColor;
        var lever = Find("SQ_Path_RepairEast");
        var walker = player.AddComponent<MillInteriorWalkthrough>();
        walker.Configure(camera, start, toward, repair, lever);

        VerifyWalk(control, new[]
        {
            Find("SQ_Probe_Stone1East"), Find("SQ_Probe_Stone1Crown"), Find("SQ_Probe_Stone1WestCrest"),
            Find("SQ_Probe_Stone1West"), Find("SQ_Path_WestAisle"), Find("SQ_Path_WestAisleEnd"),
            Find("SQ_Path_WestStairFoot"), Find("SQ_Path_WestStairTurnEast"),
            Find("SQ_Path_WestStairTurnWest"), Find("SQ_Path_WestStairTop"),
            Find("SQ_Probe_Inspection"), Find("SQ_Path_RepairWest"),
        }, position => VerifyBridgeGuard(control, position, Find("SQ_Probe_Bridge").position));
        VerifyWalk(control, new[]
        {
            Find("SQ_Probe_Street"), Find("SQ_Probe_Stair"), Find("SQ_Probe_Landing"),
            Find("SQ_Probe_Turn"), Find("SQ_PathBridgeTurn"), lever,
        }, position => VerifyBridgeGuard(control, position, Find("SQ_Probe_Bridge").position));
        repair.SetInstalled(true);
        Physics.SyncTransforms();
        var probes = parts.Where(part => part.name.StartsWith("SQ_Probe_", StringComparison.Ordinal)).ToArray();
        if (probes.Length != 15)
            throw new BuildFailedException($"Expected 15 floor probes, got {probes.Length}.");
        foreach (var probe in probes)
        {
            if (!Physics.Raycast(probe.position + Vector3.up * .37f, Vector3.down, out var hit, .61f, 1 << 2)
                || !hit.collider.name.StartsWith("SQ_Walk_", StringComparison.Ordinal)
                || Mathf.Abs(hit.point.y - probe.position.y) > .12f)
                throw new BuildFailedException($"Walkable floor probe failed at {probe.name} ({probe.position}).");
        }
        VerifyWalk(control, new[]
        {
            Find("SQ_Probe_Stone1East"), Find("SQ_Probe_Stone1Crown"), Find("SQ_Probe_Stone1WestCrest"),
            Find("SQ_Probe_Stone1West"), Find("SQ_Path_WestQuay1"), Find("SQ_Path_WestQuay2"),
            Find("SQ_Probe_Stone2West"), Find("SQ_Probe_Stone2WestCrest"), Find("SQ_Probe_Stone2Crown"),
            Find("SQ_Probe_Stone2East"), Find("SQ_Probe_Stone2Crown"), Find("SQ_Probe_Stone2WestCrest"),
            Find("SQ_Probe_Stone2West"), Find("SQ_Path_WestQuay2"), Find("SQ_Path_WestQuay1"),
            Find("SQ_Probe_Stone1West"), Find("SQ_Probe_Stone1WestCrest"), Find("SQ_Probe_Stone1Crown"),
            Find("SQ_Probe_Stone1East"),
            Find("SQ_Probe_Street"), Find("SQ_Probe_Stair"), Find("SQ_Probe_Landing"),
            Find("SQ_Probe_Turn"), Find("SQ_PathBridgeTurn"), Find("SQ_Probe_Bridge"),
            Find("SQ_Probe_Inspection"), Find("SQ_Probe_Bridge"), Find("SQ_PathBridgeTurn"),
            Find("SQ_Probe_Turn"), Find("SQ_Probe_Clockroom"),
        });
        repair.SetInstalled(false);
        Physics.SyncTransforms();
        MillRouteSafety.Verify(control, city, Find);
        Debug.Log($"STARQUEST INTERIOR READY: {homes} British homes, {probes.Length} floor probes, {city.GetComponentsInChildren<MeshRenderer>().Length} renderers");

        var args = Environment.GetCommandLineArgs();
        int capture = Array.IndexOf(args, "-starquestInteriorCapture");
        if (capture >= 0 && capture + 1 < args.Length)
        {
            string path = args[capture + 1];
            Capture(camera, Find("SQ_View_Street").position, Find("SQ_ViewTarget_Street").position, path);
            foreach (string angle in new[] { "Bridge", "District", "Clockroom" })
            {
                string extra = Path.Combine(Path.GetDirectoryName(path) ?? "",
                    $"{Path.GetFileNameWithoutExtension(path)}-{angle}.png");
                Capture(camera, Find($"SQ_View_{angle}").position, Find($"SQ_ViewTarget_{angle}").position, extra);
            }
            string folder = Path.GetDirectoryName(path) ?? "";
            Capture(camera, Find("SQ_View_Repair").position, Find("SQ_ViewTarget_Repair").position,
                Path.Combine(folder, "Mill-Bridge-Closed.png"));
            repair.SetInstalled(true);
            try
            {
                Capture(camera, Find("SQ_View_Repair").position, Find("SQ_ViewTarget_Repair").position,
                    Path.Combine(folder, "Mill-Bridge-Restored.png"));
            }
            finally
            {
                repair.SetInstalled(false);
            }
        }
        var story = MillStoryStages.Assemble(city, parts, walker, repair, camera);
        Debug.Log("STARQUEST SPEAKERS: " + MillRouteSafety.ClearSpeakers());
        Debug.Log("STARQUEST RESIDENTS: " + MillStoryStages.BuildCityResidents(city, story, Find));
        story.gameObject.AddComponent<MillSpokenDialogue>().Configure(story, camera);
        string campaignImages = capture >= 0 && capture + 1 < args.Length ? Path.GetDirectoryName(args[capture+1]) : null;
        if (campaignImages != null)
            LivedViews(camera, city, MillStoryStages.Table, Find, campaignImages);
        var restoreFlagAuthoring = MillAuditChecks.PreserveFlagAuthoring(story);
        VerifyCampaign(story, camera, campaignImages);
        int qualityCapture = Array.IndexOf(args, "-starquestQualityCapture");
        if (qualityCapture >= 0 && qualityCapture + 1 < args.Length)
        {
            string folder = args[qualityCapture + 1];
            Directory.CreateDirectory(folder);
            var table = MillStoryStages.Table;
            bool tableWasActive = table.activeSelf, cityWasActive = city.activeSelf;
            try
            {
                table.SetActive(false);
                city.SetActive(true);
                foreach (string angle in new[] { "District", "Street", "Clockroom" })
                    Capture(camera, Find($"SQ_View_{angle}").position, Find($"SQ_ViewTarget_{angle}").position,
                        Path.Combine(folder, $"{angle}-1080p.png"), 60, 1920, 1080);
                var stairEye = Find("SQ_Probe_Stair").position + Vector3.up * 1.53f;
                var landingEye = Find("SQ_Probe_Landing").position + Vector3.up * 1.53f;
                Capture(camera, stairEye, landingEye, Path.Combine(folder, "East-Stair-Ascent-1080p.png"), 66, 1920, 1080);
                Capture(camera, landingEye, stairEye, Path.Combine(folder, "East-Stair-Landing-1080p.png"), 66, 1920, 1080);
                foreach (var sign in city.GetComponentsInChildren<TextMesh>().Where(text => text.name is "CANAL TICKETS" or "CLOCK REPAIRS" or "MILL SUPPLY"))
                {
                    Vector3 focus = sign.transform.position - Vector3.up * .46f;
                    Vector3 eye = focus - sign.transform.forward * 2.6f + sign.transform.right * .45f;
                    eye.y = Find("SQ_Spawn").position.y + 1.53f;
                    Capture(camera, eye, focus, Path.Combine(folder, $"{sign.name.Replace(' ', '-')}-1080p.png"), 53, 1920, 1080);
                }
                Vector3 east = Vector3.ProjectOnPlane(Find("SQ_Probe_Stone1East").position -
                    Find("SQ_Probe_Stone1Crown").position, Vector3.up).normalized;
                story.ResetRun();
                MillAuditChecks.VerifyOpeningSpan(story);
                story.UseLamp(false);
                story.Interact(story.Target.position, .5f);
                story.UseLamp(false);
                story.TrySeatBridge(story.BridgeSeat.position);
                story.UseLamp(false);
                Vector3 span = Find("SQ_Probe_Bridge").position;
                foreach (var (side, sign) in new[] { ("West", -1f), ("East", 1f) })
                    Capture(camera, span + east * (3.7f * sign) + Vector3.up * 1.53f, span + Vector3.up * .5f,
                        Path.Combine(folder, $"Transmission-{side}-1080p.png"), 66, 1920, 1080);
                foreach (int bridgeNumber in new[] { 1, 2 })
                {
                    Vector3 centre = Find($"SQ_Probe_Stone{bridgeNumber}Crown").position;
                    foreach (var (side, sign) in new[] { ("West", -1f), ("East", 1f) })
                        Capture(camera, centre + east * (5.15f * sign) + Vector3.up * .8f, centre + Vector3.up * .1f,
                            Path.Combine(folder, $"Canal-{bridgeNumber}-{side}-1080p.png"), 64, 1920, 1080);
                }
                var resident = city.GetComponentsInChildren<MillRigWalker>().FirstOrDefault(r => r.name.StartsWith("Rafael", StringComparison.Ordinal));
                if (resident != null)
                {
                    Vector3 at = resident.transform.position;
                    Capture(camera, at + resident.transform.forward * 1.75f + east * .55f + Vector3.up * 1.28f,
                        at + Vector3.up * 1.1f, Path.Combine(folder, "Resident-1080p.png"), 44, 1920, 1080);
                }
            }
            finally
            {
                story.ResetRun();
                city.SetActive(cityWasActive);
                table.SetActive(tableWasActive);
            }
        }
        if (!string.IsNullOrEmpty(campaignImages))
        {
            // The same eye and target in the walkable city and inside the tabletop scale model.
            var table = MillStoryStages.Table;
            foreach (string angle in new[] { "District", "Bridge", "Street", "Clockroom" })
            {
                Vector3 eye = Find($"SQ_View_{angle}").position, target = Find($"SQ_ViewTarget_{angle}").position;
                table.SetActive(false);
                city.SetActive(true);
                Capture(camera, eye, target, Path.Combine(campaignImages, $"Compare-{angle}-1x.png"), 60);
                city.SetActive(false);
                table.SetActive(true);
                Vector3 Model(Vector3 point) => MillStoryStages.ScaleRoot.TransformPoint((point - MillStoryStages.ScaleCenter) * MillStoryStages.ScaleFactor);
                Capture(camera, Model(eye), Model(target), Path.Combine(campaignImages, $"Compare-{angle}-model.png"), 60);
            }
            // The giant's view of the model from outside, through the side opening.
            Vector3 opening = MillStoryStages.ScaleRoot.TransformPoint(Vector3.up * .8f);
            Capture(camera, opening + new Vector3(-6.5f, 3.6f, 4.2f), opening, Path.Combine(campaignImages, "Compare-Opening-model.png"), 40);
            Capture(camera, opening + new Vector3(7.5f, 5.5f, 6.5f), opening, Path.Combine(campaignImages, "Tabletop-Boroughs.png"), 42);
            Capture(camera, opening + new Vector3(2.6f, 1.1f, 2.4f), opening + new Vector3(3.6f, .2f, -1.2f), Path.Combine(campaignImages, "Tabletop-Street-Level.png"), 50);
            Capture(camera, opening + new Vector3(0, 16f, .01f), opening, Path.Combine(campaignImages, "Tabletop-Plan.png"), 50);
            var tray = MillStoryStages.ScaleRoot.parent;
            Vector3 T(float x, float y, float z) => tray.TransformPoint(new Vector3(x, y, z));
            Capture(camera, T(8.6f, 1.6f, 3.6f), T(6.7f, .4f, 1.2f), Path.Combine(campaignImages, "Tabletop-East-Outer.png"), 50);
            Capture(camera, T(3.3f, .32f, -4.2f), T(3.0f, .12f, .5f), Path.Combine(campaignImages, "Tabletop-Main-Street.png"), 55);
            Capture(camera, T(4.4f, .9f, -2.2f), T(4.4f, .05f, -.6f), Path.Combine(campaignImages, "Tabletop-Square.png"), 50);
            FlywheelRevolution(camera, city, table, campaignImages);
            MillStoryStages.WriteGaitData(campaignImages);
            FinishViews(camera, city, table, Find, Path.Combine(campaignImages, finish ? "After" : "Before"));
            story.ResetRun();
        }
        restoreFlagAuthoring();
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
    }

    // Flywheel review: at rest and through one full turn, from the default tabletop camera and a three-quarter
    // side view at both scales, so the rim's clearance can be checked for the whole revolution.
    private static void FlywheelRevolution(Camera camera, GameObject city, GameObject table, string folder)
    {
        var wheel = MillStoryStages.Wheel;
        var model = MillStoryStages.TableWheel;
        Vector3 axis = MillStoryStages.WheelAxis;
        Vector3 Model(Vector3 point) => MillStoryStages.ScaleRoot.TransformPoint((point - MillStoryStages.ScaleCenter) * MillStoryStages.ScaleFactor);
        Vector3 hub = wheel.position;
        Vector3 along = Vector3.Cross(axis, Vector3.up).normalized;
        var views = new (string name, Vector3 eye)[]
        {
            ("Side-A", hub + axis * 21f + along * 15f + Vector3.up * 3f),
            ("Side-B", hub - axis * 21f + along * 15f + Vector3.up * 3f),
        };
        Quaternion start = wheel.rotation, modelStart = model.rotation;
        var tableEye = camera.transform.position;
        var tableLook = camera.transform.position + camera.transform.forward;
        try
        {
            for (int step = 0; step <= 12; step++)
            {
                string frame = step.ToString("00");
                wheel.rotation = Quaternion.AngleAxis(step * 30f, axis) * start;
                model.rotation = Quaternion.AngleAxis(step * 30f, axis) * modelStart;
                table.SetActive(false); city.SetActive(true);
                foreach (var (name, eye) in views)
                    Capture(camera, eye, hub, Path.Combine(folder, $"Flywheel-{name}-1x-{frame}.png"), 62);
                city.SetActive(false); table.SetActive(true);
                foreach (var (name, eye) in views)
                    Capture(camera, Model(eye), Model(hub), Path.Combine(folder, $"Flywheel-{name}-model-{frame}.png"), 62);
                Capture(camera, tableEye, tableLook, Path.Combine(folder, $"Flywheel-Tabletop-{frame}.png"), 46);
            }
        }
        finally
        {
            wheel.rotation = start;
            model.rotation = modelStart;
        }
    }

    // Matching interior views for the finish pass, from standing eye height with the game camera settings.
    private static void FinishViews(Camera camera, GameObject city, GameObject table, Func<string, Transform> find, string prefix)
    {
        Vector3 origin = find("SQ_Probe_Stone1Crown").position;
        Vector3 east = Vector3.ProjectOnPlane(find("SQ_Probe_Stone1East").position - origin, Vector3.up).normalized;
        Vector3 north = Vector3.ProjectOnPlane(find("SQ_Probe_Stone2Crown").position - origin, Vector3.up).normalized;
        Vector3 P(float x, float y, float z) => origin + east * x + north * (y - 9.6f) + Vector3.up * (z - 1.035f);
        Vector3 Eye(string marker) => find(marker).position + Vector3.up * 1.53f;
        table.SetActive(false);
        city.SetActive(true);
        try
        {
            var views = new (string name, Vector3 eye, Vector3 look)[]
            {
                ("Canal", P(-5.4f, 3.2f, 1.6f), P(.4f, 11.5f, -.4f)),
                ("Underside-from-bridge-approach", Eye("SQ_Probe_Stone1East"), P(9.6f, 13f, 7.5f)),
                ("East-stair-landing", Eye("SQ_Probe_Landing"), find("SQ_Probe_Stair").position + Vector3.up * .6f),
                ("Clockroom-threshold", find("SQ_View_Clockroom").position, find("SQ_ViewTarget_Clockroom").position),
                ("Wall-junction-closeup", P(-4.6f, 5.2f, 1.5f), P(-8.6f, 6.4f, 1.1f)),
                // Standing on the east street by the first arrival, looking across the hall at the curved west
                // glazing and where it springs from the wall (clear of gallery soffits overhead).
                ("Vault-glazing-and-springing", Eye("SQ_Spawn"), P(-7.5f, 15.5f, 17.5f)),
                ("Vault-glazing-from-street", Eye("SQ_Probe_Street"), P(-6.5f, 22f, 19f)),
                // Package 3/4 audit views (standing eye height).
                // Package 3/4 audit views, from points on the walkway network at standing eye height.
                ("Stone-bridge-1-approach", Eye("SQ_Probe_Stone1East"), find("SQ_Probe_Stone1Crown").position + Vector3.up * .4f),
                ("Stone-bridge-2-approach", Eye("SQ_Probe_Stone2West"), find("SQ_Probe_Stone2Crown").position + Vector3.up * .4f),
                ("West-quay-north", Eye("SQ_Path_WestQuay1"), find("SQ_Path_WestQuay2").position + Vector3.up * 1.2f),
                ("Canal-from-bridge-crown", Eye("SQ_Probe_Stone1Crown"), find("SQ_Probe_Stone2Crown").position),
                ("Transmission-pier", Eye("SQ_Probe_Landing"), find("SQ_PathBridgeTurn").position + Vector3.up * .8f),
                ("Inspection-gallery", Eye("SQ_Probe_Inspection"), find("SQ_Path_WestStairTop").position + Vector3.up * 1.2f),
                ("West-switchback-turn", Eye("SQ_Path_WestStairTurnWest"), find("SQ_Path_WestStairTurnEast").position + Vector3.up * 1.2f),
                ("Pipes-over-street", Eye("SQ_Probe_Street"), find("SQ_Probe_Street").position + Vector3.up * 6f + (find("SQ_Spawn").position - find("SQ_Probe_Street").position)),
            };
            foreach (var (name, eye, look) in views)
                Capture(camera, eye, look, $"{prefix}-{name}.png", 66);
        }
        finally
        {
            city.SetActive(false);
            table.SetActive(true);
        }
    }

    // After the owner's playtest: the clockmaker seen from his doorway, the rebuilt end-of-hall facades, and the
    // residents on their routes, each from standing eye height.
    private static void LivedViews(Camera camera, GameObject city, GameObject table, Func<string, Transform> find, string folder)
    {
        bool tableWas = table.activeSelf, cityWas = city.activeSelf;
        table.SetActive(false);
        city.SetActive(true);
        try
        {
            Capture(camera, find("SQ_View_Clockroom").position, find("SQ_ViewTarget_Clockroom").position, Path.Combine(folder, "Lived-Clockroom.png"), 66);
            int n = 0;
            foreach (var facade in city.GetComponentsInChildren<MeshRenderer>().Where(r => r.name.EndsWith("grand facade - Terrace brick - soot red", StringComparison.Ordinal) || r.name.Contains("grand facade - Terrace brick")).Take(12))
            {
                if (n % 4 != 0) { n++; continue; }
                var b = facade.bounds;
                Vector3 toCentre = Vector3.ProjectOnPlane(find("SQ_Probe_Stone1Crown").position - b.center, Vector3.up).normalized;
                Vector3 eye = new Vector3(b.center.x, find("SQ_Spawn").position.y + 1.53f, b.center.z) + toCentre * 9f;
                Capture(camera, eye, b.center + Vector3.up * 1.5f, Path.Combine(folder, $"Lived-Facade-{n++}.png"), 66);
            }
            var residents = MillStoryStages.CityResidents;
            if (residents != null)
            {
                int i = 0;
                foreach (Transform resident in residents.transform)
                {
                    if (i >= 3) break;
                    Vector3 at = resident.position;
                    Vector3 side = resident.right * 2.6f + resident.forward * 1.2f;
                    Capture(camera, at + side + Vector3.up * 1.5f, at + Vector3.up * 1.1f, Path.Combine(folder, $"Lived-Resident-{i++}.png"), 54);
                }
            }
        }
        finally
        {
            city.SetActive(cityWas);
            table.SetActive(tableWas);
        }
    }

    private static void VerifyCampaign(MillInteriorStory story, Camera view, string images)
    {
        void Check(bool valid)
        {
            if (!valid)
                throw new BuildFailedException($"Campaign rejected its expected action at {story.Current}.");
        }
        void Act(float calibration = .5f) =>
            Check(story.Interact(story.Target != null ? story.Target.position : Vector3.zero, calibration));
        void Shot(string name, bool showInteractionDepth = false)
        {
            if (string.IsNullOrEmpty(images))
                return;
            DepthOfField depth = null;
            if (showInteractionDepth)
            {
                var tabletopFocus = Object.FindFirstObjectByType<MillFocus>();
                if (tabletopFocus != null)
                    tabletopFocus.GetComponent<Volume>().profile.TryGet(out depth);
            }
            bool wasActive = depth != null && depth.active;
            if (depth != null)
                depth.active = false; // Match the runtime focus policy for physical bridge interactions.
            try
            {
                Capture(view, view.transform.position, view.transform.position + view.transform.forward,
                    Path.Combine(images,name + ".png"),view.fieldOfView);
            }
            finally
            {
                if (depth != null)
                    depth.active = wasActive;
            }
        }
        void BenchShot(string name)
        {
            var bench = GameObject.Find("Workbench view")?.transform;
            if (!string.IsNullOrEmpty(images) && bench != null)
                Capture(view, bench.position, bench.position + bench.forward, Path.Combine(images, name + ".png"), 46);
        }
        story.ResetRun();
        Shot("StarQuest-Tabletop", showInteractionDepth: true);
        Check(!story.UseLamp(false));
        MillAuditChecks.VerifyOpeningSpan(story);
        Shot("StarQuest-Opening-Disconnected", showInteractionDepth: true);
        BenchShot("StarQuest-Workbench-Lamp");
        Check(story.UseLamp(false));
        Check(!story.Interact(Vector3.one*900, .5f));
        Act();
        Check(story.UseLamp(false));
        Shot("StarQuest-Bridge-Loose", showInteractionDepth: true);
        Check(story.BridgeSeat != null);
        Check(!story.Interact(Vector3.zero, .5f));
        Check(!story.TrySeatBridge(story.BridgeSeat.position + Vector3.right));
        Check(story.TrySeatBridge(story.BridgeSeat.position + Vector3.up * .09f));
        Shot("StarQuest-Bridge-Seated", showInteractionDepth: true);
        Check(story.UseLamp(false));
        MillAuditChecks.VerifyBearing(story);
        var keyBench = MillAuditChecks.VerifyKeyInsertion(story);
        if (!string.IsNullOrEmpty(images))
            Capture(view, keyBench.position - keyBench.forward * .58f + Vector3.up * .30f,
                keyBench.position + Vector3.up * .015f, Path.Combine(images, "StarQuest-Positioning-Key.png"), 49);
        var flagBench = MillAuditChecks.VerifyServiceFlag(story);
        if (!string.IsNullOrEmpty(images))
            Capture(view, flagBench.position - flagBench.forward * .74f + Vector3.up * .29f,
                flagBench.position + Vector3.up * .20f, Path.Combine(images, "StarQuest-Service-Flag-City.png"), 49);
        Check(story.UseLamp(false));
        MillAuditChecks.VerifyHatchSignal(story);
        Shot("StarQuest-Service-Flag-Exterior", showInteractionDepth: true);
        MillAuditChecks.VerifyWedgePull(story);
        Check(story.DriveRunning);
        Check(story.UseLamp(false));
        Check(!story.Interact(story.Target.position,.12f));
        Act();
        Act();
        Shot("StarQuest-Observatory");
        Check(!story.Interact(story.Target.position,.82f));
        Act();
        Check(story.UseLamp(false));
        Check(!story.Interact(Vector3.zero,.82f));
        BenchShot("StarQuest-Workbench-Lens");
        Act();
        Check(story.UseLamp(false) && story.Departures == 3);
        Shot("StarQuest-Above-Earth");
        Check(!story.Flick(new Vector2(5,0),true) && !story.Flick(new Vector2(100,0),false));
        Check(story.Flick(new Vector2(100,0),true) && story.Current == MillInteriorStory.Beat.Victory);
        Shot("StarQuest-Meteor-Shower");
        story.ResetRun();
        Check(story.Current == MillInteriorStory.Beat.Alert && !story.DriveRunning && story.Departures == 0);
        MillAuditChecks.VerifyFlagReset(story);
        Debug.Log("STARQUEST CAMPAIGN VERIFIED: three trips, bridge, drive, calibration, observatory, wrist enlargement, flick, and restart.");
    }

    // Owner-approved interior target: wet setts, readable canal reflections and warm quay lamps under the cool
    // high windows. Surface and light changes only; walk meshes, guards and anchors are untouched.
    private static void PolishCanal(GameObject city, Func<string, Transform> find, Color lantern)
    {
        var renderers = city.GetComponentsInChildren<MeshRenderer>(true).Where(renderer => renderer.enabled).ToArray();
        var tuned = new HashSet<Material>();
        void Wet(string prefix, float smoothness)
        {
            foreach (var renderer in renderers)
                foreach (var material in renderer.sharedMaterials)
                    if (material != null && material.name.StartsWith(prefix, StringComparison.Ordinal) && tuned.Add(material))
                    {
                        material.SetFloat("_Smoothness", smoothness);
                        EditorUtility.SetDirty(material);
                    }
        }
        Wet("Aged sandstone paving", .58f);
        // The individually jointed pavers read as a flat checkerboard; give them worn granite setts with only a
        // gentle tone change between them, as in the approved canal target.
        var (settsMap, settsNormal) = MillTextures.Setts("City-Setts", 23);
        foreach (var material in tuned.Where(material => material.name.StartsWith("Aged sandstone paving", StringComparison.Ordinal)))
        {
            Color tone = material.GetColor("_BaseColor");
            float level = (tone.r + tone.g + tone.b) / 3f;
            material.SetColor("_BaseColor", Color.Lerp(new Color(.62f,.56f,.48f), new Color(.82f,.74f,.62f), Mathf.InverseLerp(.08f,.14f,level)));
            material.SetTexture("_BaseMap", settsMap);
            material.SetTextureScale("_BaseMap", new Vector2(2, 2));
            material.SetTexture("_BumpMap", settsNormal);
            material.SetTextureScale("_BumpMap", new Vector2(2, 2));
            material.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(material);
        }
        Wet("Quay sandstone", .46f);

        // The canal bed is the broad dark slab under the streets; give it a deep, glossy water finish.
        var bed = renderers.Where(renderer => renderer.enabled && renderer.sharedMaterials.Length == 1
                && renderer.bounds.size.x > 20f && renderer.bounds.size.z > 30f && renderer.bounds.center.y < -2f)
            .OrderBy(renderer => renderer.bounds.center.y).FirstOrDefault();
        if (bed == null)
            throw new BuildFailedException("Could not find the canal bed surface.");
        string waterPath = AssetFolder + "/Materials/Canal-Water.mat";
        var water = AssetDatabase.LoadAssetAtPath<Material>(waterPath);
        if (water == null)
        {
            water = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(water, waterPath);
        }
        water.name = "Canal water";
        water.SetColor("_BaseColor", new Color(.018f, .07f, .072f));
        water.SetFloat("_Metallic", .1f);
        water.SetFloat("_Smoothness", .94f);
        EditorUtility.SetDirty(water);
        bed.sharedMaterial = water;

        // A reflection cubemap baked at build time so the wet setts and the water reflect the lamps and terraces.
        // (A realtime probe re-rendered on every arrival, flashed the screen and costs too much on a headset.)
        var bounds = renderers.Where(renderer => renderer.enabled && renderer.name.StartsWith("SQ_Home_", StringComparison.Ordinal))
            .Select(renderer => renderer.bounds).Aggregate((all, next) => { all.Encapsulate(next); return all; });
        var probe = new GameObject("Canal reflection probe", typeof(ReflectionProbe)).GetComponent<ReflectionProbe>();
        probe.transform.position = new Vector3(bounds.center.x, find("SQ_Probe_Stone1Crown").position.y + 2.2f, bounds.center.z);
        probe.size = bounds.size + new Vector3(4f, 10f, 4f);
        probe.mode = ReflectionProbeMode.Custom;
        probe.resolution = 256;
        probe.boxProjection = true;
        probe.intensity = .55f;
        string cubemapPath = AssetFolder + "/Materials/Canal-Reflection.exr";
        if (!Lightmapping.BakeReflectionProbe(probe, cubemapPath))
            throw new BuildFailedException("Could not bake the canal reflection probe.");
        AssetDatabase.ImportAsset(cubemapPath);
        probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(cubemapPath);
        if (probe.customBakedTexture == null)
            throw new BuildFailedException("The baked canal reflection did not import.");

        // Warm practicals along both quays and the street, in the style of the gallery lamps.
        foreach (string marker in new[] { "SQ_Path_WestQuay1", "SQ_Path_WestQuay2", "SQ_Probe_Street", "SQ_Spawn" })
        {
            var lamp = new GameObject("Quay lamp " + marker.Replace("SQ_", ""), typeof(Light)).GetComponent<Light>();
            lamp.transform.position = find(marker).position + Vector3.up * 2.6f;
            lamp.type = LightType.Point;
            lamp.color = lantern;
            lamp.intensity = 2.2f;
            lamp.range = 5.2f;
        }
        RenderSettings.fogDensity = .017f;
        Debug.Log($"STARQUEST CANAL POLISHED: {tuned.Count} wet surfaces, water on {bed.name}, reflection probe and four quay lamps.");
    }

    // The street stair treads came through as untextured near-black boxes, so the flight read as a dark ramp.
    // Give every tread worn limestone, a pale nosing on its leading edge and a lantern halfway up.
    private static void DressStreetStair(GameObject city)
    {
        string directory = AssetFolder + "/Materials";
        Material Surface(string file, string name, Color color, float smoothness, Texture2D texture)
        {
            string path = $"{directory}/{file}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(material, path);
            }
            material.name = name;
            material.SetColor("_BaseColor", color);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", 0);
            EditorUtility.SetDirty(material);
            return material;
        }
        var limestone = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetFolder + "/Textures/surface-34de270ca28d.png");
        var tread = Surface("Stair-Tread", "Stair tread - worn limestone", new Color(.52f, .45f, .35f), .2f, limestone);
        var nosing = Surface("Stair-Nosing", "Stair nosing - scrubbed sandstone", new Color(.78f, .7f, .55f), .28f, limestone);
        var steps = city.GetComponentsInChildren<MeshRenderer>(true).Where(renderer =>
        {
            if (!renderer.enabled || renderer.sharedMaterials.Length != 1 || renderer.sharedMaterial == null
                || renderer.sharedMaterial.name != "Material_5")
                return false;
            var extents = renderer.bounds.extents;
            return extents.x > 1.2f && extents.x < 1.6f && extents.y > .09f && extents.y < .15f
                && extents.z > .14f && extents.z < .24f;
        }).OrderBy(renderer => renderer.bounds.center.y).ToArray();
        if (steps.Length < 12)
            throw new BuildFailedException($"Expected the street stair treads, found {steps.Length}.");
        var group = new GameObject("Street stair nosings").transform;
        group.SetParent(city.transform, true);
        foreach (var step in steps)
        {
            step.sharedMaterial = tread;
            var bounds = step.bounds;
            var edge = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(edge.GetComponent<Collider>());
            edge.name = "Stair nosing";
            edge.transform.SetParent(group, true);
            edge.transform.position = new Vector3(bounds.center.x, bounds.max.y + .006f, bounds.max.z - .035f);
            edge.transform.localScale = new Vector3(bounds.size.x - .05f, .014f, .07f);
            edge.GetComponent<MeshRenderer>().sharedMaterial = nosing;
        }
        // Finished stringers along both sides of the flight.
        var bottom = steps[0].bounds; var top = steps[steps.Length - 1].bounds;
        var stringer = Surface("Stair-Stringer", "Stair stringer - painted iron", new Color(.07f, .09f, .11f), .5f, null);
        stringer.SetFloat("_Metallic", .55f);
        foreach (float edge in new[] { -1f, 1f })
        {
            Vector3 from = new(bottom.center.x + edge * (bottom.extents.x + .04f), bottom.min.y - .05f, bottom.center.z);
            Vector3 to = new(top.center.x + edge * (top.extents.x + .04f), top.max.y - .02f, top.center.z);
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(board.GetComponent<Collider>());
            board.name = "Stair stringer";
            board.transform.SetParent(group, true);
            board.transform.SetPositionAndRotation((from + to) * .5f, Quaternion.LookRotation(to - from, Vector3.up));
            board.transform.localScale = new Vector3(.08f, .42f, (to - from).magnitude + .3f);
            board.GetComponent<MeshRenderer>().sharedMaterial = stringer;
        }
        var middle = steps[steps.Length / 2].bounds;
        var lantern = new GameObject("Stair lantern", typeof(Light)).GetComponent<Light>();
        lantern.transform.SetParent(group, true);
        lantern.transform.position = middle.center + Vector3.up * 2.3f;
        lantern.type = LightType.Point;
        lantern.color = new Color(1f, .72f, .46f);
        lantern.intensity = 2.6f;
        lantern.range = 6.5f;
        Debug.Log($"STARQUEST STAIR DRESSED: {steps.Length} treads with nosings and a lantern.");
    }

    private static void AddPracticalLight(Transform marker, Color color, float power, float range)
    {
        var lamp = new GameObject(marker.name.Replace("SQ_Light_", ""), typeof(Light)).GetComponent<Light>();
        lamp.transform.position = marker.position;
        lamp.type = LightType.Point;
        lamp.color = color;
        lamp.range = range;
        lamp.intensity = power;
    }

    private static void VerifyBridgeGuard(CharacterController controller, Vector3 start, Vector3 center)
    {
        Vector3 direction = Vector3.ProjectOnPlane(center - start, Vector3.up).normalized;
        for (int i = 0; i < 52; i++)
            controller.Move(direction * .08f + Vector3.down * .075f);
        Vector3 current = controller.transform.position;
        if (current.y < start.y - .15f || Vector3.Dot(center - current, direction) < 1.15f)
            throw new BuildFailedException($"Transmission bridge guard failed at {current}.");
    }

    private static void VerifyWalk(CharacterController controller, Transform[] checkpoints, Action<Vector3> onArrival = null)
    {
        Vector3 initial = controller.transform.position;
        try
        {
            Physics.SyncTransforms();
            foreach (var point in checkpoints)
            {
                int remaining = 480;
                while (remaining-- > 0)
                {
                    Vector3 horizontal = Vector3.ProjectOnPlane(point.position - controller.transform.position, Vector3.up);
                    if (horizontal.sqrMagnitude < .0075f &&
                        Mathf.Abs(controller.transform.position.y - point.position.y) < .17f)
                        break;
                    controller.Move(Vector3.ClampMagnitude(horizontal, .068f) + Vector3.down * .075f);
                    if (controller.transform.position.y < initial.y - .45f)
                        throw new BuildFailedException($"CharacterController fell before {point.name} at {controller.transform.position}.");
                }
                if (remaining < 0)
                    throw new BuildFailedException($"CharacterController stalled reaching {point.name} at {controller.transform.position}.");
            }
            onArrival?.Invoke(controller.transform.position);
            Debug.Log($"STARQUEST INTERIOR WALK: {checkpoints.Length} checkpoints passed using CharacterController.Move");
        }
        finally
        {
            controller.enabled = false;
            controller.transform.position = initial;
            controller.enabled = true;
        }
    }

    private static Color ReadColor(float[] rgba) => new(rgba[0], rgba[1], rgba[2], rgba[3]);

    private static void ApplyMaterials(GameObject city)
    {
        string jsonPath = AssetFolder + "/InteriorMaterials.json";
        var materialSet = JsonUtility.FromJson<MaterialSet>(File.ReadAllText(jsonPath));
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
            throw new BuildFailedException("Missing URP/Lit material shader.");

        string directory = AssetFolder + "/Materials";
        if (!AssetDatabase.IsValidFolder(directory))
            AssetDatabase.CreateFolder(AssetFolder, "Materials");

        var materials = new Dictionary<string, Material>();
        var normalTextures = new Dictionary<string, Texture2D>();
        int textured = 0;
        for (int i = 0; i < materialSet.materials.Length; i++)
        {
            var source = materialSet.materials[i];
            string path = $"{directory}/Interior-{i:000}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.name = source.name;
            material.shader = shader;
            material.SetFloat("_Cull",(float)CullMode.Off);
            material.doubleSidedGI = true;
            material.SetColor("_BaseColor", ReadColor(source.baseColor));
            material.SetFloat("_Metallic", source.metallic);
            material.SetFloat("_Smoothness", source.smoothness);
            var texture = string.IsNullOrEmpty(source.baseMap) ? null :
                AssetDatabase.LoadAssetAtPath<Texture2D>($"{AssetFolder}/{source.baseMap}");
            material.SetTexture("_BaseMap", texture);
            textured += texture != null ? 1 : 0;

            Texture2D normal = null;
            if (!string.IsNullOrEmpty(source.normalMap) && !normalTextures.TryGetValue(source.normalMap, out normal))
            {
                string normalPath = $"{AssetFolder}/{source.normalMap}";
                if (AssetImporter.GetAtPath(normalPath) is TextureImporter importer &&
                    importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
                normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                normalTextures.Add(source.normalMap, normal);
            }
            material.SetTexture("_BumpMap", normal);
            if (normal != null)
                material.EnableKeyword("_NORMALMAP");
            else
                material.DisableKeyword("_NORMALMAP");

            Color emission = ReadColor(source.emissionColor) * source.emissionStrength;
            material.SetColor("_EmissionColor", emission);
            if (emission.maxColorComponent > .001f)
                material.EnableKeyword("_EMISSION");
            else
                material.DisableKeyword("_EMISSION");
            materials.Add(source.name, material);
            EditorUtility.SetDirty(material);
        }

        var bindings = materialSet.bindings.ToDictionary(binding => binding.objectName, binding => binding.slots);
        int assigned = 0;
        foreach (var renderer in city.GetComponentsInChildren<MeshRenderer>())
        {
            if (!bindings.TryGetValue(renderer.name, out var sourceSlots))
                continue;
            var slots = renderer.sharedMaterials;
            for (int i = 0; i < slots.Length && i < sourceSlots.Length; i++)
            {
                if (materials.TryGetValue(sourceSlots[i], out var mapped))
                    slots[i] = mapped;
            }
            renderer.sharedMaterials = slots;
            assigned++;
        }
        AssetDatabase.SaveAssets();
        if (textured < 5 || assigned < 400)
            throw new BuildFailedException($"Interior material coverage was incomplete: {textured} mapped textures, {assigned} assigned renderers.");
        Debug.Log($"STARQUEST INTERIOR MATERIALS: {textured} textured materials, {assigned} assigned renderers");
    }

    private static void Capture(Camera source, Vector3 position, Vector3 target, string path, float fieldOfView = 54,
        int width = 1050, int height = 656)
    {
        var snapshot = new GameObject("Temporary verification camera", typeof(Camera)).GetComponent<Camera>();
        snapshot.CopyFrom(source);
        snapshot.allowHDR = true;
        if (source.transform.root.gameObject.activeInHierarchy && RenderSettings.skybox != null && GameObject.Find("Enclosed mill city") != null)
            snapshot.clearFlags = CameraClearFlags.Skybox;
        var data = snapshot.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        snapshot.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position));
        snapshot.fieldOfView = fieldOfView;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        var buffer = new RenderTexture(image.width, image.height, 24) { antiAliasing = 4 };
        var previous = RenderTexture.active;
        try
        {
            snapshot.targetTexture = buffer;
            snapshot.Render();
            RenderTexture.active = buffer;
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(path, image.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(snapshot.gameObject);
            Object.DestroyImmediate(buffer);
            Object.DestroyImmediate(image);
        }
    }
}
