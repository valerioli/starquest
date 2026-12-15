using System.Collections.Generic;
using System.IO;
using System.Linq;
using StarQuest;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

internal static partial class MillStoryStages
{
    private const string Townsfolk = Models + "/Townsfolk";
    internal static MillStreetLife StreetLife;

    // Townsfolk (light copies of the established cast, made by Art/townsfolk_lods.py) and period vehicles on the
    // borough streets. All paths are in tray space and stay on pavements and carriageways, away from the forecourt
    // where the lamp, span, wedge and lens are used.
    private static void BuildStreetLife(Transform cityBase, MillInteriorStory story, Transform tableWheel, float wheelRadius)
    {
        const float deck = .045f;
        // The exposed flywheel and its outer bearing pedestal stand beside the mill on the main-approach side:
        // townsfolk keep off the mill-side pavement along its whole footprint.
        Vector3 wheelAt = cityBase.InverseTransformPoint(tableWheel.position);
        float wheelSide = Mathf.Sign(wheelAt.x), wheelLow = wheelAt.z - wheelRadius - .25f, wheelHigh = wheelAt.z + wheelRadius + .25f;
        bool Blocked(float x, float z0, float z1) => Mathf.Sign(x) == wheelSide && Mathf.Abs(x) < 2.8f && z1 > wheelLow && z0 < wheelHigh;
        var root = Node("Street life", cityBase, Vector3.zero);
        var cast = Directory.Exists(Townsfolk)
            ? Directory.GetFiles(Townsfolk, "*.glb").Select(path => AssetDatabase.LoadAssetAtPath<GameObject>(path.Replace('\\', '/')))
                .Where(asset => asset != null).ToArray()
            : new GameObject[0];
        Vector3 V(float x, float z) => new(x, deck, z);
        var routes = new List<MillStreetLife.Route>();
        int Route(bool loop, params Vector3[] points)
        {
            routes.Add(new MillStreetLife.Route { points = points, loop = loop });
            return routes.Count - 1;
        }
        // Carriageways.
        int mainRoad = Route(true, V(3.09f, -4.55f), V(3.09f, 2.6f), V(2.86f, 2.6f), V(2.86f, -4.55f));
        int westRoad = Route(true, V(-2.86f, -4.55f), V(-2.86f, 2.6f), V(-3.09f, 2.6f), V(-3.09f, -4.55f));
        int terraceRoad = Route(true, V(5.93f, -4.5f), V(5.93f, 2.7f), V(5.77f, 2.7f), V(5.77f, -4.5f));
        // Pavements, the zebra by the square, the square itself, the market and the side lane.
        // Mill-side pavement: only the stretch the flywheel leaves free (the longer side of it).
        float millFrom = -4.45f, millTo = 2.4f;
        if (Blocked(2.65f, millFrom, millTo))
        {
            if (wheelLow - millFrom > millTo - wheelHigh) millTo = wheelLow; else millFrom = wheelHigh;
        }
        // The zebra by the square, unless the wheel stands there, in which case it moves to the clear stretch.
        float zebra = Blocked(2.65f, -.95f, -.55f) ? (millFrom + millTo) * .5f : -.75f;
        int mainWalk = Route(true, V(3.3f, -4.45f), V(3.3f, 2.98f), V(3.3f, zebra), V(2.65f, zebra),
            V(2.65f, Mathf.Clamp(zebra + 1.4f, millFrom, millTo)), V(2.65f, zebra), V(3.3f, zebra));
        int millWalk = Route(false, V(2.65f, millFrom), V(2.65f, millTo));
        int square = Route(true, V(3.45f, -1.15f), V(5.25f, -1.15f), V(5.25f, -.35f), V(3.45f, -.35f));
        int market = Route(true, V(4.7f, 3.18f), V(6.35f, 3.18f), V(6.35f, 3.85f), V(4.7f, 3.85f));
        int eastInner = Route(false, V(5.4f, -4.4f), V(5.4f, 2.8f));
        int eastOuter = Route(false, V(6.3f, -4.4f), V(6.3f, 2.8f));
        int westOuter = Route(false, V(-3.3f, -4.4f), V(-3.3f, 2.8f));
        int westMill = Route(false, V(-2.65f, -4.4f), V(-2.65f, 2.4f));
        int sideLane = Route(false, V(-4.35f, -4.4f), V(-4.35f, 2.8f));

        var random = new System.Random(1888);
        var parcel = Material("Parcel paper", new Color(.55f, .4f, .22f), 0, .4f);
        var walkers = new List<MillStreetLife.Walker>();
        // Every character with its own walk and idle (Art/townsfolk_rigs.py); Luz runs separately.
        var rigs = Directory.Exists(Rigged) ? Directory.GetFiles(Rigged, "*.glb").Select(Path.GetFileNameWithoutExtension)
            .Where(n => n != "Luz").OrderBy(n => n).ToArray() : new string[0];
        if (rigs.Length == 0) rigs = new[] { "none" };
        void Person(int route, float distance, float speed, float side = 0, bool reverse = false, float pause = .25f,
            bool carries = false, bool curious = false)
        {
            var body = Node("Townsperson", root, Vector3.zero);
            var figure = Node("Figure", body, Vector3.zero);
            var rig = RigActor(figure, rigs[walkers.Count % rigs.Length], .19f, random);
            if (rig != null) { }
            else if (cast.Length > 0)
            {
                var person = PlaceModel(figure, cast[walkers.Count % cast.Length], Vector3.zero, .19f);
                // Stand the model on the pavement: PlaceModel centres it, so lift by half its height.
                var renderers = person.GetComponentsInChildren<Renderer>();
                var bounds = renderers[0].bounds;
                foreach (var r in renderers) bounds.Encapsulate(r.bounds);
                person.localPosition += Vector3.up * (person.position.y - bounds.min.y) / Mathf.Max(cityBase.lossyScale.y, 1e-4f);
                foreach (var r in renderers) r.shadowCastingMode = ShadowCastingMode.On;
            }
            else
                Block(figure, "Townsperson figure", Vector3.up * .07f, new Vector3(.04f, .14f, .03f), Material("Townsperson coat", new Color(.2f, .18f, .2f), 0, .3f));
            if (carries)
                Block(figure, "Parcel", new Vector3(.03f, .07f, .025f), new Vector3(.035f, .025f, .03f), parcel);
            walkers.Add(new MillStreetLife.Walker
            {
                body = body, figure = figure, rig = rig, route = route, distance = distance, speed = speed, side = side,
                reverse = reverse, pauseChance = pause, curious = curious, phase = (float)random.NextDouble() * 6f,
            });
        }
        // Main approach: busiest, in both directions, with a pair and parcel carriers; some stop for the alarm.
        Person(mainWalk, .2f, .16f, curious: true);
        Person(mainWalk, 2.1f, .13f, carries: true);
        Person(mainWalk, 4.0f, .15f, .028f); Person(mainWalk, 4.0f, .15f, -.028f, curious: true);   // walking in pairs
        Person(mainWalk, 6.3f, .17f, reverse: true);
        Person(mainWalk, 9.0f, .12f, reverse: true, carries: true, curious: true);
        Person(mainWalk, 12.5f, .14f);
        Person(millWalk, 1.0f, .14f, pause: .1f);
        Person(millWalk, 4.8f, .12f, reverse: true, curious: true);
        Person(millWalk, 8.5f, .15f, carries: true);
        // The square: strollers stopping at the corner shops.
        Person(square, .3f, .1f, pause: .7f);
        Person(square, 2.2f, .09f, pause: .7f, curious: true);
        Person(square, 3.9f, .1f, .026f, pause: .5f); Person(square, 3.9f, .1f, -.026f, pause: .5f);
        // The market corner: browsing.
        Person(market, .5f, .08f, pause: .85f);
        Person(market, 1.9f, .07f, pause: .85f, carries: true);
        Person(market, 3.2f, .08f, reverse: true, pause: .85f, curious: true);
        // A runner on the terrace street (Luz's run).
        {
            var body = Node("Runner", root, Vector3.zero);
            var figure = Node("Figure", body, Vector3.zero);
            var runner = RigActor(figure, "Luz", .19f, random, "run");
            if (runner != null)
                walkers.Add(new MillStreetLife.Walker { body = body, figure = figure, rig = runner, route = eastOuter, distance = 7f, speed = .34f, pauseChance = 0, phase = 1 });
            else
                Object.DestroyImmediate(body.gameObject);
        }
        // The quieter streets and the side lane.
        // The terrace street faces the default tabletop camera: it carries the second-busiest traffic.
        Person(eastInner, 1.0f, .13f, curious: true); Person(eastInner, 4.2f, .12f, .026f, carries: true); Person(eastInner, 4.2f, .12f, -.026f);
        Person(eastInner, 9.5f, .15f, reverse: true);
        Person(eastOuter, 5.0f, .12f, reverse: true); Person(eastOuter, 2.4f, .14f, pause: .45f); Person(eastOuter, 10.8f, .13f, carries: true, curious: true);
        Person(westOuter, 2.0f, .14f, carries: true); Person(westMill, 6.0f, .13f, curious: true);
        Person(sideLane, 3.0f, .11f);

        var vehicles = new List<MillStreetLife.Vehicle>
        {
            SteamWagon(root, "Steam wagon - coal merchant", new Color(.1f, .22f, .14f), mainRoad, 0f, .32f, random),
            Van(root, "Steam van - Mill Bakery", new Color(.45f, .08f, .06f), mainRoad, 6.5f, .3f),
            SteamWagon(root, "Steam wagon - brewer's dray", new Color(.12f, .14f, .3f), westRoad, 3.0f, .28f, random),
            Barrow(root, "Costermonger barrow", terraceRoad, 2.0f, .1f, cast, random),
            Van(root, "Steam van - Canal Laundry", new Color(.13f, .3f, .32f), terraceRoad, 9.5f, .26f),
        };
        var life = root.gameObject.AddComponent<MillStreetLife>();
        life.Configure(story, routes.ToArray(), walkers.ToArray(), vehicles.ToArray(),
            Rect.MinMaxRect(2.75f, zebra - .2f, 3.2f, zebra + .2f), V(0, 3f));
        // Zebra stripes on the main approach by the square.
        for (int stripe = 0; stripe < 5; stripe++)
            Block(root, "Zebra stripe", V(2.975f, zebra - .2f + stripe * .09f + .02f) + Vector3.up * .001f, new Vector3(.44f, .002f, .045f),
                Material("Zebra paint", new Color(.85f, .83f, .78f), 0, .3f));
        life.SetReviewView(new Vector3(3.24f, .15f, zebra - 1.7f), new Vector3(3.08f, .07f, zebra + 1.4f));   // pavement height
        life.SetSecondReviewView(new Vector3(5.56f, .15f, .3f), new Vector3(5.9f, .06f, -3.2f));     // terrace street, barrow approaching
        life.Settle();
        StreetLife = life;
        Debug.Log($"STARQUEST RIGS: {walkers.Count(w => w.rig != null)} of {walkers.Count} townsfolk and {vehicles.Count(v => v.pusher != null)} cart pusher on skeletal walks. Gait: {string.Join(" | ", GaitReport)}");
        Debug.Log($"STARQUEST STREET LIFE: flywheel footprint z {wheelLow:0.00}..{wheelHigh:0.00} on side {wheelSide}, mill-side walk {millFrom:0.00}..{millTo:0.00}, zebra at {zebra:0.00}; {walkers.Count} townsfolk from {cast.Length} cast models, {vehicles.Count} vehicles on {routes.Count} street paths.");
    }

