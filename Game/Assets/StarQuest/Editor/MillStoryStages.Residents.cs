using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StarQuest;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// The owner's playtest (29 Nov): the city's people were unanimated statues, only five could talk, and the big
// generated facades at the ends of the hall were blurry. This replaces the statues with rigged residents who walk
// checked routes on the streets and talk when you press E beside them, and rebuilds the end-of-hall facades as
// grand brick buildings from the terrace kit.
internal static partial class MillStoryStages
{
    private static readonly (string rig, string name, string[] lines)[] Residents =
    {
        ("ClockMender", "Pell, the clock mender", new[] { "Every clock in this city stops when the mill does. Not mine, mind - I wind mine by hand.", "If you're going up the east stairs, mind the third step. It creaks." }),
        ("QuietNoodleCook", "Wu, the noodle cook", new[] { "Hungry? The stall opens when the lamps come back on.", "My broth has been simmering since the bell rang. Somebody had better fix that bridge." }),
        ("BasinAdmiral", "The Basin Admiral", new[] { "I command every boat on this canal. All three of them.", "The water's been still all week. A canal should hum when the wheel turns." }),
        ("WeatherBookkeeper", "Hale, the weather bookkeeper", new[] { "I write down the sky every evening. Tonight it says: something large is coming.", "The photographer on the roof has better plates than I have. Ask about the dark mark." }),
        ("WeatherClerk", "Ash, the weather clerk", new[] { "The barometer dropped twice this morning. It's never done that.", "They say the lamp can make you big as a house. Or small as a button." }),
        ("Luz", "Luz", new[] { "Can't stop - running messages for the clockmaker!", "Have you seen the star shards? They're scattered all over the city." }),
    };

    internal static MillStreetLife CityResidents;

