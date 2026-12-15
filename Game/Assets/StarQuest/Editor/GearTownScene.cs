using System;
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
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class GearTownScene
{
    const string Root = "Assets/StarQuest/GearTownR4e";
    const string TownName = "starquest_city_rebuild_r4d.glb";
    const string LampName = "scale_lamp_prop.glb";
    const string ScenePath = Root + "/StarQuest.unity";
    const string PriorCampaign = "Assets/StarQuest/GeneratedInterior/MillInterior.unity";

    public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64);

#if UNITY_ANDROID
    public static void BuildSpacePro()
    {
        MillInteriorScene.ConfigureSpaceProHands();
        SetLauncherIcons();
        Build(BuildTarget.Android);
    }

    static void SetLauncherIcons()
    {
        Texture2D Texture(string name) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/StarQuest/Brand/{name}.png")
            ?? throw new InvalidOperationException($"Missing StarQuest launcher icon: {name}");
        void Assign(PlatformIconKind kind, params Texture2D[] layers)
        {
            var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (var icon in icons) icon.SetTextures(layers);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }
        Assign(UnityEditor.Android.AndroidPlatformIconKind.Legacy, Texture("legacy"));
        Assign(UnityEditor.Android.AndroidPlatformIconKind.Round, Texture("round"));
        Assign(UnityEditor.Android.AndroidPlatformIconKind.Adaptive, Texture("background"), Texture("foreground"));
    }
#endif

    static void Build(BuildTarget target)
    {
        string output = Option("-buildOutput");
        Require(!string.IsNullOrWhiteSpace(output), "Supply -buildOutput with the new player path.");
        CreateAndVerify();
        string fullPath = Path.GetFullPath(output);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
        if (target == BuildTarget.StandaloneWindows64)
        {
            PlayerSettings.productName = "StarQuest";
            PlayerSettings.defaultScreenWidth = 2560;
            PlayerSettings.defaultScreenHeight = 1440;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.runInBackground = true;
        }
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            target = target,
            locationPathName = fullPath,
            options = BuildOptions.CompressWithLz4
        });
        Require(report.summary.result == BuildResult.Succeeded,
            "R4e campaign build failed with " + report.summary.result);
        Debug.Log($"STARQUEST R4E {target} BUILD PASS: {fullPath}");
    }

    [MenuItem("StarQuest/Create open gear town campaign")]
    public static void CreateAndVerify()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string exports = Option("-townExport") ?? Path.GetFullPath(
            Path.Combine(Application.dataPath, "../../Art/Working/SeatedTown/rebuild-r4e"));
        if (!AssetDatabase.IsValidFolder(Root)) AssetDatabase.CreateFolder("Assets/StarQuest", "GearTownR4e");
        var townPrefab = Import(exports, TownName);
        var lampPrefab = Import(exports, LampName);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var townAsset = Object.Instantiate(townPrefab).transform;
        var town = Find(townAsset, "Stop_A").parent.parent;
        Require(town != null && town.GetComponentsInChildren<Transform>(true).Any(x => x.name == "Gear_Drive_100T"),
            "The authored stations and transmission do not share the city root.");
        town.name = "CityRoot";
        Find(town, "ScaleLamp_Root").gameObject.SetActive(false);
        var lamp = Object.Instantiate(lampPrefab).transform;
        lamp.name = "Life-size scale lamp";
        string tripo = Path.GetFullPath(Path.Combine(exports, "../../Tripo"));
        var view = View();
        LightScene();
        var marker = Surface("Repair marker", new Color(.09f,.78f,.64f), unlit: true);
        var table = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        table.name = "Workshop tabletop";
        table.localScale = new Vector3(1.76f,.064f,1.43f);
        table.GetComponent<Renderer>().sharedMaterial = Surface("Workshop wood", new Color(.22f,.109f,.051f));
        Object.DestroyImmediate(table.GetComponent<Collider>());
        var photo = BuildNegative(town, out var referencePhoto);
        FitWorkshopProps(town, lamp, tripo);
        var orbit = ExistingOrbit(scene, out var rock, out var meteors, out var orbitOrigin);
        var controller = new GameObject("StarQuest campaign — PICO Space Pro").AddComponent<GearTownCampaign>();
        Transform desktopHand = null;
        Camera toolsCamera = null;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
        {
            StageDesktopHands(exports);
            var skinShader = Resources.Load<Shader>("StarQuestDesktopSkin");
            Require(skinShader != null && skinShader.isSupported, "Missing Windows matte hand shader.");
            foreach (string side in new[] { "left", "right" })
            {
                string key = "StarQuestHands/Hand_" + (side == "left" ? "L" : "R");
                var hand = Resources.Load<GameObject>(key);
                Require(hand != null && hand.GetComponentInChildren<SkinnedMeshRenderer>(true) != null,
                    "Missing Windows articulated hand resource " + key);
                var joints = hand.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToHashSet();
                foreach (string joint in new[] { "wrist", "palm", "thumb_metacarpal", "thumb_proximal", "thumb_tip",
                    "index_proximal", "index_tip", "little_proximal", "little_tip", "middle_proximal", "middle_tip", "ring_proximal", "ring_tip" })
                    Require(joints.Contains(side + "_" + joint), "Missing Windows hand joint " + side + "_" + joint);
            }
            const string path = "Assets/StarQuest/HandModels/DesktopLeftPalm.glb";
            var palm = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Require(palm != null && palm.GetComponentInChildren<MeshRenderer>() != null,
                "The Windows scale lamp needs a visible left palm.");
            desktopHand = Object.Instantiate(palm, view.transform, false).transform;
            desktopHand.name = "Windows left hand";
            desktopHand.gameObject.SetActive(false);
            toolsCamera = BuildDesktopToolsCamera(view);
        }
