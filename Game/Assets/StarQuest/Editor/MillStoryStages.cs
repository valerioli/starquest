using System;
using System.Linq;
using StarQuest;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal static partial class MillStoryStages
{
    private const string Models = "Assets/StarQuest/GeneratedInterior/StoryModels";
    // Where the walkable city sits inside the tabletop model (for matching 1x / scale-model review captures).
    internal static Transform ScaleRoot;
    internal static Vector3 ScaleCenter;
    internal static GameObject Table;
    internal const float ScaleFactor = .142f;
    internal static Vector3 WheelAxis;
    internal static Transform Wheel, TableWheel;

    public static MillInteriorStory Assemble(GameObject city, Transform[] parts, MillInteriorWalkthrough walker,
        MillBridgeRepair bridge, Camera view)
    {
        Transform Find(string name) => parts.Single(part => part.name == name);
        Vector3 origin = Find("SQ_Probe_Stone1Crown").position;
        Vector3 east = Vector3.ProjectOnPlane(Find("SQ_Probe_Stone1East").position - origin, Vector3.up).normalized;
        Vector3 north = Vector3.ProjectOnPlane(Find("SQ_Probe_Stone2Crown").position - origin, Vector3.up).normalized;
        Vector3 P(float x, float y, float z) => origin + east*x + north*(y-9.6f) + Vector3.up*(z-1.035f);
        var wood = TexMaterial("Worktable walnut", new Color(1.15f,1.1f,1.05f), 0, .42f, MillTextures.Walnut("Walnut"));
        wood.SetTextureScale("_BaseMap", new Vector2(3, 3));
        var plaster = Material("Workshop chalk", new Color(.41f,.42f,.36f), 0, .19f);
        var bronze = Material("Brushed brass", new Color(.65f,.38f,.15f), .48f, .42f);
        var steel = Material("Blue enamel iron", new Color(.065f,.16f,.18f), .41f, .34f);
        var brick = Material("Outer soot-red stock brick", new Color(.31f,.144f,.092f), 0, .21f);
        var flagMat = Material("Signal vermilion", new Color(.72f,.13f,.067f), .05f, .20f);
        var stone = Material("Quay sandstone", new Color(.41f,.37f,.30f), 0, .19f);
        var paving = Material("Graphite street setts", new Color(.19f,.23f,.22f), 0, .22f);
        var light = Material("Lamp phosphor", new Color(.38f,.76f,.75f), 0, .26f, new Color(.42f,1.13f,.91f));

        var table = Node("Tabletop · mill and surrounding boroughs", null, new Vector3(140,0,0));
        Block(table, "Walnut worktop", Vector3.down*.14f, new Vector3(19,.28f,15), wood);
        Block(table, "Brick wainscot backdrop", new Vector3(0,3,-7.55f), new Vector3(23,7,.21f), brick);
        for (int row=0; row<15; row++)
            for (int col=0; col<23; col++)
                Block(table, "Workshop brick course", new Vector3(-10.7f+col*.96f+.47f*(row%2),.25f+row*.42f,-7.406f),
                    new Vector3(.934f,.388f,.084f), row%6 == 1 && col%4 == 0 ? plaster : brick);
        // The tray is deep enough to hold the city's canal and quays at true scale. Under the mill shell it is open:
        // there the scale model's own streets, quays and canal bed are the floor, exactly as at 1x.
        Vector3 center = P(0,14,0);
        var shell = new[]{"East shell and rear wall","West shell panels","West vault skin and ribs","East vault skin and ribs"}
            .Select(name => parts.SingleOrDefault(part => part.name == name)).Where(part => part != null)
            .SelectMany(part => part.GetComponentsInChildren<MeshRenderer>(true)).Select(renderer => renderer.bounds)
            .Aggregate((all, next) => { all.Encapsulate(next); return all; });
        const float model = .142f, trayLift = .72f;
        var hole = Rect.MinMaxRect((shell.min.x-center.x)*model+.03f, (shell.min.z-center.z)*model+.03f,
            (shell.max.x-center.x)*model-.03f, (shell.max.z-center.z)*model-.03f);
        var cityBase = Node("Town survey tray", table, new Vector3(0,trayLift,-.42f));
        Frame(cityBase, "Oak tray", -.4f, .64f, new Vector2(16.2f,10.4f), hole, wood);
        Frame(cityBase, "Stone borough foundation", -.075f, .19f, new Vector2(15.85f,10.08f), hole, stone);
        Block(cityBase, "Scale model bed", new Vector3(hole.center.x,-.7f,hole.center.y), new Vector3(hole.width,.02f,hole.height),
            Material("Model bed shadow", new Color(.03f,.035f,.04f), 0, .1f));
        var (flagTex, flagNormal) = MillTextures.Flagstone("Flagstone", 13);
        var flagA = TexMaterial("Borough flagstones", Color.white, 0, .3f, flagTex, flagNormal, .8f);
        var flagB = TexMaterial("Borough flagstones - worn", new Color(.82f,.8f,.76f), 0, .34f, flagTex, flagNormal, .8f);
        var flagC = TexMaterial("Borough flagstones - pale", new Color(1.12f,1.08f,1.0f), 0, .28f, flagTex, flagNormal, .8f);
        var setts = new[] { flagA, flagB, flagC };
        for (int row=0; row<28; row++)
        {
            float z = -4.78f + row*.355f;
            for (int side=-1; side<=1; side+=2)
                for (int col=0; col<10; col++)
                {
                    float x = side*(3.03f+col*.47f);
                    var material = setts[(row*29 + col*7 + row*col)%13 == 0 ? 1 : (row+col*5)%11==0 ? 2 : 0];
                    Block(cityBase, "Borough sandstone flagstone", new Vector3(x,.024f,z), new Vector3(.448f,.02f,.337f), material);
                }
        }
        CombineSurface(table,"Workshop brick course","Workshop masonry");
        CombineSurface(cityBase,"Borough sandstone flagstone","British boroughs flagstones");

        var miniature = Node("Existing mill shell and landmarks", cityBase, Vector3.up*.05f);
        var groups = new[]{"Shared clock tower","Shared exposed flywheel","Shared scale-lamp optical transmitter",
            "East shell and rear wall","West shell panels","West vault skin and ribs","East vault skin and ribs",
            "Exterior chimneys","Front service end","RivetedServiceHatch","Finished shared vault",MillFlywheel.Bearings};
        var copied = new System.Collections.Generic.HashSet<MeshRenderer>();
        var sourceWheel = Find("Shared exposed flywheel");
        var wheelAxis = MillFlywheel.Seat(city, sourceWheel, steel, bronze, P(0,10,0).y);
        WheelAxis = wheelAxis; Wheel = sourceWheel;
        var tabletopWheel = Node("Tabletop flywheel axle",miniature,(sourceWheel.position-center)*.142f);
        foreach (string name in groups)
        {
            var source = parts.SingleOrDefault(part => part.name == name) ?? city.transform.Find(name);
            if (source == null)
                continue;
            var groupRoot = source == sourceWheel ? tabletopWheel : miniature;
            var reference = source == sourceWheel ? sourceWheel.position : center;
            foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.enabled && copied.Add(renderer))
                {
                    var clone = CloneMesh(renderer, groupRoot, (renderer.transform.position-reference)*.142f, .142f);
                    var cloneRenderer = clone.GetComponent<MeshRenderer>();
                    cloneRenderer.sharedMaterials = cloneRenderer.sharedMaterials.Select(Lifted).ToArray();
                }
        }
        if (copied.Count < 24)
            throw new BuildFailedException("Missing the mill's exterior landmarks in the tabletop scene.");
        var homes = parts.Where(part => part.name.StartsWith("SQ_Home_", StringComparison.Ordinal))
            .OrderBy(part => part.name).Select(part => part.GetComponent<MeshRenderer>()).ToArray();
        if (homes.Length != 66)
            throw new BuildFailedException("The tabletop perimeter requires the 66 British house sources.");
        BuildTerraces(cityBase, homes.Length);
        // The tabletop mill is a true scale model of the walkable city: the canal, both stone bridges, the
        // galleries, stairs and the 66 interior houses sit inside the shell at the same 1:7 scale as the
        // landmarks, so what the giant sees through the side opening is exactly where the small player walks.
        // Only what stands inside the shell belongs in the model: backdrop facades and props placed beyond the
        // walls (hidden behind them at 1x) would otherwise poke out of the tabletop mill.
        float street = P(0,10,0).y;
        bool InFootprint(Vector3 point) => point.x > shell.min.x && point.x < shell.max.x && point.z > shell.min.z && point.z < shell.max.z;
        // Whole pieces inside the shell, plus the canal bed and ground slabs that run under its walls.
        bool Inside(Bounds b) => b.max.y < shell.max.y + .4f && (b.min.x > shell.min.x - .4f && b.max.x < shell.max.x + .4f
            && b.min.z > shell.min.z - .4f && b.max.z < shell.max.z + .4f || InFootprint(b.center) && b.max.y < street - .3f);
        float deepest = (shell.min.y - center.y) * model + .05f;
        Debug.Log($"STARQUEST SCALE MODEL depth: city floor at {(street-center.y)*model+.05f:0.000}, lowest point {deepest:0.000}, tray floor -0.72.");
        bool HasMesh(MeshRenderer renderer) => renderer.enabled && renderer.TryGetComponent<MeshFilter>(out var filter)
            && filter.sharedMesh != null;
        var spanSources = new[] { Find("SQ_Vis_RemovableDeck"), Find("SQ_Vis_RemovableRails") }
            .SelectMany(part => part.GetComponentsInChildren<MeshRenderer>(true)).Where(HasMesh).ToArray();
        if (spanSources.Length == 0)
            throw new BuildFailedException("The removable bridge has no visible meshes.");
        var bounds = spanSources.Select(renderer => renderer.bounds).Aggregate((all, next) => { all.Encapsulate(next); return all; });
        Vector3 socketWorld = new(bounds.center.x, Find("SQ_Probe_Bridge").position.y, bounds.center.z);
        var socket = Node("Bridge fitting socket", miniature, (socketWorld - center) * model);
        var tableSpan = Node("Lift-out bridge span", miniature, socket.localPosition - north * .50f + Vector3.up * .09f);
        CombineScaled(tableSpan, spanSources, socketWorld, model, "Miniature removable bridge", 1);
        var guide = Node("Bridge fitting marks", socket, Vector3.zero);
        foreach (float side in new[] { -1f, 1f })
        {
            Block(guide, "Lit bridge seat", east * (.14f * side) + Vector3.up * .016f, new Vector3(.018f,.013f,.28f), light)
                .rotation = Quaternion.LookRotation(north, Vector3.up);
        }
        Vector3 work = table.InverseTransformPoint(socket.position);
        var bridgeCam = Shot(table, "Bridge fitting view", work - north * .98f + east * .16f + Vector3.up * .95f,
            work - north * .22f + Vector3.up * .04f);
        // A nearby lamp picks out the miniature ironwork inside the roof and outer shell.
        var fittingLamp = Node("Bridge fitting lamp", guide, Vector3.up * .36f).gameObject.AddComponent<Light>();
        fittingLamp.type = LightType.Point; fittingLamp.color = new Color(1f, .78f, .49f);
        fittingLamp.range = 1.25f; fittingLamp.intensity = 1.8f;
        var candidates = city.GetComponentsInChildren<MeshRenderer>(true)
            .Where(renderer => HasMesh(renderer) && !copied.Contains(renderer) && !spanSources.Contains(renderer))
            .ToArray();
        var interior = candidates.Where(renderer => Inside(renderer.bounds)).ToArray();
        foreach (var outside in candidates.Except(interior).Take(40))
            Debug.Log($"STARQUEST SCALE MODEL leaves out {outside.name} ({outside.bounds.center}, {outside.bounds.size}) beyond the shell.");
        CombineScaled(Node("Scale model of the walkable city", miniature, Vector3.zero), interior, center, .142f,
            "Miniature city");

        // The lamp and service items stand on the forecourt setts in front of the mill (they were sunk inside
        // the tray before, which hid the wrist mark, the telegram and most of the lens).
        var storyDesk = Node("The lamp and service items", table, new Vector3(2.60f,trayLift+.045f,3.78f));
        var lamp = Model(storyDesk,"ScaleLampBody",new Vector3(.69f,.15f,.24f),1.54f);
        lamp.localRotation = Quaternion.Euler(0,-28,0);
        var lens = Model(storyDesk,"ShortFocusLens",new Vector3(1.57f,.17f,-.29f),.39f).gameObject;
        var wedge = Model(storyDesk,"JammedWedge",new Vector3(-.46f,.09f,-.43f),.35f).gameObject;
        var flag = Model(storyDesk,"InspectionFlag",new Vector3(-.63f,.22f,-.55f),.64f).gameObject;
        Block(storyDesk,"Emergency telegram",new Vector3(-1.42f,.043f,.1f),new Vector3(.68f,.026f,.95f),plaster);
        var wrist = Orb(storyDesk,"Wrist target",new Vector3(1.51f,.075f,.64f),new Vector3(.21f,.028f,.21f),light);
        var tableCam = Shot(table,"Tabletop view",new Vector3(9.6f,6.7f,7.5f),new Vector3(.8f,.52f,.37f));
        // Work-mat framing for every tabletop task: the lamp, wrist mark, span, wedge and lens fill the frame
        // with the mill and boroughs behind them.
        var benchCam = Shot(table,"Workbench view",storyDesk.localPosition+new Vector3(.95f,2.45f,3.55f),
            storyDesk.localPosition+new Vector3(-.15f,.05f,-.55f));

        var fixtures = Node("Inspection and rooftop fixtures", city.transform, -city.transform.position);
        var roof = P(10.1f,29.7f,29.2f);
        var roofDeck = Block(fixtures,"Clock tower roof observation deck",roof-Vector3.up*.15f,new Vector3(4.1f,.30f,3.15f),wood);
        roofDeck.gameObject.AddComponent<BoxCollider>();
        for (int i=0;i<12;i++)
            Block(fixtures,"Roof deck oak board",roof+east*((i-5.5f)*.337f),
                new Vector3(.32f,.035f,3.11f),wood);
        foreach (int side in new[]{-1,1})
        {
            var longRail = Block(fixtures,"Roof rail",roof+east*(side*2.02f)+Vector3.up*.47f,
                new Vector3(.095f,.95f,3.15f),steel);
            longRail.gameObject.AddComponent<BoxCollider>();
            var endRail = Block(fixtures,"Roof end rail",roof+north*(side*1.54f)+Vector3.up*.47f,
                new Vector3(4.1f,.95f,.095f),steel);
            endRail.gameObject.AddComponent<BoxCollider>();
        }
        var roofSpawn = Node("Roof hoist arrival",fixtures,roof-north*1.02f-east*.72f);
        // The player stands square to the plate desk; the photographer waits to the side instead of
        // sharing the same spot (which put the camera inside the character).
        var photo = Node("Photographer action",fixtures,roof+east*.29f+north*.50f);
        var plates = Node("Plate desk view",fixtures,roof+east*.29f+north*1.03f+Vector3.up*.98f);
        // The photographer is a rigged cast member: idle loop, and during the plates dialog he turns to the player
        // and gestures (MillDialogNpc). Falls back to the posed static model when the rig is not generated.
        Transform observer;
        MillRigWalker photographerRig = null;
        var observerNode = Node("Photographer",fixtures,roof+east*1.42f+north*.34f);
        photographerRig = RigActor(observerNode,"Photographer",1.6f,new System.Random(7));
        if (photographerRig != null)
            observer = observerNode;
        else
        {
            Object.DestroyImmediate(observerNode.gameObject);
            observer = Model(fixtures,"ShadowPhotographer-idle",roof+east*1.42f+north*.34f+Vector3.up*.78f,1.60f);
            // Static fallback until his own walk/idle/turn land: a reviewed idle pose with the arms lowered.
            var portraitClip = AssetDatabase.LoadAllAssetsAtPath($"{Models}/ShadowPhotographer-idle.glb").OfType<AnimationClip>().FirstOrDefault();
            if (portraitClip != null)
                portraitClip.SampleAnimation(observer.GetChild(0).gameObject, portraitClip.length*.28f);
            var shoulders = observer.GetComponentsInChildren<Transform>();
            foreach (string side in new[]{"Left", "Right"})
            {
                var shoulder = shoulders.FirstOrDefault(joint => joint.name == side+"_UpperArm");
                var elbow = shoulders.FirstOrDefault(joint => joint.name == side+"_LowerArm");
                if (shoulder == null || elbow == null) continue;
                Vector3 extended = elbow.position-shoulder.position;
                if (Mathf.Abs(extended.normalized.y) < .35f)
                    shoulder.rotation = Quaternion.FromToRotation(extended, Vector3.down + north*.27f)*shoulder.rotation;
            }
        }
        var body = observer.gameObject.AddComponent<CapsuleCollider>();
        body.radius = .26f; body.height = 1.6f;
        if (photographerRig != null)
            body.center = Vector3.up*.8f;
        observer.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(photo.position-observer.position,Vector3.up),Vector3.up);
        Block(fixtures,"Plate comparison desk",roof+east*.29f+north*1.03f+Vector3.up*.47f,new Vector3(.88f,.94f,.47f),steel);
        for (int i=0;i<2;i++)
        {
            Block(fixtures,"Astronomical plate",roof+east*(.04f+.45f*i)+north*1.03f+Vector3.up*.98f,
                new Vector3(.38f,.045f,.34f),bronze);
            Orb(fixtures,"Tracked asteroid mark",roof+east*(.01f+.54f*i)+north*(1.0f-.04f*i)+Vector3.up*1.011f,
                new Vector3(.041f,.013f,.041f),flagMat);
        }
        // A brass refractor aimed at the incoming asteroid instead of a flat slab.
        Vector3 scopeAt = roof-east*.76f+north*.63f+Vector3.up*1.08f;
        Vector3 scopeAim = (P(13.6f,47,34.3f)-scopeAt).normalized;
        var scope = Primitive(fixtures,"Roof telescope",PrimitiveType.Cylinder,scopeAt,new Vector3(.17f,.5f,.17f),bronze);
        scope.rotation = Quaternion.FromToRotation(Vector3.up,scopeAim);
        var objective = Primitive(fixtures,"Telescope objective",PrimitiveType.Cylinder,scopeAt+scopeAim*.5f,
            new Vector3(.22f,.06f,.22f),steel);
        objective.rotation = scope.rotation;
        var eyepiece = Primitive(fixtures,"Telescope eyepiece",PrimitiveType.Cylinder,scopeAt-scopeAim*.53f,
            new Vector3(.07f,.07f,.07f),steel);
        eyepiece.rotation = scope.rotation;
        Block(fixtures,"Telescope pedestal",roof-east*.76f+north*.63f+Vector3.up*.47f,new Vector3(.24f,.94f,.24f),steel);
        var star = Material("Stars",new Color(.79f,.81f,.92f),0,0,new Color(.95f,1f,1.32f));
        var roofLight = new GameObject("Observatory lamp",typeof(Light));
        roofLight.transform.SetParent(fixtures,false);
        roofLight.transform.position = roof+north*1.35f+Vector3.up*2.35f;
        var glass = roofLight.GetComponent<Light>();
        glass.type = LightType.Point; glass.color = new Color(.53f,.72f,1); glass.intensity = 4.8f; glass.range = 7f;
        var roofSky = new System.Random(104);
        for (int i=0;i<42;i++)
        {
            float x=-16+(float)roofSky.NextDouble()*37;
            float z=29.65f+(float)roofSky.NextDouble()*10;
            Orb(fixtures,"Stars over the observatory",P(x,46+(float)roofSky.NextDouble()*8,z),Vector3.one*.085f,star);
        }
        var asteroidAsset = Resources.Load<GameObject>("StarQuestTripo/Asteroid/Asteroid");
        if (asteroidAsset == null)
            throw new BuildFailedException("Missing the Tripo asteroid.");
        PlaceModel(fixtures,asteroidAsset,P(13.6f,47,34.3f),.78f).name = "Incoming asteroid beyond the roof";
        Block(fixtures,"Clock tower hoist switch",P(3.93f,24.74f,6.79f),new Vector3(.19f,.28f,.10f),bronze);
        Model(fixtures,"TransmissionKey",P(-5.47f,20.75f,6.91f),.25f);
        Block(fixtures,"Locating key support",P(-5.47f,20.77f,6.47f),new Vector3(.33f,.84f,.25f),steel);

        var space = Node("Above Earth",null,new Vector3(-140,9,0));
        // NASA imagery (public domain, see Assets/StarQuest/Earth/SOURCES.txt): day surface, city lights, water mask.
        Texture2D Map(string file, int desktop, int android, bool linear = false)
        {
            string path = $"Assets/StarQuest/Earth/{file}";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.maxTextureSize = desktop;
            importer.sRGBTexture = !linear;
            importer.anisoLevel = 8;
            importer.mipmapEnabled = true;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = android, format = TextureImporterFormat.ASTC_6x6 });
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        var earthShader = Shader.Find("StarQuest/Earth");
        if (earthShader == null)
            throw new BuildFailedException("Missing the StarQuest Earth shader.");
        Material EarthMaterial(string name)
        {
            string path = $"{Models}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(earthShader) { name = name }; AssetDatabase.CreateAsset(material, path); }
            material.shader = earthShader;
            return material;
        }
        var ocean = EarthMaterial("Earth surface");
        ocean.SetTexture("_DayMap", Map("Earth-Day-4k.jpg", 4096, 2048));
        ocean.SetTexture("_NightMap", Map("Earth-Night-4k.jpg", 4096, 2048));
        ocean.SetTexture("_WaterMask", Map("Earth-WaterMask-2k.png", 2048, 1024, true));
        ocean.SetFloat("_NightStrength", 1.3f); ocean.SetFloat("_Glint", .45f); ocean.SetFloat("_Exposure", 1.35f);
        ocean.SetFloat("_Mode", 0); ocean.SetFloat("_SrcBlend", 1); ocean.SetFloat("_DstBlend", 0); ocean.SetFloat("_ZWrite", 1);
        ocean.renderQueue = (int)RenderQueue.Geometry;
        EditorUtility.SetDirty(ocean);
        var globe = MillMeshKit.Globe(Models);
        var planet = Orb(space,"Earth",new Vector3(-4,-5.1f,12),Vector3.one*13.3f,ocean);
        planet.GetComponent<MeshFilter>().sharedMesh = globe;
        planet.localRotation = Quaternion.Euler(17,79,-21);
        planet.gameObject.AddComponent<MillSpaceMotion>().Configure(Vector3.up, .35f, false);
        var cloudMaterial = EarthMaterial("Earth clouds");
        cloudMaterial.SetTexture("_CloudMap", MillTextures.Clouds("Earth-Clouds"));
        cloudMaterial.SetFloat("_Mode", 1);
        cloudMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); cloudMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        cloudMaterial.SetFloat("_ZWrite", 0);
        cloudMaterial.renderQueue = (int)RenderQueue.Transparent - 10;
        EditorUtility.SetDirty(cloudMaterial);
        var clouds = Orb(planet,"Cloud shell",Vector3.zero,Vector3.one*1.012f,cloudMaterial);
        clouds.GetComponent<MeshFilter>().sharedMesh = globe;
        clouds.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        clouds.gameObject.AddComponent<MillSpaceMotion>().Configure(Vector3.up, .6f, false);
        var airShader = Shader.Find("StarQuest/Atmosphere");
        if (airShader == null)
            throw new BuildFailedException("Missing the StarQuest atmosphere shader.");
        const string airPath = Models+"/Earth atmosphere.mat";
        var air = AssetDatabase.LoadAssetAtPath<Material>(airPath);
        if (air == null)
        {
            air = new Material(airShader) { name = "Earth atmosphere" };
            AssetDatabase.CreateAsset(air,airPath);
        }
        air.shader = airShader;
        air.SetColor("_Color",new Color(.34f,.64f,1f));
        air.SetFloat("_Power",3.2f);
        air.SetFloat("_Strength",1.6f);
        EditorUtility.SetDirty(air);
        var limb = Orb(planet,"Atmosphere limb",Vector3.zero,Vector3.one*1.035f,air);
        limb.GetComponent<MeshFilter>().sharedMesh = globe;
        limb.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var cosmosCam = Shot(space,"Orbit camera",Vector3.zero,new Vector3(0,0,11));
        var asteroid = PlaceModel(space, asteroidAsset, new Vector3(.38f,1.0f,9.25f), 2.54f);
        // The asteroid is back-lit by the sun: give it a hot rim so the target of the flick reads against space.
        var rimShader = Shader.Find("StarQuest/Spectral");
        var rimPath = $"{Models}/Asteroid sun rim.mat";
        var rim = AssetDatabase.LoadAssetAtPath<Material>(rimPath);
        if (rim == null) { rim = new Material(rimShader) { name = "Asteroid sun rim" }; AssetDatabase.CreateAsset(rim, rimPath); }
        rim.shader = rimShader;
        rim.SetColor("_Color", new Color(1f, .72f, .42f));
        rim.SetFloat("_Edge", 1.6f); rim.SetFloat("_Fill", .03f); rim.SetFloat("_Power", 3.4f);
        EditorUtility.SetDirty(rim);
        foreach (var piece in asteroid.GetComponentsInChildren<MeshRenderer>())
        {
            var rimShell = new GameObject("Sun rim", typeof(MeshFilter), typeof(MeshRenderer));
            rimShell.transform.SetParent(piece.transform, false);
            rimShell.transform.localScale = Vector3.one * 1.015f;
            rimShell.GetComponent<MeshFilter>().sharedMesh = piece.GetComponent<MeshFilter>().sharedMesh;
            rimShell.GetComponent<MeshRenderer>().sharedMaterial = rim;
            rimShell.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        var meteor = Material("Meteor tails",new Color(.98f,.64f,.32f),0,.32f,new Color(2.5f,1.25f,.48f));
        var rng = new System.Random(392);
        // Stars come from the NASA star-field sky (MillLook), not from spheres.
        var fragments = Node("Meteor shower",space,new Vector3(.48f,1.08f,9.25f));
        for (int i=0;i<32;i++)
        {
            var ray = Node("Meteor",fragments,new Vector3((i%5-2)*.18f,(i%7-3)*.16f,(i%3)*.18f));
            ray.localRotation = Quaternion.LookRotation(new Vector3(.28f+(float)rng.NextDouble()*.9f,-.11f-(float)rng.NextDouble()*.45f,1.25f));
            Orb(ray,"Fragment",Vector3.zero,Vector3.one*.06f,meteor);
        }
        MeteorShower(fragments, (new Vector3(-4,-5.1f,12)-new Vector3(.48f,1.08f,9.25f)).normalized);
        var glove = Material("Pilot leather",new Color(.38f,.188f,.105f),.04f,.3f);
        var hand = Node("Player's giant hand",space,new Vector3(1.27f,-.94f,2.62f));
        hand.localRotation = Quaternion.Euler(-15,-17,-26);
        Orb(hand,"Palm",Vector3.zero,new Vector3(.65f,.56f,.19f),glove);
        for(int finger=0;finger<4;finger++)
        {
            var digit = Orb(hand,"Finger",new Vector3(-.21f+.139f*finger,.29f+.025f*(finger%3),.015f),
                new Vector3(.133f,.42f+.09f*(finger%3),.13f),glove);
            digit.localRotation = Quaternion.Euler(0,0,9-6*finger);
        }
        var thumb = Orb(hand,"Thumb",new Vector3(-.32f,-.05f,.03f),new Vector3(.17f,.39f,.16f),glove);
        thumb.localRotation = Quaternion.Euler(0,0,52);
        Block(hand,"Wrist band",Vector3.down*.27f,new Vector3(.45f,.19f,.19f),bronze);
        SpectralHand(hand);

        var stations = new Transform[(int)MillInteriorStory.Beat.Victory+1];
        stations[2] = Find("SQ_Path_RepairEast");
        stations[6] = Node("Bearing check",fixtures,P(-3.55f,20.35f,6.045f));
        stations[7] = Node("Seat key",fixtures,P(-4.58f,20.35f,6.045f));
        stations[8] = Find("SQ_Probe_Inspection");
        stations[12] = Find("SQ_Probe_Clockroom");
        stations[13] = Node("Roof hoist target",fixtures,P(4.42f,24.72f,6.045f));
        var story = new GameObject("StarQuest campaign").AddComponent<MillInteriorStory>();
        // Trip 1 starts on the street; trip 2 at the stair landing on the way to the transmission bridge;
        // trip 3 at the top of the stairs facing the clock room. All three are verified walkable floor probes.
        var tripStarts = new[]{ Find("SQ_Spawn"), Find("SQ_Probe_Landing"), Find("SQ_Probe_Turn") };
        var tripFacings = new[]{ Find("SQ_Look"), Find("SQ_Probe_Turn"), Find("SQ_Probe_Clockroom") };
        story.Configure(walker,bridge,view,new[]{table.gameObject,city,space.gameObject},tableCam,benchCam,cosmosCam,
            asteroid,stations,tripStarts,tripFacings,sourceWheel,tabletopWheel,wheelAxis,
            flag,tableSpan.gameObject,wedge,lens,fragments.gameObject,hand,wrist,
            Shader.Find("StarQuest/Scale Transition"),roofSpawn,plates,photo);
        story.SetBridgeRoute(Find("SQ_Probe_Street"));
        story.SetBridgeAssembly(socket, bridgeCam, guide.gameObject);
        walker.BindStory(story);
        var handsOn = story.gameObject.AddComponent<MillHandsOn>();
        handsOn.Configure(story, view, tableSpan, wedge.transform, lens.transform, lamp, hand, asteroid);
        story.AttachHandsOn(handsOn);
        // Named speakers on their own rigs: each turns to what their prompt is about, indicates it, then listens.
        if (photographerRig != null)
            observer.gameObject.AddComponent<MillDialogNpc>().Configure(story, photographerRig, walker.transform, plates, 1,
                MillInteriorStory.Beat.Photograph, MillInteriorStory.Beat.ReturnThird);
        var speakers = new System.Random(31);
        void Speaker(string file, Transform parent, Vector3 at, float height, Transform subject, int world, params MillInteriorStory.Beat[] beats)
        {
            var node = Node(file + " (speaker)", parent, Vector3.zero);
            node.position = at;
            var rig = RigActor(node, file, height, speakers);
            if (rig == null) { Object.DestroyImmediate(node.gameObject); return; }
            Vector3 look = Vector3.ProjectOnPlane(subject.position - at, Vector3.up);
            if (look.sqrMagnitude > 1e-4f) node.rotation = Quaternion.LookRotation(look, Vector3.up);
            node.gameObject.AddComponent<MillDialogNpc>().Configure(story, rig, walker.transform, subject, world, beats);
        }
        var keyAt = Node("Transmission key point", fixtures, P(-5.47f,20.75f,6.91f));
        var bench = Node("Calibration instrument point", fixtures, stations[12].position + Vector3.up*.95f);
        Speaker("Ines", storyDesk, storyDesk.TransformPoint(new Vector3(.25f,0,-.62f)), .24f, lamp, 0, MillInteriorStory.Beat.ShrinkFirst);
        Speaker("Rafael", fixtures, P(5.25f,20.35f,6.045f), 1.62f, Find("SQ_Probe_Bridge"), 1, MillInteriorStory.Beat.InspectBridge, MillInteriorStory.Beat.ReturnFirst);
        Speaker("Sebastian", fixtures, P(-2.6f,20.81f,6.045f), 1.7f, keyAt, 1, MillInteriorStory.Beat.AlignBearing,
            MillInteriorStory.Beat.InsertKey, MillInteriorStory.Beat.RaiseFlag, MillInteriorStory.Beat.ReturnSecond);
        // The clockmaker stands at the left end of his bench in plain view of the doorway (the owner found the room empty).
        Vector3 doorEye = Find("SQ_View_Clockroom").position, benchAt = Find("SQ_ViewTarget_Clockroom").position;
        Vector3 inward = Vector3.ProjectOnPlane(benchAt - doorEye, Vector3.up).normalized;
        Vector3 leftward = Vector3.Cross(inward, Vector3.up);
        Vector3 clockmakerAt = benchAt - inward * .7f + leftward * .55f;
        clockmakerAt.y = stations[12].position.y;
        Speaker("Clockmaker", fixtures, clockmakerAt, 1.58f, bench, 1, MillInteriorStory.Beat.Calibrate, MillInteriorStory.Beat.Photograph);
        BuildStreetLife(cityBase, story, tabletopWheel, MillFlywheel.Radius * .142f);
        ScaleRoot = miniature; ScaleCenter = center; Table = table.gameObject; TableWheel = tabletopWheel;
        MillLook.Apply(table.gameObject, city, space.gameObject, view, story, walker, parts, P, miniature, center, model,
            guide.gameObject);
        table.gameObject.SetActive(false);
        space.gameObject.SetActive(false);
        return story;
    }

    // The shell's blue-black iron reads at 1x under lamps but goes flat black on the lit tabletop; the giant's
    // view gets a slightly lifted, glossier copy of the darkest materials so panels, ribs and rivets read.
    private static readonly System.Collections.Generic.Dictionary<Material, Material> lifted = new();

    private static Material Lifted(Material source)
    {
        if (source == null || !source.HasProperty("_BaseColor"))
            return source;
        if (lifted.TryGetValue(source, out var known))
            return known;
        Color color = source.GetColor("_BaseColor");
        float luminance = color.r*.3f + color.g*.59f + color.b*.11f;
        if (luminance >= .12f)
            return lifted[source] = source;
        string path = $"{Models}/Tabletop - {MillMeshKit.Safe(source.name)}.mat";
        var copy = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (copy == null)
        {
            copy = new Material(source);
            AssetDatabase.CreateAsset(copy, path);
        }
        copy.CopyPropertiesFromMaterial(source);
        float gain = Mathf.Min(4.5f, .17f / Mathf.Max(luminance, .012f));
        var boosted = new Color(color.r*gain, color.g*gain, color.b*gain, color.a);
        copy.SetColor("_BaseColor", Color.Lerp(boosted, new Color(.13f,.16f,.21f), luminance < .03f ? .6f : 0));
        if (copy.HasProperty("_Smoothness"))
            copy.SetFloat("_Smoothness", Mathf.Max(copy.GetFloat("_Smoothness"), .55f));
        EditorUtility.SetDirty(copy);
        return lifted[source] = copy;
    }

    private static void SpectralHand(Transform hand)
    {
        var shader = Shader.Find("StarQuest/Spectral");
        if (shader == null)
            throw new BuildFailedException("Missing the StarQuest spectral shader.");
        string path = $"{Models}/Giant hand light.mat";
        var light = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (light == null) { light = new Material(shader) { name = "Giant hand light" }; AssetDatabase.CreateAsset(light, path); }
        light.shader = shader;
        light.SetColor("_Color", new Color(1f, .74f, .42f));
        light.SetFloat("_Edge", 1.5f);
        light.SetFloat("_Fill", .025f);
        light.SetFloat("_Power", 3.2f);
        EditorUtility.SetDirty(light);
        var pieces = hand.GetComponentsInChildren<MeshFilter>().ToArray();
        var combine = pieces.Select(f => new CombineInstance { mesh = f.sharedMesh, transform = hand.worldToLocalMatrix * f.transform.localToWorldMatrix }).ToArray();
        var mesh = new Mesh { name = "Giant hand" };
        mesh.CombineMeshes(combine, true, true);
        mesh = MillMeshKit.SaveMesh(mesh, $"{Models}/Giant hand.asset");
        foreach (var piece in pieces)
            Object.DestroyImmediate(piece.gameObject);
        var body = Node("Giant hand light", hand, Vector3.zero);
        body.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = body.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = light;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
    }

    // A rectangular slab with a rectangular opening, as four blocks.
    private static void Frame(Transform parent, string name, float y, float height, Vector2 outer, Rect hole, Material material)
    {
        float x0 = -outer.x*.5f, x1 = outer.x*.5f, z0 = -outer.y*.5f, z1 = outer.y*.5f;
        void Piece(float ax, float bx, float az, float bz)
        {
            if (bx - ax > .001f && bz - az > .001f)
                Block(parent, name, new Vector3((ax+bx)*.5f, y, (az+bz)*.5f), new Vector3(bx-ax, height, bz-az), material);
        }
        Piece(x0, hole.xMin, z0, z1);
        Piece(hole.xMax, x1, z0, z1);
        Piece(hole.xMin, hole.xMax, z0, hole.yMin);
        Piece(hole.xMin, hole.xMax, hole.yMax, z1);
    }

    // The flick's payoff: a white flash, a burst of glowing fragments with trails that arc toward the Earth, and
    // embers that keep falling into the atmosphere. Plays when the shower activates at Victory.
    private static void MeteorShower(Transform root, Vector3 towardEarth)
    {
        var dot = MillTextures.Dot("Dot");
        var hot = MillLook.Glow("Meteor glow", dot, new Color(1f, .82f, .55f), 4f, true, 0, 0);
        var trail = MillLook.Glow("Meteor trail", dot, new Color(1f, .6f, .3f), 2.4f, true, 0, 0);
        ParticleSystem.MinMaxGradient Heat()
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(new Color(1f, .97f, .85f), 0), new GradientColorKey(new Color(1f, .6f, .25f), .35f), new GradientColorKey(new Color(.9f, .25f, .1f), 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.85f, .6f), new GradientAlphaKey(0, 1) });
            return new ParticleSystem.MinMaxGradient(g);
        }
        var flash = MillLook.Particles(root, "Shower flash", hot);
        {
            var main = flash.main; main.loop = false; main.startLifetime = .55f; main.startSpeed = 0; main.startSize = 3.6f; main.maxParticles = 2;
            var emission = flash.emission; emission.rateOverTime = 0; emission.SetBursts(new[] { new ParticleSystem.Burst(0, 1) });
            var fade = flash.colorOverLifetime; fade.enabled = true; fade.color = Heat();
            var grow = flash.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, .4f, 1, 1.6f));
        }
        var burst = MillLook.Particles(root, "Shower fragments", hot);
        {
            // Streaming down toward the Earth as meteors, rather than bursting evenly like a firework.
            burst.transform.rotation = Quaternion.LookRotation(towardEarth);
            var main = burst.main; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(2.6f, 4.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 7.5f); main.startSize = new ParticleSystem.MinMaxCurve(.04f, .12f); main.maxParticles = 300;
            var emission = burst.emission; emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, 120), new ParticleSystem.Burst(.25f, 70), new ParticleSystem.Burst(.6f, 40) });
            var shape = burst.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 30f; shape.radius = .5f;
            var fade = burst.colorOverLifetime; fade.enabled = true; fade.color = Heat();
            var drag = burst.limitVelocityOverLifetime; drag.enabled = true; drag.drag = .9f; drag.limit = 9f;
            var pull = burst.forceOverLifetime; pull.enabled = true; pull.space = ParticleSystemSimulationSpace.World;
            pull.x = towardEarth.x * 1.6f; pull.y = towardEarth.y * 1.6f; pull.z = towardEarth.z * 1.6f;
            var trails = burst.trails; trails.enabled = true; trails.ratio = .85f; trails.lifetime = .55f; trails.minVertexDistance = .04f;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0)); trails.inheritParticleColor = true;
            burst.GetComponent<ParticleSystemRenderer>().trailMaterial = trail;
        }
        // A small spark burst where the hand struck.
        var sparks = MillLook.Particles(root, "Impact sparks", hot);
        {
            var main = sparks.main; main.loop = false; main.startLifetime = new ParticleSystem.MinMaxCurve(.4f, .9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f); main.startSize = new ParticleSystem.MinMaxCurve(.03f, .07f); main.maxParticles = 80;
            var emission = sparks.emission; emission.rateOverTime = 0; emission.SetBursts(new[] { new ParticleSystem.Burst(0, 60) });
            var shape = sparks.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .3f;
            var fade = sparks.colorOverLifetime; fade.enabled = true; fade.color = Heat();
            var drag = sparks.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 2.5f;
        }
        var embers = MillLook.Particles(root, "Shower embers", hot);
        {
            var main = embers.main; main.loop = false; main.duration = 7f; main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.4f, 1.4f); main.startSize = new ParticleSystem.MinMaxCurve(.025f, .06f); main.maxParticles = 260;
            var emission = embers.emission; emission.rateOverTime = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 55, 1, 0));
            var shape = embers.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 1.6f;
            var fade = embers.colorOverLifetime; fade.enabled = true; fade.color = Heat();
            var pull = embers.forceOverLifetime; pull.enabled = true; pull.space = ParticleSystemSimulationSpace.World;
            pull.x = towardEarth.x * 1.1f; pull.y = towardEarth.y * 1.1f; pull.z = towardEarth.z * 1.1f;
            var trails = embers.trails; trails.enabled = true; trails.ratio = .5f; trails.lifetime = .6f; trails.inheritParticleColor = true;
            trails.widthOverTrail = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
            embers.GetComponent<ParticleSystemRenderer>().trailMaterial = trail;
        }
        foreach (var system in new[] { flash, burst, sparks, embers })
        {
            var main = system.main;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
        }
    }

    // Copies renderers into `root` at `scale` around `center`, merged per material so the scale model costs a
    // draw call per material rather than one per source object.
    private static void CombineScaled(Transform root, MeshRenderer[] sources, Vector3 center, float scale, string label, int minimumPieces = 300)
    {
        // Same mapping as CloneMesh: miniature-local = (world - center) * scale, with world rotations kept.
        var map = Matrix4x4.Scale(Vector3.one*scale) * Matrix4x4.Translate(-center);
        var groups = new System.Collections.Generic.Dictionary<Material, System.Collections.Generic.List<CombineInstance>>();
        int pieces = 0;
        foreach (var renderer in sources)
        {
            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            var materials = renderer.sharedMaterials;
            for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
            {
                if (materials[sub] == null)
                    continue;
                if (!groups.TryGetValue(materials[sub], out var list))
                    groups[materials[sub]] = list = new System.Collections.Generic.List<CombineInstance>();
                list.Add(new CombineInstance { mesh = mesh, subMeshIndex = sub, transform = map * renderer.localToWorldMatrix });
                pieces++;
            }
        }
        int vertices = 0;
        foreach (var (material, list) in groups)
        {
            string name = $"{label} - {material.name}";
            var geometry = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
            geometry.CombineMeshes(list.ToArray(), true, true);
            vertices += geometry.vertexCount;
            geometry = MillMeshKit.SaveMesh(geometry, $"{Models}/{MillMeshKit.Safe(name)}.asset");
            var node = Node(name, root, Vector3.zero);
            node.gameObject.AddComponent<MeshFilter>().sharedMesh = geometry;
            node.gameObject.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
        if (pieces < minimumPieces)
            throw new BuildFailedException($"{label} only found {pieces} pieces.");
        Debug.Log($"STARQUEST SCALE MODEL: {pieces} city pieces merged into {groups.Count} meshes, {vertices} vertices.");
    }

    private static Transform CloneMesh(MeshRenderer source, Transform parent, Vector3 at, float scale)
    {
        var clone = Node(source.name, parent, at);
        clone.localRotation = source.transform.rotation;
        clone.localScale = source.transform.lossyScale*scale;
        clone.gameObject.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
        var renderer = clone.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = source.sharedMaterials;
        return clone;
    }

    private static void CombineSurface(Transform root, string item, string label)
    {
        var sources = root.GetComponentsInChildren<MeshRenderer>().Where(renderer => renderer.name == item);
        foreach (var set in sources.GroupBy(renderer => renderer.sharedMaterial))
        {
            var renderers = set.ToArray();
            var transforms = renderers.Select(renderer => new CombineInstance
            {
                mesh = renderer.GetComponent<MeshFilter>().sharedMesh,
                transform = root.worldToLocalMatrix * renderer.localToWorldMatrix,
            }).ToArray();
            string name = label + " - " + set.Key.name;
            var geometry = new Mesh { name = name };
            geometry.CombineMeshes(transforms);
            string path = $"{Models}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
                AssetDatabase.CreateAsset(geometry,path);
            else
            {
                EditorUtility.CopySerialized(geometry,existing);
                Object.DestroyImmediate(geometry);
                geometry = existing;
            }
            var combined = Node(name,root,Vector3.zero);
            combined.gameObject.AddComponent<MeshFilter>().sharedMesh = geometry;
            combined.gameObject.AddComponent<MeshRenderer>().sharedMaterial = set.Key;
            foreach (var renderer in renderers)
                Object.DestroyImmediate(renderer.gameObject);
        }
    }

    private static Transform Model(Transform parent, string name, Vector3 at, float span)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{name}.glb");
        if (asset == null)
            throw new BuildFailedException($"Missing story prop {name}.");
        return PlaceModel(parent,asset,at,span);
    }

    private static Transform PlaceModel(Transform parent, GameObject asset, Vector3 at, float span)
    {
        var target = Node(asset.name,parent,at);
        var visual = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        visual.transform.SetParent(target,false);
        var bits = visual.GetComponentsInChildren<Renderer>();
        if (bits.Length == 0)
            throw new BuildFailedException($"Missing render meshes for {asset.name}.");
        Bounds bounds = bits[0].bounds;
        foreach (var bit in bits)
            bounds.Encapsulate(bit.bounds);
        float width = Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z,.001f);
        float scale = span/width;
        visual.transform.localScale = Vector3.one*scale;
        visual.transform.localPosition = -(bounds.center-target.position)*scale;
        return target;
    }

    private static Transform Shot(Transform parent,string name,Vector3 eye,Vector3 target)
    {
        var result = Node(name,parent,eye);
        result.localRotation = Quaternion.LookRotation(target-eye);
        return result;
    }

    private static Transform Node(string name,Transform parent,Vector3 local)
    {
        var result = new GameObject(name).transform;
        result.SetParent(parent,false);
        result.localPosition = local;
        return result;
    }

    private static Transform Block(Transform parent,string name,Vector3 at,Vector3 dimensions,Material material) =>
        Primitive(parent,name,PrimitiveType.Cube,at,dimensions,material);

    private static Transform Orb(Transform parent,string name,Vector3 at,Vector3 dimensions,Material material) =>
        Primitive(parent,name,PrimitiveType.Sphere,at,dimensions,material);

    private static Transform Primitive(Transform parent,string name,PrimitiveType kind,Vector3 at,Vector3 dimensions,Material material)
    {
        var shape = GameObject.CreatePrimitive(kind);
        Object.DestroyImmediate(shape.GetComponent<Collider>());
        shape.name = name;
        shape.transform.SetParent(parent,false);
        shape.transform.localPosition = at;
        shape.transform.localScale = dimensions;
        shape.GetComponent<MeshRenderer>().sharedMaterial = material;
        return shape.transform;
    }

    private static Material Material(string name,Color color,float metallic,float smoothness,Color glow = default)
    {
        string path = $"{Models}/{name}.mat";
        var surface = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (surface == null)
        {
            surface = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            AssetDatabase.CreateAsset(surface,path);
        }
        surface.SetColor("_BaseColor",color);
        surface.SetFloat("_Metallic",metallic);
        surface.SetFloat("_Smoothness",smoothness);
        surface.SetColor("_EmissionColor",glow);
        if (glow.maxColorComponent > .01f)
            surface.EnableKeyword("_EMISSION");
        EditorUtility.SetDirty(surface);
        return surface;
    }

    private static Texture2D EarthTexture()
    {
        const string path = Models+"/Earth.asset";
        var saved = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (saved != null)
            return saved;
        const int width=512,height=256;
        var texture = new Texture2D(width,height,TextureFormat.RGB24,true);
        var land = new (float x,float y,float w,float h)[]
        {
            (.21f,.71f,.12f,.16f),(.26f,.56f,.054f,.08f),(.32f,.39f,.06f,.17f),
            (.48f,.67f,.06f,.079f),(.54f,.48f,.074f,.17f),(.67f,.72f,.17f,.12f),
            (.69f,.59f,.104f,.105f),(.77f,.48f,.064f,.046f),(.83f,.34f,.08f,.069f),(.33f,.86f,.04f,.08f)
        };
        var pixels = new Color[width*height];
        for(int y=0;y<height;y++)
            for(int x=0;x<width;x++)
            {
                float u=x/(float)width,v=y/(float)height;
                float shore = 1.25f;
                foreach(var c in land)
                    shore=Mathf.Min(shore,Mathf.Pow((u-c.x)/c.w,2)+Mathf.Pow((v-c.y)/c.h,2));
                float n = Mathf.PerlinNoise(u*27,v*29);
                float clouds = Mathf.PerlinNoise(u*27+Mathf.Sin(v*34)*.51f,v*21+.9f);
                Color tint = Color.Lerp(new Color(.035f,.20f,.44f),new Color(.13f,.46f,.62f),n);
                if (shore+(n-.5f)*.72f<1)
                    tint = Color.Lerp(new Color(.22f,.39f,.18f),new Color(.66f,.61f,.34f),Mathf.Clamp01(1.9f*n-.2f));
                if (v<.065f+n*.04f || v>.952f-n*.028f)
                    tint = new Color(.78f,.88f,.93f);
                pixels[y*width+x] = Color.Lerp(tint,new Color(.85f,.92f,.94f),Mathf.InverseLerp(.64f,.91f,clouds)*.86f);
            }
        texture.SetPixels(pixels);
        texture.Apply(true);
        AssetDatabase.CreateAsset(texture,path);
        return texture;
    }
}