    // A renderer from a generated model: its object, mesh or a material carries the generator's id.
    private static bool Generated(MeshRenderer r, string id)
    {
        bool Has(string name) => name != null && name.IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0;
        if (Has(r.name) || Has(r.transform.parent != null ? r.transform.parent.name : null)) return true;
        var filter = r.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null && Has(filter.sharedMesh.name)) return true;
        return r.sharedMaterials.Any(m => m != null && Has(m.name));
    }

    internal static string BuildCityResidents(GameObject city, MillInteriorStory story, Func<string, Transform> find)
    {
        Vector3 origin = find("SQ_Probe_Stone1Crown").position;
        Vector3 east = Vector3.ProjectOnPlane(find("SQ_Probe_Stone1East").position - origin, Vector3.up).normalized;
        Vector3 north = Vector3.ProjectOnPlane(find("SQ_Probe_Stone2Crown").position - origin, Vector3.up).normalized;
        Vector3 P(float x, float y) => origin + east * x + north * (y - 9.6f) + Vector3.up * (find("SQ_Spawn").position.y - origin.y);
        float street = find("SQ_Spawn").position.y;
        int mask = 1 << 2;

        // Retire the unanimated statues standing in the streets (generated characters baked into the city file).
        int statues = 0;
        var retired = new List<string>();
        foreach (var r in city.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!r.enabled || !Generated(r, "tripo")) continue;
            var b = r.bounds;
            bool figure = b.size.y > 1.2f && b.size.y < 2.3f && b.size.x < 1.2f && b.size.z < 1.2f && Mathf.Abs(b.min.y - street) < .5f;
            if (figure && r.GetComponentInParent<Animator>() == null) { r.enabled = false; foreach (var c in r.GetComponents<Collider>()) c.enabled = false; statues++; retired.Add($"{r.name} {b.size.x:0.0}x{b.size.y:0.0}x{b.size.z:0.0} at {b.center}"); }
        }

        // Candidate lanes along both streets and both quays, sampled every 0.5 m; a run continues only while the floor
        // is flat street and a resident-sized capsule is clear of anything solid.
        var runs = new List<Vector3[]>();
        foreach (float x in new[] { 5.6f, 2.55f, -2.55f, -5.5f })
        {
            var run = new List<Vector3>();
            void Close() { if (run.Count >= 9) runs.Add(run.ToArray()); run = new List<Vector3>(); }
            for (float y = -5.6f; y <= 28f; y += .5f)
            {
                Vector3 p = P(x, y);
                bool floor = Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 1.6f, mask).OrderBy(h => h.distance)
                    .FirstOrDefault() is RaycastHit hit && hit.collider != null && hit.collider.name.StartsWith("SQ_Walk_", StringComparison.Ordinal) && Mathf.Abs(hit.point.y - street) < .08f;
                bool clear = floor && !Physics.CheckCapsule(p + Vector3.up * .45f, p + Vector3.up * 1.6f, .32f, mask);
                if (clear) run.Add(p); else Close();
            }
            Close();
        }

        // Built at the world origin (so route points are world points), then moved under the city keeping that pose.
        var root = new GameObject("City residents").transform;
        var routes = runs.Select(r => new MillStreetLife.Route { points = new[] { r[0], r[r.Length - 1] }, loop = false }).ToArray();
        var walkers = new List<MillStreetLife.Walker>();
        var random = new System.Random(29);
        int i = 0;
        foreach (var (rig, name, lines) in Residents.Concat(Residents.Take(4)))
        {
            if (routes.Length == 0) break;
            int route = i % routes.Length;
            var body = Node(name, root, Vector3.zero);
            var figure = Node("Figure", body, Vector3.zero);
            var walkerRig = RigActor(figure, rig, 1.62f + (float)random.NextDouble() * .12f, random, rig == "Luz" ? "run" : "walk");
            if (walkerRig == null) { Object.DestroyImmediate(body.gameObject); continue; }
            float length = Vector3.Distance(routes[route].points[0], routes[route].points[1]);
            walkers.Add(new MillStreetLife.Walker
            {
                body = body, figure = figure, rig = walkerRig, route = route, distance = (float)random.NextDouble() * length,
                speed = rig == "Luz" ? 2.6f : 1.05f + (float)random.NextDouble() * .35f, pauseChance = rig == "Luz" ? 0 : .35f,
                reverse = i % 2 == 1, phase = i, displayName = name, lines = lines,
            });
            i++;
        }
        var life = root.gameObject.AddComponent<MillStreetLife>();
        life.Configure(story, routes, walkers.ToArray(), new MillStreetLife.Vehicle[0], new Rect(0, 0, 0, 0), P(0, 30f));
        life.Settle();
        root.SetParent(city.transform, true);
        CityResidents = life;
        Debug.Log("STARQUEST STATUES RETIRED: " + string.Join("; ", retired));
        return $"{statues} statues retired, {walkers.Count} residents on {routes.Length} checked street routes ({string.Join(", ", runs.Select(r => $"{Vector3.Distance(r[0], r[r.Length - 1]):0}m"))})";
    }

    // The large generated facades at the ends of the hall (TenementArcade) rebuilt as grand brick buildings: three or
    // four tall storeys, a shopfront ground floor, string courses, sashes, cornice and a slate roof.
    internal static string RebuildGrandFacades(GameObject city, Func<string, Transform> find)
    {
        Vector3 origin = find("SQ_Probe_Stone1Crown").position;
        var look = TerraceMaterials();
        var random = new System.Random(1888);
        int built = 0;
        foreach (var r in city.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!r.enabled || !Generated(r, "c5539654")) continue;
            var b = r.bounds;
            // Front faces the hall's middle; the long horizontal side is the frontage.
            bool frontageAlongZ = b.size.z >= b.size.x;
            Vector3 along = frontageAlongZ ? Vector3.forward : Vector3.right;
            Vector3 face = frontageAlongZ ? new Vector3(Mathf.Sign(origin.x - b.center.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(origin.z - b.center.z));
            float halfAlong = frontageAlongZ ? b.extents.z : b.extents.x;
            float halfAcross = frontageAlongZ ? b.extents.x : b.extents.z;
            float floor = b.min.y, height = b.size.y;
            float rise = 1.1f;
            int storeys = Mathf.Clamp(Mathf.RoundToInt((height - rise - .4f) / 2.3f), 2, 4);
            float storey = (height - rise - .4f) / storeys;
            float k = storey / Storey;
            var centre = new Vector3(b.center.x, floor, b.center.z);
            var kit = new MillMeshKit();
            foreach (var wall in look.Walls) kit.Tile(wall, .62f);
            kit.Tile(look.Slate, .7f); kit.Tile(look.Dressing, .8f);
            var wallMat = look.Walls[random.Next(look.Walls.Length)];
            float front = halfAcross;
            Box(kit, look.Dressing, centre, face, along, 0, 0, .2f, halfAcross * 2 + .04f, halfAlong * 2 + .04f, .4f);
            Box(kit, wallMat, centre, face, along, 0, 0, .4f + storeys * storey * .5f, halfAcross * 2, halfAlong * 2, storeys * storey);
            // Ground floor: a rusticated sandstone band with tall lit shop windows and a fascia.
            Box(kit, look.Dressing, centre, face, along, front + .02f, 0, .4f + storey * .5f, .05f, halfAlong * 2, storey);
            int bays = Mathf.Max(2, Mathf.FloorToInt(halfAlong * 2 / 1.6f));
            for (int w = 0; w < bays; w++)
            {
                float t = Mathf.Lerp(-halfAlong + .8f, halfAlong - .8f, bays == 1 ? .5f : w / (float)(bays - 1));
                Sash(kit, look, random, centre, face, along, front + .03f, t, .7f, 1.05f * k * .9f, storey * .62f);
            }
            Box(kit, look.Doors[random.Next(look.Doors.Length)], centre, face, along, front + .06f, 0, .4f + storey + .06f, .08f, halfAlong * 2 - .2f, .32f);
            for (int s = 1; s < storeys; s++)
            {
                Box(kit, look.Dressing, centre, face, along, front + .03f, 0, .4f + s * storey, .07f, halfAlong * 2 + .04f, .12f);
                for (int w = 0; w < bays; w++)
                {
                    float t = Mathf.Lerp(-halfAlong + .8f, halfAlong - .8f, bays == 1 ? .5f : w / (float)(bays - 1));
                    Sash(kit, look, random, centre, face, along, front, t, .4f + s * storey + .35f * k, .5f * k, storey * .55f);
                }
            }
            float eave = .4f + storeys * storey;
            Box(kit, look.Dressing, centre, face, along, front + .06f, 0, eave - .1f, .16f, halfAlong * 2 + .1f, .22f);             // cornice
            Vector3 W(float across, float off, float up) => centre + face * across + along * off + Vector3.up * up;
            float hw = halfAlong + .08f;
            foreach (float dir in new[] { 1f, -1f })
                kit.Polygon(look.Slate, face * dir + Vector3.up, W(dir * (halfAcross + .14f), -hw, eave - .05f), W(dir * (halfAcross + .14f), hw, eave - .05f), W(0, hw, eave + rise), W(0, -hw, eave + rise));
            foreach (float end in new[] { -1f, 1f })
            {
                kit.Polygon(wallMat, along * end, W(halfAcross, end * halfAlong, eave), W(-halfAcross, end * halfAlong, eave), W(0, end * halfAlong, eave + rise));
                Box(kit, wallMat, centre, face, along, -.2f, end * (halfAlong - .4f), eave + rise * .6f + .4f, .6f, .5f, rise + .9f);
            }
            var holder = new GameObject("Grand facade").transform;
            kit.Emit(holder, r.name + " grand facade", Models);
            holder.SetParent(r.transform, true);
            r.enabled = false;
            built++;
        }
        return $"{built} generated facades rebuilt as grand brick buildings";
    }
}