    private const string Rigged = Townsfolk + "/Rigged";

    // A rigged cast member (Art/townsfolk_rigs.py) scaled to `height`, turned to face +Z, standing on y = 0, with
    // its walk measured so playback can follow ground speed without foot sliding.
    private sealed class Gait
    {
        public float ground, stand, stride, slip, footLow, footHigh;
        public Vector3 sweep;
        public string csv;
    }

    private static readonly Dictionary<string, Gait> gaits = new();
    internal static readonly List<string> GaitReport = new();

    internal static MillRigWalker RigActor(Transform parent, string file, float height, System.Random random,
        string walkClip = "walk", string assetPath = null)
    {
        string path = assetPath ?? $"{Rigged}/{file}.glb";
        if (AssetImporter.GetAtPath(path) is AssetImporter importer)
        {
            var settings = new SerializedObject(importer);
            var method = settings.FindProperty("importSettings.animationMethod");
            var mipmaps = settings.FindProperty("importSettings.generateMipMaps");
            var anisotropy = settings.FindProperty("importSettings.anisotropicFilterLevel");
            if (method != null)
                method.intValue = 2;                         // Mecanim clips, played through Playables
            if (mipmaps != null)
                mipmaps.boolValue = true;
            if (anisotropy != null)
                anisotropy.intValue = 8;
            if (settings.ApplyModifiedPropertiesWithoutUndo())
                importer.SaveAndReimport();
        }
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (asset == null)
            return null;
        var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview", System.StringComparison.Ordinal)).ToArray();
        AnimationClip Clip(string name) => clips.FirstOrDefault(c => c.name == name) ?? clips.FirstOrDefault(c => c.name.Contains(name));
        var walk = Clip(walkClip) ?? Clip("walk"); var idle = Clip("idle"); var turn = Clip("turn");
        if (walk == null || idle == null)
            throw new UnityEditor.Build.BuildFailedException($"{file} is missing its walk or idle clip ({string.Join(", ", clips.Select(c => c.name))}).");
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        instance.transform.SetParent(parent, false);
        string key = path + "/" + walk.name;
        if (!gaits.TryGetValue(key, out var gait))
            gaits[key] = gait = Measure(instance, walk, idle, file);
        float scale = height / Mathf.Max(gait.stand, 1e-3f);
        Vector3 facing = -gait.sweep.normalized;
        instance.transform.localRotation = Quaternion.AngleAxis(Vector3.SignedAngle(facing, Vector3.forward, Vector3.up), Vector3.up);
        instance.transform.localScale = Vector3.one * scale;
        // The lowest shoe sole over the whole walk and idle sits exactly on the ground: no gap, no sinking.
        instance.transform.localPosition = Vector3.down * gait.ground * scale;
        idle.SampleAnimation(instance, 0f);
        foreach (var renderer in instance.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            renderer.quality = SkinQuality.Bone4;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.updateWhenOffscreen = false;
        }
        var animator = instance.GetComponent<Animator>() ?? instance.AddComponent<Animator>();
        animator.runtimeAnimatorController = null;
        var rig = instance.GetComponent<MillRigWalker>() ?? instance.AddComponent<MillRigWalker>();
        rig.Configure(walk, idle, turn, gait.stride * scale, (float)random.NextDouble());
        return rig;
    }

