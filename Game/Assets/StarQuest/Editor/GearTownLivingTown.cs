using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StarQuest;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static partial class GearTownScene
{
    static void BuildLivingTown(Transform city, GearTownCampaign campaign, string tripo)
    {
        var district = new GameObject("Living residents · connected at both scales").transform;
        district.SetParent(city, false);
        var crossing = Find(city, "Pivot_ServiceBridgeSpan");
        var deck = Find(crossing, "Oak service span, Tripo");
        Vector3 west = city.InverseTransformPoint(Find(city, "Bridge_MortiseSocket_West").position);
        Vector3 east = city.InverseTransformPoint(Find(city, "Bridge_MortiseSocket_East").position);
        Vector3 mid = (west + east) * .5f;
        Vector3 across = (east - west).normalized;
        Vector3 towardMill = Vector3.ProjectOnPlane(mid - city.InverseTransformPoint(Find(city, "Stop_A").position),
            Vector3.up).normalized;

        Vector3 At(float acrossMetres, float alongMetres) => mid + across * acrossMetres + towardMill * alongMetres;
        var focus = new GameObject("Eye reference · service bridge").transform;
        focus.SetParent(district, false);
        focus.localPosition = mid;
        var iron = Surface("Resident fixtures · blued iron", new Color(.085f, .14f, .15f));
        var bronze = Surface("Resident fixtures · warm brass", new Color(.66f, .36f, .14f));
        var amber = Surface("Resident fixtures · signal glass", Color.white, unlit: true);
        var lamps = new Renderer[2];
        for (int side = 0; side < lamps.Length; side++)
        {
            Vector3 basePoint = At(side == 0 ? -7.35f : 7.35f, 1.34f);
            Solid(district, PrimitiveType.Cylinder, "Bridge approach · iron post", basePoint + Vector3.up * .29f,
                new Vector3(.078f, .29f, .078f), iron);
            Solid(district, PrimitiveType.Cylinder, "Bridge approach · lamp rim", basePoint + Vector3.up * .61f,
                new Vector3(.14f, .047f, .14f), bronze);
            lamps[side] = Solid(district, PrimitiveType.Sphere, "Closed / open signal", basePoint + Vector3.up * .68f,
                new Vector3(.13f, .12f, .13f), amber).GetComponent<Renderer>();
        }

        var random = new System.Random(7192);
        var residents = new List<GearTownLife.Resident>();
        GearTownLife.Resident Walker(string role, float height, float speed, float delay, Vector3[] points,
            int gate = -1, int exit = -1)
        {
            var body = new GameObject(role).transform;
            body.SetParent(district, false);
            body.SetLocalPositionAndRotation(points[0], Quaternion.LookRotation(points[1] - points[0]));
            var rig = MillStoryStages.RigActor(body, role, height, random);
            Require(rig != null, "Missing the original Tripo motion rig for " + role);
            return new GearTownLife.Resident { body = body, rig = rig, route = points, speed = speed, delay = delay,
                bridgeGate = gate, bridgeExit = exit };
        }

        // Read the installed Tripo plank mesh to put the travelling soles on its actual surface.
        var walkingSurfaces = deck.GetComponentsInChildren<MeshFilter>().Concat(
            Find(crossing,"Outer pedestrian plank").GetComponentsInChildren<MeshFilter>());
        var probes = walkingSurfaces.Select(mesh =>
        {
            var probe = mesh.gameObject.AddComponent<MeshCollider>();
            probe.sharedMesh = mesh.sharedMesh;
            return probe;
        }).ToArray();
        try
        {
            Physics.SyncTransforms();
            foreach (var (role, side, lane, speed, delay) in new[]
            {
                ("Luz", 1, .52f, 1.15f, .00f),
                ("ClockMender", -1, -.13f, 1.06f, .72f),
                ("WeatherBookkeeper", 1, -.85f, .98f, 1.52f)
            })
            {
                var route = new List<Vector3> { At(8.8f * side, lane), At(7.16f * side, lane) };
                float low = float.PositiveInfinity, high = float.NegativeInfinity;
                for (int step = 0; step <= 12; step++)
                {
                    Vector3 point = At(Mathf.Lerp(6.50f * side, -6.50f * side, step / 12f), lane);
                    var ray = new Ray(city.TransformPoint(point + Vector3.up * .55f), Vector3.down);
                    float hitDistance = .88f;
                    bool found = false;
                    foreach (var probe in probes)
                        if (probe.Raycast(ray, out RaycastHit hit, hitDistance) && hit.normal.y > .5f)
                        {
                            hitDistance = hit.distance;
                            found = true;
                        }
                    Require(found, "No walkable Tripo plank under " + role + " at sample " + step);
                    point.y += .552f - hitDistance;
                    low = Mathf.Min(low, point.y - mid.y);
                    high = Mathf.Max(high, point.y - mid.y);
                    route.Add(point);
                }
                route.Add(At(-7.16f * side, lane));
                route.Add(At(-8.8f * side, lane));
                residents.Add(Walker(role, role == "Luz" ? 1.62f : 1.69f, speed, delay, route.ToArray(), 1, route.Count - 2));
                Debug.Log($"STARQUEST RESIDENT DECK: {role} {route.Count - 4} measured surface points, gallery delta {low:F3}–{high:F3}m.");
            }
        }
        finally
        {
            foreach (var probe in probes) Object.DestroyImmediate(probe);
        }

        residents.Add(Walker("BasinAdmiral", 1.36f, .83f, .4f,
            new[] { At(-8.45f,-7.4f), At(-8.45f,-4.1f), At(-8.45f,-2f) }));
        residents.Add(Walker("WeatherClerk", 1.66f, .88f, .9f,
            new[] { At(8.63f,-2.25f), At(8.63f,-5.35f), At(8.63f,-8.05f) }));

        var stop = Find(city, "Stop_A");
        Vector3 forward = Vector3.ProjectOnPlane(Find(city, "LookTarget_A").position - stop.position, Vector3.up).normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        var stall = new GameObject("Wu · steam kitchen").transform;
        stall.SetParent(district, false);
        stall.SetPositionAndRotation(stop.position - right * .83f + forward * .75f, Quaternion.LookRotation(-forward));

        var copper = Surface("Soup kettle · hammered copper", new Color(.57f, .245f, .098f));
        var broth = Surface("Soup kettle · amber stock", new Color(.27f, .103f, .048f));
        var wood = Surface("Soup cart · charred oak", new Color(.145f, .062f, .033f));
        var shopFocus = BuildKitchenSection(stall, city, wood, bronze, out var masonry);
        var cart = FitVisual(stall, Path.Combine(tripo, "WorkshopProps"), "CaneHandcart.glb",
            new Vector3(.61f, .76f, .49f), Quaternion.identity, new Vector3(0,.38f,0));
        cart.name = "Tripo cane broth cart";
        Solid(stall, PrimitiveType.Cube, "Fitted heat plate", new Vector3(.01f,.774f,0),
            new Vector3(.58f,.045f,.42f), wood);
        var kettle = Solid(stall, PrimitiveType.Cylinder, "Copper broth pot", new Vector3(-.043f,.884f,-.118f),
            new Vector3(.292f,.102f,.292f), copper);
        Solid(stall, PrimitiveType.Cylinder, "Rolled pot rim", new Vector3(-.043f,.992f,-.118f),
            new Vector3(.318f,.011f,.318f), bronze);
        Solid(stall, PrimitiveType.Cylinder, "Broth surface", new Vector3(-.043f,1.002f,-.118f),
            new Vector3(.273f,.003f,.273f), broth);
        for (int side = -1; side <= 1; side += 2)
            Solid(stall, PrimitiveType.Cube, "Riveted copper ear", new Vector3(-.043f + .168f * side,.923f,-.118f),
                new Vector3(.062f,.033f,.084f), copper);
        FitVisual(stall, Path.Combine(tripo, "StreetExpansion"), "ClayTeaCup.glb",
            new Vector3(.112f,.098f,.126f), Quaternion.identity, new Vector3(.205f,.840f,-.153f));
        var servingBowl = new GameObject("Open ceramic soup bowl",typeof(MeshFilter),typeof(MeshRenderer));
        servingBowl.transform.SetParent(stall,false);
        Box(stall,"Hinged oak serving shelf · set in the window reveal",new Vector3(-.398f,.772f,-.249f),
            new Vector3(.398f,.056f,.370f),wood);
        for(int side=-1;side<=1;side+=2)
        {
            var brace=Box(stall,"Triangulated serving-shelf strap",new Vector3(-.327f,.687f,-.249f+side*.145f),
                new Vector3(.235f,.038f,.031f),bronze);
            brace.transform.localRotation=Quaternion.Euler(0,0,-36f);
        }
        servingBowl.transform.localPosition = new Vector3(-.413f,.801f,-.245f);
        servingBowl.GetComponent<MeshFilter>().sharedMesh=ServingDishMesh();
        var glaze=Surface("Steam kitchen · bone glaze",new Color(.79f,.69f,.48f));
        glaze.SetFloat("_Smoothness",.54f);
        EditorUtility.SetDirty(glaze);
        servingBowl.GetComponent<MeshRenderer>().sharedMaterial=glaze;
        var soupInCup = Solid(stall,PrimitiveType.Cylinder,"Serving bowl · filled amber broth",new Vector3(-.413f,.862f,-.245f),
            new Vector3(.147f,.0023f,.147f),Surface("Soup cart · warm serving broth",new Color(.67f,.285f,.087f),unlit:true));
        soupInCup.gameObject.SetActive(false);
        var pour = new GameObject("Broth from the ladle into the serving bowl").AddComponent<LineRenderer>();
        pour.transform.SetParent(stall,false);
        pour.useWorldSpace=false;
        pour.positionCount=3;
        pour.sharedMaterial=Surface("Soup cart · visible amber ladle stream",new Color(.92f,.44f,.12f),unlit:true);
        pour.startWidth=1f;
        pour.endWidth=.68f;
        pour.shadowCastingMode=ShadowCastingMode.Off;
        pour.enabled=false;

        var mount = Solid(stall, PrimitiveType.Cylinder, "Steam stop valve bonnet", new Vector3(-.402f,.834f,.33f),
            new Vector3(.087f,.043f,.087f), bronze);
        mount.localRotation = Quaternion.Euler(90,0,0);
        var valve = new GameObject("Steam stop valve pivot").transform;
        valve.SetParent(stall, false);
        valve.localPosition = new Vector3(-.412f,.834f,.375f);
        Solid(valve, PrimitiveType.Cube, "Forged lever and stem", new Vector3(0,.037f,0),
            new Vector3(.018f,.081f,.024f), bronze);
        var grip = Solid(valve, PrimitiveType.Sphere, "Grab · glazed knob", new Vector3(0,.084f,0),
            new Vector3(.044f,.046f,.039f), amber);
        var signal = grip.GetComponent<Renderer>();
        var giantValve = new GameObject("Through the window · linked steam gate").transform;
        giantValve.SetParent(stall,false);
        giantValve.localPosition = new Vector3(.59f,.98f,.545f);
        Solid(giantValve,PrimitiveType.Cylinder,"Copper valve collar",Vector3.zero,
            new Vector3(.25f,.11f,.25f),bronze).localRotation = Quaternion.Euler(90,0,0);
        Solid(giantValve,PrimitiveType.Cube,"Valve lever · cast brass",new Vector3(0,.36f,.11f),
            new Vector3(.12f,.78f,.15f),bronze);
        var giantGrip = Solid(giantValve,PrimitiveType.Sphere,"Valve lever · turned grip",new Vector3(0,.74f,.11f),
            new Vector3(.18f,.21f,.19f),amber);
        Solid(stall,PrimitiveType.Cube,"Steam pipe from gear hall behind counter",new Vector3(.27f,.91f,.450f),
            new Vector3(.82f,.072f,.074f),copper);

        var cookRoot = new GameObject("QuietNoodleCook").transform;
        cookRoot.SetParent(stall, false);
        cookRoot.SetLocalPositionAndRotation(new Vector3(-.21f,0,-.53f), Quaternion.Euler(0,14f,0));
        var cook = MillStoryStages.RigActor(cookRoot, "QuietNoodleCook", 1.66f, random);
        Require(cook != null && cook.EnableWorkingArm(), "Wu's original Tripo rig requires an intact arm chain for the ladle.");
        var stir = new GameObject("Ladle work point").transform;
        stir.SetParent(stall, false);
        var ladle = new GameObject("Tin ladle, from the kettle to a customer's cup").transform;
        ladle.SetParent(stall, false);
        var silver=Surface("Soup cart · hammered tin spoon",new Color(.53f,.57f,.59f));
        silver.SetFloat("_Metallic",.46f);
        silver.SetFloat("_Smoothness",.44f);
        EditorUtility.SetDirty(silver);
        Solid(ladle,PrimitiveType.Cylinder,"Ladle shaft",new Vector3(0,0,.112f),
            new Vector3(.024f,.117f,.024f),silver).localRotation=Quaternion.Euler(90,0,0);
        var boxwood=Surface("Ladle · oiled boxwood",new Color(.41f,.208f,.096f));
        Solid(ladle,PrimitiveType.Cylinder,"Turned boxwood handle",new Vector3(0,0,.006f),
            new Vector3(.037f,.067f,.037f),boxwood).localRotation=Quaternion.Euler(90,0,0);
        Solid(ladle,PrimitiveType.Cylinder,"Ladle ferrule",new Vector3(0,0,.072f),
            new Vector3(.042f,.010f,.042f),bronze).localRotation=Quaternion.Euler(90,0,0);
        var scoop=new GameObject("Hollow hammered tin scoop",typeof(MeshFilter),typeof(MeshRenderer));
        scoop.transform.SetParent(ladle,false);
        scoop.transform.localPosition=new Vector3(0,-.021f,.258f);
        scoop.transform.localScale=new Vector3(.54f,.55f,.65f);
        scoop.GetComponent<MeshFilter>().sharedMesh=ServingDishMesh();
        scoop.GetComponent<MeshRenderer>().sharedMaterial=silver;
        var vapor = MakePotSteam(stall, new Vector3(-.043f,1.012f,-.118f));
        var speaker = cookRoot.gameObject.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.spatialBlend = 1f;
        speaker.volume = .85f;
        speaker.rolloffMode = AudioRolloffMode.Linear;
        speaker.minDistance = .75f;
        speaker.maxDistance = 3.2f;
        var life = district.gameObject.AddComponent<GearTownLife>();
        var chefRoute = new GearTownLife.Resident { body = cookRoot, rig = cook, speed = .82f, delay = 2.4f,
            route = new[] { new Vector3(2.53f,0,-.28f),new Vector3(1.83f,0,-.31f),
                new Vector3(1.15f,0,-.31f),new Vector3(.51f,0,-.46f),new Vector3(.075f,0,-.560f) } };
        life.Configure(residents.ToArray(), focus, lamps, valve, grip, signal, kettle, stir, cook, vapor, speaker,
            Resources.Load<AudioClip>("StarQuestDialogue/ResidentWuValveRequest") ?? Resources.Load<AudioClip>("StarQuestDialogue/ResidentWu2"),
            Resources.Load<AudioClip>("StarQuestDialogue/ResidentWuValveThanks"),shopFocus,giantValve,giantGrip,masonry,
            chefRoute,ladle,soupInCup,pour);
        campaign.ConfigureLivingTown(life);
        Debug.Log("STARQUEST LIVING TOWN AUTHORING: six established Tripo rigs; three measured bridge routes, two gallery patrols and one working steam stall.");
    }

    static Transform BuildKitchenSection(Transform stall, Transform city, Material wood, Material brass, out Collider[] masonry)
    {
        var slate = Surface("Steam kitchen · blue slate",new Color(.147f,.215f,.226f));
        var lime = Surface("Steam kitchen · limewashed brick",new Color(.52f,.32f,.21f));
        var edge = Surface("Steam kitchen · iron sections",new Color(.092f,.122f,.13f));
        CopyRoomMasonry(city,lime,new Vector2(1.7f,1.3f));
        var solids = new List<Collider>();
        void Wall(string name, Vector3 location, Vector3 scale, Material material)
        {
            var wall = Box(stall,name,location,scale,material);
            solids.Add(wall.AddComponent<BoxCollider>());
        }

        // Leave the view through the lower sash and the street-side entrance completely open.
        Wall("Foundation and enclosed stair landing",new Vector3(.83f,-.16f,-.25f),new Vector3(2.70f,.32f,1.72f),slate);
        for (int i=0; i<9; i++)
            Box(stall,"Lower floorboard",new Vector3(-.38f+i*.29f,.004f,-.26f),new Vector3(.287f,.017f,1.67f),wood);
        Wall("Window wall below the sill",new Vector3(.85f,.31f,.51f),new Vector3(2.66f,.62f,.25f),lime);
        Wall("Steel lintel and brick girder",new Vector3(.85f,2.072f,.51f),new Vector3(2.66f,.20f,.27f),edge);
        Wall("Near recessed left window jamb",new Vector3(-.176f,1.31f,.525f),new Vector3(.093f,1.40f,.18f),lime);
        Wall("Offset narrow mullion",new Vector3(.842f,1.31f,.52f),new Vector3(.059f,1.40f,.26f),edge);
        Wall("Far window jamb",new Vector3(2.05f,1.31f,.51f),new Vector3(.25f,1.40f,.29f),lime);
        Box(stall,"Deep bluestone sill",new Vector3(.85f,.637f,.51f),new Vector3(2.72f,.057f,.394f),slate);
        Wall("Service hatch low return",new Vector3(-.245f,.31f,-.25f),new Vector3(.12f,.62f,1.68f),lime);
        Wall("Service hatch upper return",new Vector3(-.245f,1.966f,-.25f),new Vector3(.18f,.23f,1.68f),edge);
        Wall("Service hatch back jamb",new Vector3(-.245f,1.23f,-.922f),new Vector3(.16f,1.23f,.23f),lime);
        Box(stall,"Service hatch sill",new Vector3(-.245f,.624f,-.25f),new Vector3(.235f,.052f,1.58f),slate);
        Wall("Rear kitchen wall",new Vector3(.84f,1.03f,-1.03f),new Vector3(2.72f,2.06f,.17f),lime);
        Wall("Street entrance front reveal",new Vector3(2.10f,1.03f,.215f),new Vector3(.21f,2.06f,.48f),lime);
        Wall("Street entrance rear reveal",new Vector3(2.10f,1.03f,-.90f),new Vector3(.21f,2.06f,.32f),lime);
        Wall("Street entrance lintel",new Vector3(2.10f,1.94f,-.39f),new Vector3(.24f,.23f,.89f),slate);
        Box(stall,"Street threshold",new Vector3(2.14f,.012f,-.38f),new Vector3(.27f,.028f,.75f),slate);
        Wall("Upper walk and exposed joists",new Vector3(.84f,2.21f,-.25f),new Vector3(2.72f,.14f,1.72f),wood);
        for(int i=0;i<7;i++)
            Box(stall,"Floor joist end",new Vector3(-.38f+i*.40f,2.13f,.60f),new Vector3(.091f,.12f,.40f),edge);
        Wall("Upper storage back",new Vector3(.85f,2.83f,-1.03f),new Vector3(2.72f,1.1f,.18f),lime);
        Wall("Upper storage side",new Vector3(-.44f,2.83f,-.29f),new Vector3(.16f,1.1f,1.60f),lime);
        Box(stall,"Half roof, offset to expose the mezzanine",new Vector3(.79f,3.44f,-.66f),new Vector3(2.71f,.14f,1.01f),slate);
        Box(stall,"Mezzanine handrail",new Vector3(.85f,2.88f,.48f),new Vector3(2.63f,.048f,.071f),edge);
        for(int i=0;i<6;i++)
            Box(stall,"Railing post",new Vector3(-.39f+.49f*i,2.55f,.48f),new Vector3(.046f,.70f,.046f),edge);
        for(int step=0;step<12;step++)
        {
            float stepHeight=(step+1)*.183f;
            Box(stall,"External stair tread",new Vector3(2.59f,stepHeight*.5f,-.85f-.175f*(11-step)),
                new Vector3(.67f,stepHeight,.177f),wood);
        }
        Box(stall,"Mezzanine stair landing",new Vector3(2.36f,2.15f,-.63f),new Vector3(1.10f,.20f,.63f),slate);
        for(int end=0;end<2;end++)
            Solid(stall,PrimitiveType.Cylinder,"Hot water service pipe",new Vector3(1.66f+end*.13f,1.05f,-.91f),
                new Vector3(.068f,1.01f,.068f),brass);
        Box(stall,"Open storage counter",new Vector3(1.48f,.67f,-.76f),new Vector3(.87f,.095f,.46f),wood);
        Box(stall,"Upper kettle chest",new Vector3(.58f,2.51f,-.63f),new Vector3(.69f,.46f,.48f),wood);
        var smallLamp = new GameObject("Warm kitchen practical").AddComponent<Light>();
        smallLamp.transform.SetParent(stall,false);
        smallLamp.transform.localPosition = new Vector3(.29f,1.67f,-.18f);
        smallLamp.type = LightType.Point;
        smallLamp.range = 2.65f;
        smallLamp.intensity = 1.7f;
        smallLamp.color = new Color(1f,.67f,.41f);
        smallLamp.enabled = false; // Runtime switches the range and intensity with the real model scale.
        var focus = new GameObject("Kitchen section · hearth sightline").transform;
        focus.SetParent(stall,false);
        focus.localPosition = new Vector3(-.032f,1.23f,-.16f);
        masonry=solids.ToArray();
        return focus;
    }

    static Mesh ServingDishMesh()
    {
        const string path = Root + "/KitchenServingDish.asset";
        var persisted=AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (persisted != null) return persisted;
        Vector2[] profile={new(.001f,0),new(.046f,0),new(.052f,.009f),new(.059f,.022f),
            new(.082f,.043f),new(.099f,.064f),new(.102f,.070f),new(.099f,.074f),
            new(.093f,.071f),new(.082f,.058f),new(.068f,.046f),new(.049f,.028f),new(.001f,.023f)};
        const int segments=40;
        var vertices=new List<Vector3>();
        var indices=new List<int>();
        for (int level=0;level<profile.Length;level++)
            for (int slice=0;slice<segments;slice++)
            {
                float turn=slice/(float)segments*2f*Mathf.PI;
                var shape=profile[level];
                vertices.Add(new Vector3(Mathf.Cos(turn)*shape.x,shape.y,Mathf.Sin(turn)*shape.x));
                if (level==0) continue;
                int a=(level-1)*segments+slice;
                int b=(level-1)*segments+(slice+1)%segments;
                int c=b+segments;
                int d=a+segments;
                indices.Add(a); indices.Add(c); indices.Add(b);
                indices.Add(a); indices.Add(d); indices.Add(c);
            }
        var dish=new Mesh { name="Wheel-thrown hollow serving bowl" };
        dish.SetVertices(vertices);
        dish.SetTriangles(indices,0);
        dish.RecalculateNormals();
        AssetDatabase.CreateAsset(dish,path);
        return dish;
    }

    static Transform Solid(Transform parent, PrimitiveType kind, string name, Vector3 center, Vector3 size, Material material)
    {
        var part = GameObject.CreatePrimitive(kind);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = center;
        part.transform.localScale = size;
        part.GetComponent<Renderer>().sharedMaterial = material;
        Object.DestroyImmediate(part.GetComponent<Collider>());
        return part.transform;
    }

    static ParticleSystem MakePotSteam(Transform parent, Vector3 point)
    {
        var emitter = new GameObject("Soft steam · stock pot");
        emitter.transform.SetParent(parent, false);
        emitter.transform.localPosition = point;
        emitter.transform.localRotation = Quaternion.Euler(-90f,0,0);
        var particles = emitter.AddComponent<ParticleSystem>();
        var main = particles.main;
        main.playOnAwake = false;
        main.maxParticles = 36;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.9f,1.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.13f,.24f);
        main.startSize = new ParticleSystem.MinMaxCurve(.11f,.19f);
        main.startColor = new Color(.80f,.90f,.95f,.35f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI*2);
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var emission = particles.emission;
        emission.rateOverTime = 12f;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = .050f;
        var tint = particles.colorOverLifetime;
        tint.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0,0), new GradientAlphaKey(.85f,.16f), new GradientAlphaKey(.38f,.63f),
                    new GradientAlphaKey(0,1) });
        tint.color = new ParticleSystem.MinMaxGradient(fade);
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0,.53f,1,1.95f));
        emitter.GetComponent<ParticleSystemRenderer>().sharedMaterial = SteamMaterial();
        return particles;
    }

    static Material SteamMaterial()
    {
        const string materialPath = Root + "/PotSteam.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material != null) return material;
        const string maskPath = Root + "/PotSteamFalloff.png";
        var texture = new Texture2D(64,64,TextureFormat.RGBA32,false,true);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                var offset = new Vector2((x-31.5f)/31.5f, (y-31.5f)/31.5f);
                float edge = Mathf.Clamp01(1f - offset.sqrMagnitude);
                texture.SetPixel(x,y,new Color(1,1,1,edge * edge * edge));
            }
        texture.Apply();
        File.WriteAllBytes(maskPath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(maskPath, ImportAssetOptions.ForceSynchronousImport);
        material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath));
        material.SetFloat("_Surface",1);
        material.SetFloat("_ZWrite",0);
        material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);
        material.SetOverrideTag("RenderType","Transparent");
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)RenderQueue.Transparent;
        AssetDatabase.CreateAsset(material, materialPath);
        return material;
    }
}
