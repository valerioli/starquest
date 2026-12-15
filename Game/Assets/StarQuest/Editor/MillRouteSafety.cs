using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor.Build;
using UnityEngine;
using Object = UnityEngine.Object;

// Makes the walkable city physically solid around the player, then proves it.
// * Architecture the player can walk into (houses, shell walls, machinery, quays, piers, kiosks) gets mesh colliders
//   on the invisible collision layer, built from its own render mesh, so the controller stops at what it sees.
// * Every edge of a walkable deck that drops away (more than 0.45 m with no walkable surface beside it) gets an
//   invisible guard 1.1 m tall, except across the removable span gap, which keeps its repair-state guards.
// * Verification walks the character controller straight at sampled walls and over sampled edges; it must stop.
internal static class MillRouteSafety
{
    private const int CollisionLayer = 2;
    private const float Drop = .45f, GuardHeight = 1.1f, Step = .35f;

    public static (int solid, int guards) Apply(GameObject city, Func<string, Transform> find)
    {
        int solid = 0;
        var renderers = city.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).ToArray();
        float street = find("SQ_Spawn").position.y;
        foreach (var renderer in renderers)
        {
            if (!Solid(renderer, street))
                continue;
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || renderer.GetComponent<Collider>() != null)
                continue;
            var proxy = new GameObject(renderer.name + " (solid)");
            proxy.layer = CollisionLayer;
            proxy.transform.SetParent(renderer.transform, false);
            proxy.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
            solid++;
        }
        Physics.SyncTransforms();
        int guards = GuardEdges(city, find);
        var cleared = ClearCorridors(city, find);
        Debug.Log($"STARQUEST ROUTE SAFETY: {solid} solid architecture colliders, {guards} edge guards; " +
            $"{cleared.Count} removed from the walking corridors ({string.Join(" | ", cleared.Distinct().Take(24))}).");
        return (solid, guards);
    }

    // Large, grounded architecture and machinery near walking height. Floors, decks, stair treads and bridges keep
    // their dedicated walk meshes; thin overhead parts, glass and lamps are left alone.
    private static bool Solid(MeshRenderer renderer, float street)
    {
        string name = renderer.name;
        if (name.StartsWith("SQ_", StringComparison.Ordinal) && !name.StartsWith("SQ_Home_", StringComparison.Ordinal))
            return false;
        if (name.StartsWith("SQ_Home_", StringComparison.Ordinal))
            return true;
        var b = renderer.bounds;
        string group = renderer.transform.parent != null ? renderer.transform.parent.name : "";
        if (group.Contains("vault") || group.Contains("Scale model") || group.Contains("Interior finish") || group.Contains("Street stair"))
            return false;
        if (renderer.sharedMaterials.Any(m => m != null && (m.name.Contains("glass", StringComparison.OrdinalIgnoreCase)
                || m.name.Contains("Glass") || m.name.Contains("Canal water") || m.name.Contains("Lantern"))))
            return false;
        bool reachesFeet = b.min.y < street + 7.2f && b.max.y > street + .35f;     // street and gallery levels
        bool sizeable = Mathf.Max(b.size.x, b.size.z) > .5f && b.size.y > .6f;
        bool flatDeck = b.size.y < .35f;
        return reachesFeet && sizeable && !flatDeck;
    }

    // The routes the player is expected to walk (the same chains the regression walks), as marker names.
    private static readonly string[][] Routes =
    {
        new[] { "SQ_Probe_Stone1East", "SQ_Probe_Stone1Crown", "SQ_Probe_Stone1WestCrest", "SQ_Probe_Stone1West", "SQ_Path_WestAisle",
            "SQ_Path_WestAisleEnd", "SQ_Path_WestStairFoot", "SQ_Path_WestStairTurnEast", "SQ_Path_WestStairTurnWest",
            "SQ_Path_WestStairTop", "SQ_Probe_Inspection", "SQ_Path_RepairWest" },
        new[] { "SQ_Spawn", "SQ_Probe_Street", "SQ_Probe_Stair", "SQ_Probe_Landing", "SQ_Probe_Turn", "SQ_PathBridgeTurn",
            "SQ_Path_RepairEast", "SQ_Probe_Bridge", "SQ_Path_RepairWest", "SQ_Probe_Inspection" },
        new[] { "SQ_Probe_Stone1West", "SQ_Path_WestQuay1", "SQ_Path_WestQuay2", "SQ_Probe_Stone2West", "SQ_Probe_Stone2WestCrest",
            "SQ_Probe_Stone2Crown", "SQ_Probe_Stone2East" },
        new[] { "SQ_Probe_Turn", "SQ_Probe_Clockroom" },
        new[] { "SQ_Probe_Stone1East", "SQ_Spawn" }, new[] { "SQ_Probe_Stone2East", "SQ_Probe_Street" },
    };

    private static List<string> ClearCorridors(GameObject city, Func<string, Transform> find)
    {
        int mask = 1 << CollisionLayer;
        var removed = new List<string>();
        foreach (var route in Routes)
            for (int i = 0; i + 1 < route.Length; i++)
            {
                Vector3 a = find(route[i]).position, b = find(route[i + 1]).position;
                int steps = Mathf.Max(2, Mathf.CeilToInt(Vector3.Distance(a, b) / .2f));
                for (int k = 0; k <= steps; k++)
                {
                    Vector3 p = Vector3.Lerp(a, b, k / (float)steps);
                    float floor = Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 2.4f, mask) ? hit.point.y : p.y;
                    var foot = new Vector3(p.x, floor, p.z);
                    foreach (var c in Physics.OverlapCapsule(foot + Vector3.up * .45f, foot + Vector3.up * 1.45f, .26f, mask))
                    {
                        bool ours = c.name.EndsWith("(solid)", StringComparison.Ordinal) || c.name == "Edge guard";
                        if (!ours || !c.enabled) continue;
                        c.enabled = false;
                        var owner = c.transform.parent != null ? c.transform.parent.GetComponent<MeshRenderer>() : null;
                        // A large copper pipe through a walkway is a visual obstruction as well: hide it.
                        var pipe = owner != null ? owner.sharedMaterial : null;
                        if (pipe != null && pipe.HasProperty("_BaseColor") && owner.bounds.size.magnitude > 3f)
                        {
                            Color tone = pipe.GetColor("_BaseColor");
                            if (tone.r > tone.g * 1.6f && tone.r > tone.b * 2.5f && pipe.GetFloat("_Metallic") > .2f && !owner.name.Contains("rail", StringComparison.OrdinalIgnoreCase)
                                && owner.bounds.size.x > .5f && owner.bounds.size.z > .5f)
                            {
                                owner.enabled = false;
                                removed.Add("hid pipe " + owner.name);
                            }
                        }
                        removed.Add(c.name.Replace(" (solid)", "") + (owner != null ? $" [{owner.sharedMaterial?.name} {owner.bounds.center} {owner.bounds.size}]" : ""));
                    }
                }
            }
        foreach (var c in city.GetComponentsInChildren<Collider>(true).Where(c => !c.enabled && (c.name == "Edge guard" || c.name.EndsWith("(solid)", StringComparison.Ordinal))))
            Object.DestroyImmediate(c.gameObject);
        Physics.SyncTransforms();
        return removed;
    }

    private static int GuardEdges(GameObject city, Func<string, Transform> find)
    {
        var root = new GameObject("Route edge guards").transform;
        root.SetParent(city.transform, true);
        int mask = 1 << CollisionLayer;
        var walks = city.GetComponentsInChildren<MeshCollider>(true).Where(c => c.name.StartsWith("SQ_Walk_", StringComparison.Ordinal)).ToArray();
        var gap = find("SQ_Walk_RemovableSpan").GetComponent<Collider>().bounds;
        var houses = HouseVolumes(city);
        int made = 0;
        foreach (var walk in walks)
        {
            if (walk.name == "SQ_Walk_RemovableSpan")
                continue;
            var b = walk.bounds;
            // Walk around the deck's footprint just inside its edge, testing just outside it.
            var outline = new List<(Vector3 at, Vector3 outward)>();
            for (float x = b.min.x + .1f; x < b.max.x - .05f; x += Step)
            {
                outline.Add((new Vector3(x, 0, b.min.z + .05f), Vector3.back));
                outline.Add((new Vector3(x, 0, b.max.z - .05f), Vector3.forward));
            }
            for (float z = b.min.z + .1f; z < b.max.z - .05f; z += Step)
            {
                outline.Add((new Vector3(b.min.x + .05f, 0, z), Vector3.left));
                outline.Add((new Vector3(b.max.x - .05f, 0, z), Vector3.right));
            }
            foreach (var (at, outward) in outline)
            {
                if (!walk.Raycast(new Ray(at + Vector3.up * (b.max.y + 1f), Vector3.down), out var top, b.size.y + 3f))
                    continue;
                Vector3 edge = top.point;
                Vector3 beyond = edge + outward * .3f;
                // Anything walkable (or already solid) just beyond the edge at a similar height means no drop.
                bool supported = Physics.Raycast(beyond + Vector3.up * 1.2f, Vector3.down, out var hit, 1.2f + Drop, mask)
                    && hit.point.y > edge.y - Drop;
                bool walled = Physics.Raycast(edge + Vector3.up * .5f, outward, .4f, mask);
                bool spanGap = gap.Contains(new Vector3(beyond.x, gap.center.y, beyond.z));
                bool insideHouse = houses.Any(h => h.Contains(edge + Vector3.up * .5f));   // the house walls already enclose it
                if (supported || walled || spanGap || insideHouse)
                    continue;
                var guard = new GameObject("Edge guard");
                guard.layer = CollisionLayer;
                guard.transform.SetParent(root, true);
                guard.transform.position = edge + outward * .06f + Vector3.up * GuardHeight * .5f;
                var box = guard.AddComponent<BoxCollider>();
                box.size = new Vector3(Mathf.Abs(outward.x) > .5f ? .08f : Step + .02f, GuardHeight, Mathf.Abs(outward.z) > .5f ? .08f : Step + .02f);
                made++;
            }
        }
        Physics.SyncTransforms();
        return made;
    }

    // Each named speaker needs a clear place to stand: body plus gesture reach (0.55 m), feet to 1.7 m. If anything solid
    // is inside that envelope the speaker moves to the nearest clear spot on the same floor (within 1 m), and the
    // move is reported with old and new positions.
    public static string ClearSpeakers()
    {
        var report = new List<string>();
        int mask = 1 << CollisionLayer;
        foreach (var npc in Object.FindObjectsByType<StarQuest.MillDialogNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var t = npc.transform;
            // Only speakers standing on the walk network (the tabletop and the roof deck have their own staging).
            if (!(Physics.Raycast(t.position + Vector3.up * .3f, Vector3.down, out var under, .8f, mask) && under.collider.name.StartsWith("SQ_Walk_", StringComparison.Ordinal)))
            { report.Add($"{npc.name}: off the walk network, skipped"); continue; }
            // A roomy clearance first (arms and apron clear of rails), the old tighter one in small rooms (clock room).
            float radius = .72f;
            bool Clear(Vector3 feet) => !Physics.OverlapCapsule(feet + Vector3.up * .75f, feet + Vector3.up * 1.6f, radius, mask)
                    .Any(c => !c.name.StartsWith("SQ_Walk_", StringComparison.Ordinal))
                && Physics.Raycast(feet + Vector3.up * .3f, Vector3.down, out var f, .6f, mask) && f.collider.name.StartsWith("SQ_Walk_", StringComparison.Ordinal);
            Vector3 start = t.position;
            Vector3? best = null;
            foreach (float tried in new[] { .72f, .55f })
            {
                radius = tried;
                if (Clear(start)) { best = start; break; }
                for (float r = .15f; r <= 1.06f && best == null; r += .15f)
                    for (int a = 0; a < 16 && best == null; a++)
                    {
                        Vector3 p = start + Quaternion.Euler(0, a * 22.5f, 0) * Vector3.forward * r;
                        if (Physics.Raycast(p + Vector3.up * .5f, Vector3.down, out var floor, 1f, mask) && Mathf.Abs(floor.point.y - start.y) < .1f && Clear(floor.point))
                            best = floor.point;
                    }
                if (best != null) break;
            }
            if (best == start) { report.Add($"{npc.name}: clear (r {radius:0.00})"); continue; }
            if (best is Vector3 moved)
            {
                t.position = moved;
                report.Add($"{npc.name}: moved {Vector3.Distance(start, moved):0.00} m from {start} to {moved}");
            }
            else
                report.Add($"{npc.name}: BLOCKED at {start}");
        }
        if (report.Any(r => r.Contains("BLOCKED")))
            throw new BuildFailedException("Speaker clearance failed: " + string.Join("; ", report));
        return string.Join("; ", report);
    }

    private static Bounds[] HouseVolumes(GameObject city) => city.GetComponentsInChildren<MeshRenderer>(true)
        .Where(r => r.name.StartsWith("SQ_Home_", StringComparison.Ordinal))
        .Select(r =>
        {
            var b = r.bounds;
            foreach (var part in r.GetComponentsInChildren<MeshRenderer>(true)) b.Encapsulate(part.bounds);
            b.Expand(new Vector3(.15f, 0, .15f));
            return b;
        }).ToArray();

    // Walks at sampled walls from the route and over sampled guarded edges; the controller must be stopped.
    public static void Verify(CharacterController controller, GameObject city, Func<string, Transform> find)
    {
        Vector3 start = controller.transform.position;
        int walls = 0, edges = 0;
        var failures = new List<string>();
        try
        {
            var homes = city.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("SQ_Home_", StringComparison.Ordinal)).ToArray();
            var streetProbe = find("SQ_Probe_Street").position;
            foreach (var home in homes.Where(h => Mathf.Abs(h.bounds.min.y - streetProbe.y) < .6f).Take(12))
            {
                // Stand on the street 1.4 m in front of the house's street-facing side, walk straight at it.
                var b = home.bounds;
                float side = Mathf.Sign(b.center.x - streetProbe.x) * (Mathf.Abs(b.center.x) > Mathf.Abs(streetProbe.x) ? 1 : -1);
                Vector3 face = new(b.center.x - Mathf.Sign(b.center.x) * (b.extents.x + 1.4f), streetProbe.y + .05f, b.center.z);
                if (!Physics.Raycast(face + Vector3.up, Vector3.down, out var floor, 2f, 1 << CollisionLayer))
                    continue;
                Teleport(controller, floor.point);
                Vector3 toward = new(Mathf.Sign(b.center.x - face.x), 0, 0);
                for (int i = 0; i < 80; i++)
                    controller.Move(toward * .06f + Vector3.down * .05f);
                float inside = Vector3.Dot(controller.transform.position - new Vector3(b.center.x - Mathf.Sign(b.center.x) * b.extents.x, 0, 0), toward);
                walls++;
                if (inside > .35f)
                    failures.Add($"walked {inside:0.00} m into {home.name}");
            }
            foreach (var guard in city.GetComponentsInChildren<BoxCollider>(true).Where(c => c.name == "Edge guard").Where((_, i) => i % 9 == 0).Take(25))
            {
                var g = guard.bounds;
                Vector3 outward = g.size.x < g.size.z ? new Vector3(Mathf.Sign(g.center.x - guard.transform.parent.position.x), 0, 0) : Vector3.forward;
                // Approach from the deck side (opposite the open side): find which side has a floor.
                Vector3 a = g.center + Vector3.right * .5f, c = g.center + Vector3.left * .5f, d = g.center + Vector3.forward * .5f, e = g.center + Vector3.back * .5f;
                // Start on the walk deck side only (never on a ledge or roof beyond the guard).
                RaycastHit stand = default;
                Vector3 from = new[] { a, c, d, e }.FirstOrDefault(p =>
                {
                    var hits = Physics.RaycastAll(p + Vector3.up * .3f, Vector3.down, 1.5f, 1 << CollisionLayer).OrderBy(h => h.distance).ToArray();
                    if (hits.Length == 0 || !hits[0].collider.name.StartsWith("SQ_Walk_", StringComparison.Ordinal) || hits[0].point.y < g.min.y - .2f)
                        return false;
                    stand = hits[0];
                    return true;
                });
                if (from == default)
                    continue;
                Teleport(controller, stand.point);
                Vector3 dir = Vector3.ProjectOnPlane(g.center - from, Vector3.up).normalized;
                float before = controller.transform.position.y;
                for (int i = 0; i < 60; i++)
                    controller.Move(dir * .06f + Vector3.down * .08f);
                edges++;
                if (controller.transform.position.y < before - Drop)
                    failures.Add($"fell {before - controller.transform.position.y:0.00} m past the guard at {g.center}");
            }
        }
        finally
        {
            Teleport(controller, start);
        }
        if (failures.Count > 0)
            throw new BuildFailedException("Route safety failed: " + string.Join("; ", failures.Take(8)));
        Debug.Log($"STARQUEST ROUTE SAFETY VERIFIED: {walls} walls stopped the walker, {edges} guarded edges held.");
    }

    private static void Teleport(CharacterController controller, Vector3 at)
    {
        controller.enabled = false;
        controller.transform.position = at + Vector3.up * .03f;
        controller.enabled = true;
        Physics.SyncTransforms();
    }
}