    // Samples a clip cycle in the model's own space: the lowest point of the skinned mesh (the sole), the standing
    // height, how fast a planted foot travels backwards (the in-place walking speed), and, simulating the body moving
    // at that speed, how far a planted foot slips in the world during stance and how high each foot lifts.
    private static Gait Measure(GameObject instance, AnimationClip walk, AnimationClip idle, string file)
    {
        var bones = instance.GetComponentsInChildren<Transform>(true);
        Transform Bone(string name) => bones.First(b => b.name == name);
        Transform[] feet = { Bone("Left_Foot"), Bone("Right_Foot") };
        var headBone = Bone("Head");
        var skins = instance.GetComponentsInChildren<SkinnedMeshRenderer>();
        var baked = new Mesh();
        const int samples = 96;
        var foot = new Vector3[samples, 2];
        float ground = float.MaxValue, top = float.MinValue;
        float SoleNow()
        {
            float low = float.MaxValue;
            foreach (var skin in skins)
            {
                skin.BakeMesh(baked, true);
                var matrix = instance.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                foreach (var v in baked.vertices)
                    low = Mathf.Min(low, matrix.MultiplyPoint3x4(v).y);
            }
            return low;
        }
        for (int k = 0; k < samples; k++)
        {
            walk.SampleAnimation(instance, walk.length * k / samples);
            for (int f = 0; f < 2; f++)
                foot[k, f] = instance.transform.InverseTransformPoint(feet[f].position);
            if (k % 4 == 0) ground = Mathf.Min(ground, SoleNow());
            top = Mathf.Max(top, instance.transform.InverseTransformPoint(headBone.position).y);
        }
        idle.SampleAnimation(instance, 0f);
        ground = Mathf.Min(ground, SoleNow());
        Object.DestroyImmediate(baked);
        float stand = (top - ground) * 1.09f;
        float dt = walk.length / samples;
        // Stance = the lowest 12% of each foot's height range (planted, excluding heel strike and toe off).
        var lows = new float[2]; var highs = new float[2];
        for (int f = 0; f < 2; f++)
        {
            lows[f] = float.MaxValue; highs[f] = float.MinValue;
            for (int k = 0; k < samples; k++) { lows[f] = Mathf.Min(lows[f], foot[k, f].y); highs[f] = Mathf.Max(highs[f], foot[k, f].y); }
        }
        bool Stance(int k, int f) => foot[k, f].y <= lows[f] + (highs[f] - lows[f]) * .12f;
        // Direction: planted feet travel backwards under an in-place walk.
        Vector3 sweep = Vector3.zero;
        for (int f = 0; f < 2; f++)
            for (int k = 0; k + 1 < samples; k++)
                if (Stance(k, f) && Stance(k + 1, f))
                    sweep += Vector3.ProjectOnPlane(foot[k + 1, f] - foot[k, f], Vector3.up);
        Vector3 forward = -sweep.normalized;
        // Speed: least squares over every stance interval so a planted foot holds still in the world.
        double num = 0, den = 0;
        for (int f = 0; f < 2; f++)
        {
            var run = new List<(float t, float x)>();
            void Flush()
            {
                if (run.Count >= 3)
                {
                    float tm = run.Average(r => r.t), xm = run.Average(r => r.x);
                    foreach (var (t, x) in run) { num += (t - tm) * (x - xm); den += (t - tm) * (t - tm); }
                }
                run.Clear();
            }
            for (int k = 0; k < samples; k++)
            {
                if (Stance(k, f)) run.Add((dt * k, Vector3.Dot(foot[k, f], forward)));
                else Flush();
            }
            Flush();
        }
        float speed = den > 0 ? (float)(-num / den) : 0f;
        sweep = -forward * speed;
        // Simulate the body travelling at `speed`: a planted foot's world position along the path should not move.
        float slip = 0;
        var csv = new System.Text.StringBuilder("t,left_height,right_height,left_world_forward,right_world_forward\n");
        for (int f = 0; f < 2; f++)
        {
            float start = float.NaN;
            for (int k = 0; k < samples; k++)
            {
                float world = Vector3.Dot(foot[k, f], forward) + speed * dt * k;
                if (Stance(k, f)) { if (float.IsNaN(start)) start = world; slip = Mathf.Max(slip, Mathf.Abs(world - start)); }
                else start = float.NaN;
            }
        }
        for (int k = 0; k < samples; k++)
            csv.AppendLine(string.Join(",", (dt * k).ToString("0.000"), (foot[k, 0].y - ground).ToString("0.0000"), (foot[k, 1].y - ground).ToString("0.0000"),
                (Vector3.Dot(foot[k, 0], forward) + speed * dt * k).ToString("0.0000"), (Vector3.Dot(foot[k, 1], forward) + speed * dt * k).ToString("0.0000")));
        float strideLength = speed * walk.length;
        GaitReport.Add($"{file}/{walk.name}: stand {stand:0.00}, cycle {walk.length:0.00} s, in-place speed {speed:0.000}/s, stride {strideLength:0.000}, " +
            $"max stance slip {slip:0.0000} ({100f * slip / Mathf.Max(strideLength, 1e-4f):0.0}% of stride), foot lift {highs[0] - lows[0]:0.000}/{highs[1] - lows[1]:0.000}, sole-to-ground 0");
        return new Gait { ground = ground, stand = stand, stride = speed, sweep = sweep, slip = slip, csv = csv.ToString() };
    }