#if UNITY_ANDROID && ENABLE_PICO_XR_SDK
        else
        {
            VerifyTrackedHand("HandLeft", ByteDance.PICO.XR.HandType.HandLeft);
            VerifyTrackedHand("HandRight", ByteDance.PICO.XR.HandType.HandRight);
            Debug.Log("STARQUEST SPACE PRO HANDS PASS: left and right skinned meshes, 26 joint bindings per hand.");
        }
#endif
        var workshopRoom = BuildTabletopRoom(town,tripo);
        controller.Configure(view, town, lamp, orbit, rock, meteors, orbitOrigin, table, photo, referencePhoto, marker,
            desktopHand, BuildBridgeCradle(), workshopRoom, toolsCamera);
        BuildScenicStations(town,workshopRoom,controller);
        BuildMachineMap(town, controller);
        Residents(town, view, controller, Path.Combine(tripo, "NPCMotion-20261128"));
        BuildStreetChildren(town, tripo);
        BuildLivingTown(town, controller, tripo);
        var axisTargets = new[] { "Pivot_FlywheelRotor", "Pivot_GearPinion_20T", "Pivot_GearDrive_100T" };
        foreach (string id in axisTargets) Find(town, id);
        var gear = Find(town, "Gear_Drive_100T").GetComponentsInChildren<Renderer>();
        Require(gear.Length > 0 && Mathf.Abs(gear.Max(x => x.bounds.size.y) - 30.6f) < .05f,
            "The new scene requires the actual 30.6 metre gear.");
        var renderers = town.GetComponentsInChildren<Renderer>(true);
        Require(renderers.Length >= 33 && renderers.All(x => x.sharedMaterials.Length > 0 &&
            x.sharedMaterials.All(m => m != null && m.shader != null && m.shader.isSupported &&
            m.shader.name != "Hidden/InternalErrorShader")), "Town materials did not survive the GLB import.");
        Require(Resources.Load<Font>("StarQuestText/NotoSansSC-Regular") != null, "The Simplified Chinese font is missing.");
        Require(Resources.Load<Shader>("StarQuestCinematicScreen") != null, "The cinematic projection material shader is missing.");
        for (int shot = 1; shot <= 10; shot++)
            Require(Resources.Load<UnityEngine.Video.VideoClip>($"StarQuestCinematics/{shot:00}") != null,
                "Missing film " + shot);
        Require(EditorSceneManager.SaveScene(scene, ScenePath), "Could not save the R4e campaign.");
        Debug.Log($"STARQUEST R4E SCENE PASS: {renderers.Length} renderers, four stops, one CityRoot, working orbit and 10 clips.");
    }