    internal static void WriteGaitData(string folder)
    {
        if (string.IsNullOrEmpty(folder)) return;
        foreach (var (key, gait) in gaits)
            File.WriteAllText(Path.Combine(folder, $"Gait-{key.Replace('/', '-')}.csv"), gait.csv);
        File.WriteAllLines(Path.Combine(folder, "Gait-report.txt"), GaitReport);
    }

    internal static string RiggedReport;

    private static Transform RoadWheel(Transform parent, Vector3 at, float radius, float width, Material tyre, Material hub)
    {
        var wheel = Node("Wheel", parent, at);
        var rim = Primitive(wheel, "Tyre", PrimitiveType.Cylinder, Vector3.zero, new Vector3(radius * 2, width * .5f, radius * 2), tyre);
        rim.localRotation = Quaternion.Euler(0, 0, 90);
        var centre = Primitive(wheel, "Hub", PrimitiveType.Cylinder, Vector3.zero, new Vector3(radius * .9f, width * .55f, radius * .9f), hub);
        centre.localRotation = Quaternion.Euler(0, 0, 90);
        // A spoke bar so the turning reads.
        Block(wheel, "Spoke", Vector3.zero, new Vector3(width * 1.15f, radius * 1.7f, radius * .25f), hub);
        return wheel;
    }

    private static MillStreetLife.Vehicle SteamWagon(Transform root, string name, Color paint, int route, float distance,
        float speed, System.Random random)
    {
        var body = Node(name, root, Vector3.zero);
        var livery = Material(name + " livery", paint, .2f, .5f);
        var iron = Material("Vehicle iron", new Color(.04f, .04f, .045f), .6f, .45f);
        var brass = Material("Brushed brass", new Color(.65f, .38f, .15f), .48f, .42f);
        var tyre = Material("Iron tyre", new Color(.05f, .05f, .05f), .5f, .4f);
        var crate = Material("Stall timber", new Color(.3f, .17f, .08f), 0, .3f);
        Block(body, "Chassis", new Vector3(0, .045f, 0), new Vector3(.12f, .018f, .3f), iron);
        Block(body, "Cab", new Vector3(0, .1f, .1f), new Vector3(.12f, .09f, .08f), livery);
        Block(body, "Cab roof", new Vector3(0, .15f, .1f), new Vector3(.135f, .008f, .095f), iron);
        Primitive(body, "Boiler", PrimitiveType.Cylinder, new Vector3(0, .1f, .12f), new Vector3(.05f, .045f, .05f), brass);
        Primitive(body, "Chimney", PrimitiveType.Cylinder, new Vector3(0, .18f, .13f), new Vector3(.016f, .035f, .016f), iron);
        Block(body, "Flatbed", new Vector3(0, .062f, -.05f), new Vector3(.125f, .012f, .19f), livery);
        for (int c = 0; c < 4; c++)
            Block(body, "Load", new Vector3(c % 2 == 0 ? -.03f : .03f, .085f + (c / 2) * .035f, -.05f + (random.Next(3) - 1) * .02f),
                new Vector3(.05f, .033f, .07f), crate);
        var wheels = new[]
        {
            RoadWheel(body, new Vector3(-.068f, .03f, .1f), .03f, .016f, tyre, livery), RoadWheel(body, new Vector3(.068f, .03f, .1f), .03f, .016f, tyre, livery),
            RoadWheel(body, new Vector3(-.068f, .03f, -.1f), .03f, .016f, tyre, livery), RoadWheel(body, new Vector3(.068f, .03f, -.1f), .03f, .016f, tyre, livery),
        };
        return new MillStreetLife.Vehicle { body = body, wheels = wheels, wheelRadius = .03f, length = .3f, cruise = speed, route = route, distance = distance };
    }