#if UNITY_ANDROID && ENABLE_PICO_XR_SDK
    static void VerifyTrackedHand(string name, ByteDance.PICO.XR.HandType side)
    {
        var prefab = Resources.Load<GameObject>($"Prefabs/{name}");
        Require(prefab != null, "Missing PICO hand prefab: " + name);
        var rig = prefab.GetComponent<ByteDance.PICO.XR.PXR_Hand>();
        Require(rig != null && rig.handType == side && rig.Basemesh != null && rig.handJoints.Count == 26
            && rig.handJoints.All(joint => joint != null), "Incomplete PICO hand rig: " + name);
        var ray = prefab.transform.Find("RayPose");
        Require(prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(mesh =>
            (ray == null || !mesh.transform.IsChildOf(ray)) && mesh.sharedMesh != null &&
            mesh.sharedMaterial != null && mesh.sharedMaterial.shader.isSupported),
            "Missing PICO hand skin or material: " + name);
    }
#endif

    static void BuildMachineMap(Transform town, GearTownCampaign campaign)
    {
        var vault = Find(town, "Riveted_Vault_Shell_With_Clock_Well").GetComponentInChildren<MeshFilter>();
        var original = vault.sharedMesh;
        var cut = Object.Instantiate(original);
        cut.name = "Vault with south bay lifted";
        Vector3[] vertices = original.vertices;
        int removed = 0;
        // The front band ends at machine depth 6.55 m. The next band begins at 18.85 m.
        // All three vertices must belong to the front roof; continuous longitudinal girders stay.
        bool FrontPanel(int index)
        {
            Vector3 v = town.InverseTransformPoint(vault.transform.TransformPoint(vertices[index]));
            return v.y > 19f && v.z > -7f;
        }
        for (int sub = 0; sub < cut.subMeshCount; sub++)
        {
            int[] indices = original.GetTriangles(sub);
            var keep = new System.Collections.Generic.List<int>(indices.Length);
            for (int i = 0; i < indices.Length; i += 3)
            {
                if (FrontPanel(indices[i]) && FrontPanel(indices[i + 1]) && FrontPanel(indices[i + 2]))
                {
                    removed++;
                    continue;
                }
                keep.Add(indices[i]);
                keep.Add(indices[i + 1]);
                keep.Add(indices[i + 2]);
            }
            cut.SetTriangles(keep, sub, false);
        }
        Require(removed > 0 && cut.triangles.Length > 0, "The authored south roof bay was not isolated.");
        string cutPath = Root + "/SouthVaultCutaway.asset";
        var stored = AssetDatabase.LoadAssetAtPath<Mesh>(cutPath);
        if (stored == null) { AssetDatabase.CreateAsset(cut, cutPath); stored = cut; }
        else { EditorUtility.CopySerialized(cut, stored); EditorUtility.SetDirty(stored); Object.DestroyImmediate(cut); }

        var enamel = Surface("Machine station enamel", new Color(.09f,.18f,.21f));
        var brass = Surface("Station ivory enamel on brass", new Color(.97f,.85f,.59f));
        var plates = new Renderer[4];
        string[] names = { "Bridge", "Bearing", "Optics", "Photography" };
        float wheelSide = Mathf.Sign(town.InverseTransformPoint(Find(town, "Pivot_FlywheelRotor").position).x);
        for (int i = 0; i < plates.Length; i++)
        {
            var stop = Find(town, "Stop_" + (char)('A' + i));
            Vector3 foot = town.InverseTransformPoint(stop.position);
            // Stand each sign outside its working aisle, on the approach side of the platform.
            // The bearing sign stands on the inner gallery approach. From the bridge
            // cradle the outside edge lies behind the large gear.
            float aisleOffset = i switch { 0 => 3f, 1 => -1.95f, 2 => 2.7f, _ => 4.7f };
            foot.x += (Mathf.Abs(foot.x) < .1f ? 1 : Mathf.Sign(foot.x)) * aisleOffset;
            foot.z += i switch { 1 => 4.7f, 3 => 3.8f, _ => 1.3f };
            float height = i switch { 1 => 4.45f, 2 => 7.75f, 3 => 9.15f, _ => 4.4f };
            var sign = new GameObject(names[i] + " station standard").transform;
            sign.SetParent(town, false);
            sign.localPosition = foot;
            Transform mounting = sign;
            Transform Piece(string label, Vector3 pos, Vector3 scale, Material material, PrimitiveType shape = PrimitiveType.Cube)
            {
                var p = GameObject.CreatePrimitive(shape).transform;
                p.name = label;
                p.SetParent(mounting, false);
                p.localPosition = mounting == sign ? pos : pos - Vector3.up * height;
                p.localScale = scale;
                p.GetComponent<Renderer>().sharedMaterial = material;
                Object.DestroyImmediate(p.GetComponent<Collider>());
                return p;
            }
            Piece("Iron standard", Vector3.up * (height * .5f), new Vector3(.13f,height,.13f), enamel);
            mounting = new GameObject("Inclined cast sign head").transform;
            mounting.SetParent(sign, false);
            mounting.localPosition = Vector3.up * height;
            mounting.localScale = Vector3.one * 1.45f;
            // Fixed rake and toe-in face the south approach at both machine scales.
            mounting.localRotation = Quaternion.Euler(-18f,wheelSide * 22f,0);
            Transform board;
            if (i == 1)
            {
                board = Piece("Round foundry plate", Vector3.up * height, new Vector3(1.85f,.07f,1.85f), enamel, PrimitiveType.Cylinder);
                board.localRotation = Quaternion.Euler(90f,0,0);
            }
            else if (i == 2)
            {
                board = Piece("Diamond optical plate", Vector3.up * height, new Vector3(1.48f,1.48f,.14f), enamel);
                board.localRotation = Quaternion.Euler(0,0,45f);
            }
            else
            {
                board = Piece("Enamel backplate", Vector3.up * height, new Vector3(2f,i == 0 ? 1.04f : 1.52f,.14f), enamel);
                if (i == 3)
                    Piece("Viewfinder hood", new Vector3(-.42f,height+.87f,0), new Vector3(.58f,.22f,.14f), enamel);
            }
            plates[i] = board.GetComponent<Renderer>();
            void Stroke(float x, float y, float endX, float endY)
            {
                Vector2 delta = new Vector2(endX-x,endY-y);
                var bar = Piece("Raised enamel mark", new Vector3((x+endX)*.5f,height+(y+endY)*.5f,.135f),
                    new Vector3(delta.magnitude+.10f,.17f,.145f), brass);
                bar.localRotation = Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            }
            switch (i)
            {
                case 0: // Two abutments and a deck.
                    Stroke(-.70f,-.31f,-.70f,.21f); Stroke(.70f,-.31f,.70f,.21f);
                    Stroke(-.70f,.14f,.70f,.14f); break;
                case 1: // Six-sided rim and a spoke on the inspection wheel.
                    for (int side=0; side<6; side++)
                    {
                        float a = side*Mathf.PI/3, b = (side+1)*Mathf.PI/3;
                        Stroke(.48f*Mathf.Cos(a),.48f*Mathf.Sin(a),.48f*Mathf.Cos(b),.48f*Mathf.Sin(b));
                    }
                    Stroke(-.45f,0,.45f,0); break;
                case 2: // Ground prism on its bench.
                    Stroke(-.55f,-.29f,0,.44f); Stroke(0,.44f,.55f,-.29f); Stroke(-.62f,-.29f,.62f,-.29f); break;
                case 3: // A plate camera with bellows.
                    Stroke(-.62f,-.29f,-.62f,.30f); Stroke(-.62f,.30f,.15f,.30f);
                    Stroke(-.62f,-.29f,.15f,-.29f); Stroke(.15f,-.29f,.15f,.30f);
                    Stroke(.15f,.14f,.59f,.32f); Stroke(.15f,-.14f,.59f,-.32f);
                    Stroke(.59f,-.32f,.59f,.32f); break;
            }
        }
        campaign.ConfigureMachineMap(vault, stored, plates);
    }

    static GameObject Import(string exports, string name)
    {
        string dest = Root + "/" + name;
        TownExportCopy.Ensure(Path.Combine(exports, name), dest);
        AssetDatabase.ImportAsset(dest, ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<GameObject>(dest)
            ?? throw new BuildFailedException("GLB import failed: " + name);
    }

    static Transform ExistingOrbit(Scene output, out Transform rock, out Transform meteors, out Transform origin)
    {
        var old = EditorSceneManager.OpenScene(PriorCampaign, OpenSceneMode.Additive);
        try
        {
            var campaign = old.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<MillInteriorStory>(true)).Single();
            var props = new SerializedObject(campaign);
            var oldCamera = (Transform)props.FindProperty("spaceView").objectReferenceValue;
            var oldRock = (Transform)props.FindProperty("asteroid").objectReferenceValue;
            var orbit = Object.Instantiate(oldCamera.root.gameObject).transform;
            SceneManager.MoveGameObjectToScene(orbit.gameObject, output);
            orbit.name = "Above Earth";
            rock = Find(orbit, oldRock.name);
            meteors = Find(orbit, "Meteor shower");
            origin = Find(orbit, oldCamera.name);
            var glove = orbit.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == "Player's giant hand");
            if (glove != null) glove.gameObject.SetActive(false);
            return orbit;
        }
        finally { EditorSceneManager.CloseScene(old, true); }
    }

    static Camera BuildDesktopToolsCamera(Camera view)
    {
        int layer = LayerMask.NameToLayer("Desktop tools");
        Require(layer >= 0, "Missing Desktop tools layer.");
        var overlay = new GameObject("Desktop tools camera").AddComponent<Camera>();
        overlay.transform.SetParent(view.transform, false);
        overlay.CopyFrom(view);
        overlay.cullingMask = 1 << layer;
        var data = overlay.GetUniversalAdditionalCameraData();
        data.renderType = CameraRenderType.Overlay;
        using (var settings = new SerializedObject(data))
        {
            var clear = settings.FindProperty("m_ClearDepth");
            Require(clear != null && clear.propertyType == SerializedPropertyType.Boolean,
                "URP overlay camera is missing its serialized Clear Depth setting.");
            clear.boolValue = false;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }
        Require(!data.clearDepth, "The desktop tools overlay must retain the world depth buffer.");
        view.GetUniversalAdditionalCameraData().cameraStack.Add(overlay);
        view.cullingMask &= ~overlay.cullingMask;
        return overlay;
    }

    static Camera View()
    {
        var observer = new GameObject("Seated observer (world-independent)");
        var camera = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
        camera.tag = "MainCamera";
        camera.transform.SetParent(observer.transform, false);
        camera.transform.localPosition = new Vector3(0,1.18f,0);
        camera.nearClipPlane = .022f;
        camera.farClipPlane = 285f;
        camera.fieldOfView = 60f;
        camera.clearFlags = CameraClearFlags.Skybox;
        camera.backgroundColor = new Color(.115f,.18f,.26f);
        camera.allowHDR = true;
        camera.allowMSAA = true;
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        return camera;
    }

    static void LightScene()
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.32f,.40f,.55f);
        RenderSettings.ambientEquatorColor = new Color(.32f,.25f,.21f);
        RenderSettings.ambientGroundColor = new Color(.19f,.11f,.08f);
        var key = new GameObject("Soft amber light", typeof(Light)).GetComponent<Light>();
        key.type = LightType.Directional;
        key.intensity = 1.28f;
        key.color = new Color(1f,.83f,.63f);
        key.shadows = LightShadows.Soft;
        key.transform.rotation = Quaternion.Euler(47,-37,-6);
        var fill = new GameObject("Cool skylight", typeof(Light)).GetComponent<Light>();
        fill.type = LightType.Directional;
        fill.intensity = .52f;
        fill.color = new Color(.55f,.74f,1f);
        fill.transform.rotation = Quaternion.Euler(35,145,0);
        string asset = Root + "/TownLook.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(asset);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, asset);
            var bloom = profile.Add<Bloom>();
            bloom.intensity.Override(.31f);
            bloom.threshold.Override(1.18f);
            AssetDatabase.AddObjectToAsset(bloom, profile);
            var tone = profile.Add<Tonemapping>();
            tone.mode.Override(TonemappingMode.Neutral);
            AssetDatabase.AddObjectToAsset(tone, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }
        var volume = new GameObject("Rebuilt city lighting grade", typeof(Volume)).GetComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    static Material Surface(string name, Color color, bool unlit = false)
    {
        string path = Root + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
        material.color = color;
        AssetDatabase.CreateAsset(material,path);
        return material;
    }

    static Transform BuildNegative(Transform town, out Transform reference)
    {
        var baseTable = Find(town,"Negative_ComparisonTable");
        // The authored mesh origin sits at street level. Seat both negatives on its real upper surface.
        float tabletop = baseTable.GetComponentsInChildren<Renderer>().Max(x => x.bounds.max.y);
        float plateLevel = baseTable.InverseTransformPoint(new Vector3(baseTable.position.x, tabletop, baseTable.position.z)).y + .009f;
        var film = Surface("Translucent photographic plate", new Color(.025f,.085f,.14f,.46f), unlit: true);
        film.SetFloat("_Surface",1);
        film.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
        film.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
        film.SetFloat("_ZWrite",0);
        film.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        film.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(film);
        var star = Surface("Photographic marks", new Color(.63f,.83f,.93f), unlit: true);
        var orbitMark = Surface("Asteroid plate trace", new Color(1f,.64f,.26f), unlit: true);
        Transform Plate(string label, float x, float y, Vector3 trace)
        {
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            panel.name = label;
            panel.SetParent(baseTable, false);
            panel.localPosition = new Vector3(x,y,-.085f);
            panel.localScale = new Vector3(.18f,.009f,.16f);
            panel.GetComponent<Renderer>().sharedMaterial = film;
            Object.DestroyImmediate(panel.GetComponent<Collider>());
            void Dot(Vector3 point, Material material)
            {
                var dot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                dot.transform.SetParent(panel, false);
                dot.transform.localPosition = point;
                dot.transform.localScale = new Vector3(.10f,.24f,.11f);
                dot.GetComponent<Renderer>().sharedMaterial = material;
                Object.DestroyImmediate(dot.GetComponent<Collider>());
            }
            Dot(new Vector3(-.22f,.527f,-.29f),star);
            Dot(new Vector3(.21f,.527f,.22f),star);
            Dot(trace,orbitMark);
            return panel;
        }
        reference = Plate("Last night's plate", .12f, plateLevel, new Vector3(-.27f,.527f,.07f));
        return Plate("Today's plate", -.12f, plateLevel, new Vector3(.04f,.527f,-.05f));
    }

    static void Residents(Transform town, Camera camera, GearTownCampaign campaign, string exports)
    {
        var pairs = new[]
        {
            ("A","Rafael","Ines","ResidentHale1","ResidentLuz1"),
            ("B","Sebastian","WeatherClerk","ResidentHale2","ResidentPell1"),
            ("C","Clockmaker","WeatherBookkeeper","ResidentAsh1","ResidentPell2"),
            ("D","Photographer","Luz","ResidentWu1","ResidentLuz2")
        };
        foreach (var (station, first, second, firstCue, secondCue) in pairs)
        {
            var seat = Find(town,"Stop_" + station);
            var forward = Vector3.ProjectOnPlane(Find(town,"LookTarget_" + station).position-seat.position,Vector3.up).normalized;
            var right = Vector3.Cross(Vector3.up,forward);
            var group = new GameObject(station + " · residents").transform;
            group.SetParent(town, false);
            group.position = seat.position + forward * 1.47f + right * .92f;
            var a = Actor(group, exports, first, -.34f, right, forward);
            var b = Actor(group, exports, second, .34f, right, forward);
            group.gameObject.AddComponent<GearTownConversation>().Configure(campaign,camera,a,b,firstCue,secondCue);
        }
    }

    static Transform Actor(Transform group, string exports, string role, float side, Vector3 right, Vector3 forward)
    {
        string file = role + "-idle.glb";
        var model = Object.Instantiate(Import(exports,file), group).transform;
        model.name = role;
        model.position = group.position + side * right;
        var bones = model.GetComponentsInChildren<Transform>(true);
        var left = bones.FirstOrDefault(b => b.name == "Left_Shoulder");
        var other = bones.FirstOrDefault(b => b.name == "Right_Shoulder");
        Vector3 facing = Vector3.forward;
        if (left != null && other != null)
        {
            Vector3 across = model.InverseTransformVector(other.position - left.position);
            Vector3 front = Vector3.Cross(across, Vector3.up);
            if (front.sqrMagnitude > .0001f) facing = front.normalized;
        }
        model.rotation = Quaternion.LookRotation(Mathf.Sign(-side)*right-forward*.85f)
            * Quaternion.Inverse(Quaternion.LookRotation(facing));
        var meshes = model.GetComponentsInChildren<Renderer>(true);
        Require(meshes.Length > 0, "Missing visible Tripo actor " + role);
        Bounds bounds = meshes[0].bounds;
        foreach (var mesh in meshes) bounds.Encapsulate(mesh.bounds);
        model.localScale *= 1.64f / Mathf.Max(.01f,bounds.size.y);
        bounds = meshes[0].bounds;
        foreach (var mesh in meshes) bounds.Encapsulate(mesh.bounds);
        model.position += Vector3.up * (group.position.y-bounds.min.y);
        var imported = AssetDatabase.LoadAllAssetsAtPath(Root+"/"+file).OfType<AnimationClip>().FirstOrDefault();
        if (imported != null)
        {
            string path = Root + "/" + role + "-Idle.anim";
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (idle == null)
            {
                idle = Object.Instantiate(imported);
                idle.legacy = true;
                idle.wrapMode = WrapMode.Loop;
                AssetDatabase.CreateAsset(idle,path);
            }
            var animation = model.GetComponent<Animation>();
            if (animation == null) animation = model.gameObject.AddComponent<Animation>();
            animation.clip = idle;
            animation.playAutomatically = true;
            animation.wrapMode = WrapMode.Loop;
            animation.AddClip(idle,"Idle");
        }
        return model;
    }

    static Transform Find(Transform parent, string name) => parent.GetComponentsInChildren<Transform>(true)
        .FirstOrDefault(x => x.name == name || x.name == name + ".001")
        ?? throw new BuildFailedException("Missing scene node " + name);

    static string Option(string name)
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i+1] : null;
    }

    static void Require(bool valid, string error)
    {
        if (!valid) throw new BuildFailedException(error);
    }
}