    private static MillStreetLife.Vehicle Van(Transform root, string name, Color paint, int route, float distance, float speed)
    {
        var body = Node(name, root, Vector3.zero);
        var livery = Material(name + " livery", paint, .1f, .55f);
        var cream = Material("Van lettering band", new Color(.85f, .77f, .55f), 0, .4f);
        var iron = Material("Vehicle iron", new Color(.04f, .04f, .045f), .6f, .45f);
        var tyre = Material("Iron tyre", new Color(.05f, .05f, .05f), .5f, .4f);
        var glass = Material("Van windscreen", new Color(.08f, .1f, .12f), .1f, .9f);
        Block(body, "Chassis", new Vector3(0, .04f, 0), new Vector3(.11f, .016f, .28f), iron);
        Block(body, "Van body", new Vector3(0, .1f, -.03f), new Vector3(.12f, .1f, .2f), livery);
        Block(body, "Lettering band", new Vector3(0, .12f, -.03f), new Vector3(.123f, .02f, .17f), cream);
        Block(body, "Cab", new Vector3(0, .085f, .1f), new Vector3(.11f, .07f, .06f), livery);
        Block(body, "Windscreen", new Vector3(0, .1f, .131f), new Vector3(.08f, .03f, .002f), glass);
        Block(body, "Lamp", new Vector3(.045f, .06f, .135f), new Vector3(.015f, .015f, .006f), Material("Gas lamp glow", new Color(1f, .8f, .5f), 0, .4f, new Color(4.2f, 2.5f, 1f)));
        var wheels = new[]
        {
            RoadWheel(body, new Vector3(-.062f, .028f, .09f), .028f, .015f, tyre, livery), RoadWheel(body, new Vector3(.062f, .028f, .09f), .028f, .015f, tyre, livery),
            RoadWheel(body, new Vector3(-.062f, .028f, -.09f), .028f, .015f, tyre, livery), RoadWheel(body, new Vector3(.062f, .028f, -.09f), .028f, .015f, tyre, livery),
        };
        return new MillStreetLife.Vehicle { body = body, wheels = wheels, wheelRadius = .028f, length = .28f, cruise = speed, route = route, distance = distance };
    }

    // A two-wheeled costermonger's barrow of fruit, pushed by one of the townsfolk.
    private static MillStreetLife.Vehicle Barrow(Transform root, string name, int route, float distance, float speed,
        GameObject[] cast, System.Random random)
    {
        var body = Node(name, root, Vector3.zero);
        var timber = Material("Stall timber", new Color(.3f, .17f, .08f), 0, .3f);
        var tyre = Material("Iron tyre", new Color(.05f, .05f, .05f), .5f, .4f);
        Block(body, "Tray", new Vector3(0, .055f, .02f), new Vector3(.08f, .02f, .13f), timber);
        for (int c = 0; c < 6; c++)
            Block(body, "Fruit", new Vector3(-.025f + (c % 3) * .025f, .07f, -.02f + (c / 3) * .05f), new Vector3(.022f, .014f, .04f),
                Material($"Produce {c % 4}", new[] { new Color(.75f, .32f, .08f), new Color(.3f, .5f, .12f), new Color(.62f, .1f, .1f), new Color(.8f, .65f, .2f) }[c % 4], 0, .45f));
        foreach (float x in new[] { -.03f, .03f })
            Block(body, "Handle", new Vector3(x, .06f, -.08f), new Vector3(.006f, .006f, .08f), timber);
        var wheels = new[] { RoadWheel(body, new Vector3(-.05f, .035f, .04f), .035f, .01f, tyre, timber), RoadWheel(body, new Vector3(.05f, .035f, .04f), .035f, .01f, tyre, timber) };
        var walkerNode = Node("Costermonger", body, new Vector3(0, 0, -.2f));
        var pusher = RigActor(walkerNode, "ClockMender", .19f, random);
        if (pusher != null)
        {
            // Grips at the ends of the two handles.
            var gripLeft = Node("Grip left", body, new Vector3(-.03f, .06f, -.12f));
            var gripRight = Node("Grip right", body, new Vector3(.03f, .06f, -.12f));
            pusher.Hold(gripLeft, gripRight);
        }
        if (pusher == null && cast.Length > 0)
            PlaceModel(body, cast[random.Next(cast.Length)], new Vector3(0, .07f, -.15f), .14f).name = "Costermonger";
        return new MillStreetLife.Vehicle { body = body, wheels = wheels, wheelRadius = .035f, length = .32f, cruise = speed, route = route, distance = distance, pusher = pusher };
    }
}
