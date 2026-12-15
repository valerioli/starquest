using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Interior finish pass (Art/Claude-Interior-Polish-2026-11-28.md): a grand, occupied, well-kept borough rather
// than an unfinished shell. Surface and trim only — walk meshes, guards, anchors and the flywheel sweep are
// untouched, and every addition is visual (no colliders).
internal static class MillInteriorFinish
{
    private const string Folder = "Assets/StarQuest/GeneratedInterior/StoryModels";

    public static void Apply(GameObject city, Func<string, Transform> find)
    {
        Vector3 origin = find("SQ_Probe_Stone1Crown").position;
        Vector3 east = Vector3.ProjectOnPlane(find("SQ_Probe_Stone1East").position - origin, Vector3.up).normalized;
        Vector3 north = Vector3.ProjectOnPlane(find("SQ_Probe_Stone2Crown").position - origin, Vector3.up).normalized;
        Vector3 P(float x, float y, float z) => origin + east * x + north * (y - 9.6f) + Vector3.up * (z - 1.035f);
        Quaternion along = Quaternion.LookRotation(north, Vector3.up);

        var (ashlar, ashlarN) = MillTextures.Ashlar("Ashlar", 31);
        var (planks, planksN) = MillTextures.Planks("Planks", 41);
        var (setts, settsN) = MillTextures.Setts("City-Setts", 23);
        var quayStone = Surface("Finish - dressed ashlar", Color.white, 0, .3f, ashlar, ashlarN, 1.1f);
        var deckOak = Surface("Finish - gallery oak", new Color(.95f, .9f, .85f), 0, .32f, planks, planksN, .9f);
        var ironPaint = Surface("Finish - blue-black painted iron", new Color(.07f, .09f, .11f), .55f, .5f);
        var joistOak = Surface("Finish - joist oak", new Color(.55f, .4f, .3f), 0, .3f, planks, planksN, .6f);
        var brass = Surface("Finish - aged brass", new Color(.62f, .42f, .17f), .85f, .6f);
        var coping = Surface("Finish - sandstone coping", new Color(1.08f, 1.02f, .94f), 0, .35f, ashlar, ashlarN, .7f);
        var settsLight = Surface("Finish - setts limestone", new Color(.92f, .86f, .76f), 0, .45f, setts, settsN, 1.1f);
        var settsWarm = Surface("Finish - setts warm", new Color(.78f, .66f, .54f), 0, .45f, setts, settsN, 1.1f);
        var settsDark = Surface("Finish - setts granite", new Color(.6f, .58f, .56f), 0, .5f, setts, settsN, 1.1f);
        var windowLit = Surface("Finish - shop sash lit", Color.white, 0, .7f, MillTextures.Sash("Sash-Lit", true, 1), null, 1,
            new Color(2.2f, 1.4f, .7f), MillTextures.SashGlow("Sash-Glow"));
        var glazing = Surface("Finish - clerestory glazing", Color.white, .1f, .88f, MillTextures.Sash("Sash-Dark", false, 2));
        var lanternGlow = Surface("Finish - lantern glass", new Color(1f, .78f, .48f), 0, .6f, null, null, 1, new Color(3.4f, 2.1f, .9f));

        var renderers = city.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled).ToArray();
        int surfaces = 0;
        void Finish(Func<MeshRenderer, bool> pick, Func<Material, Material> remap, float tile)
        {
            foreach (var renderer in renderers.Where(pick))
            {
                BoxUV(renderer, tile);
                renderer.sharedMaterials = renderer.sharedMaterials.Select(remap).ToArray();
                surfaces++;
            }
        }
        bool Uses(MeshRenderer r, string material) => r.sharedMaterials.Any(m => m != null && m.name == material);
        // Quay blocks and wall piers: the near-black placeholder becomes dressed ashlar.
        Finish(r => Uses(r, "Material_5") && !r.name.StartsWith("SQ_", StringComparison.Ordinal),
            m => m != null && m.name == "Material_5" ? quayStone : m, 1.4f);
        // Gallery decks along both walls: oak boards.
        var decks = renderers.Where(r => Uses(r, "Material_4") && r.bounds.size.y < .7f
            && Mathf.Max(r.bounds.size.x, r.bounds.size.z) > 10f && r.bounds.center.y > 3.5f).ToArray();
        Finish(r => Uses(r, "Material_4"), m => m != null && m.name == "Material_4" ? deckOak : m, 1.2f);
        // Shop windows and clerestory glazing: real sashes instead of flat colour.
        Finish(r => Uses(r, "Material_7"), m => m != null && m.name == "Material_7" ? windowLit : m, 1.9f);
        Finish(r => Uses(r, "Material_6"), m => m != null && m.name == "Material_6" ? glazing : m, 1.0f);
        // The street setts read as a coloured checkerboard: keep the paving pattern, narrow the palette.
        Finish(r => r.name == "Jointed pavers and sandstone sett bands", m => m == null ? m
            : m.name.Contains("limestone") ? settsLight : m.name.Contains("enamel") || m.name.Contains("bronze") ? settsDark : settsWarm, .9f);
        Finish(r => r.name == "Individually jointed sandstone pavers", m => m, .9f);
        // The clock-room door frame and alcove: their flat, untextured limestone becomes dressed stone.
        var limestone = Surface("Finish - dressed limestone", new Color(1.18f, 1.12f, 1.02f), 0, .3f, ashlar, ashlarN, .9f);
        Finish(r => r.name == "ServiceDoorFrame" || r.name == "ClockmakerAlcove",
            m => m != null && m.name.StartsWith("Stone_Limestone", StringComparison.Ordinal) ? limestone : m, .7f);
        // Stone bridge approaches: the sloped ramps read as dark checkered wedges; give them setts on the walking
        // face and dressed ashlar on their sides (one material per slot, all box-projected).
        Finish(r => r.name.Contains("setted approach"), m => m == null ? m
            : m.name.Contains("limestone") ? coping : m.name.Contains("brick") || m.name.Contains("mortar") ? quayStone : settsWarm, 1.0f);
        // The transmission bridge piers had no UVs, so their stone smeared into a lumpy rock: dressed ashlar.
        Finish(r => r.name == "LeftPier" || r.name == "RightPier", m => quayStone, 1.1f);
        // The clock-room shell: real tiling on its brick, lintels and jambs.
        Finish(r => r.name.StartsWith("Brick-lined clock room", StringComparison.Ordinal), m => m, 1.2f);

        // Other overhead slabs (balconies and landings seen from the route below) get a soffit too.
        var overhead = renderers.Where(r => !decks.Contains(r) && !r.name.StartsWith("SQ_", StringComparison.Ordinal)
            && r.bounds.size.y < .6f && r.bounds.size.x > 1.5f && r.bounds.size.z > 1.5f && Mathf.Max(r.bounds.size.x, r.bounds.size.z) > 4f
            && r.bounds.min.y > origin.y + 1.4f && r.bounds.min.y < origin.y + 14f).ToArray();
        var kit = new MillMeshKit();
        kit.Tile(joistOak, 1.2f); kit.Tile(ironPaint, 1f); kit.Tile(coping, .9f);
        // Gallery undersides: joists, a painted iron fascia and cast-iron brackets anchored in the masonry.
        int brackets = 0;
        foreach (var deck in decks)
        {
            var b = deck.bounds;
            float side = Mathf.Sign(b.center.x);
            float outer = b.center.x + side * b.extents.x, inner = b.center.x - side * b.extents.x;
            for (float z = b.min.z + .5f; z < b.max.z - .3f; z += 1.15f)
                kit.Box(joistOak, new Vector3(b.center.x, b.min.y - .11f, z), new Vector3(b.size.x - .12f, .22f, .12f));
            kit.Box(ironPaint, new Vector3(inner + side * .04f, b.min.y + b.size.y * .5f - .12f, b.center.z), new Vector3(.08f, b.size.y + .26f, b.size.z));
            kit.Box(brass, new Vector3(inner - side * .005f, b.max.y - .06f, b.center.z), new Vector3(.02f, .04f, b.size.z));
            for (float z = b.min.z + 1.2f; z < b.max.z - 1f; z += 3.45f)
            {
                Vector3 wall = new(outer - side * .05f, b.min.y - 1.25f, z), under = new(outer - side * 1.45f, b.min.y - .05f, z);
                kit.OrientedBox(ironPaint, (wall + under) * .5f, Quaternion.LookRotation(under - wall, Vector3.forward), new Vector3(.09f, .13f, (under - wall).magnitude));
                kit.Box(ironPaint, new Vector3(outer - side * .04f, b.min.y - .65f, z), new Vector3(.06f, 1.3f, .1f));
                kit.Box(brass, new Vector3(outer - side * .08f, b.min.y - 1.25f, z), new Vector3(.03f, .22f, .22f));
                brackets++;
            }
        }
        var (boards, undersides) = Undersides(renderers.Where(r => !decks.Contains(r) && !overhead.Contains(r)
            && !r.name.StartsWith("SQ_", StringComparison.Ordinal) && (r.transform.parent == null || !r.transform.parent.name.Contains("vault"))).ToArray(),
            origin.y + 2.3f, origin.y + 14f, origin);
        overhead = overhead.Concat(undersides.Select(b => (MeshRenderer)null)).ToArray();
        var slabs = overhead.Where(r => r != null).Select(r => r.bounds).Concat(undersides).ToArray();
        // A boarded soffit under every real underside face (following the geometry, never bridging open gaps).
        foreach (var face in boards)
            kit.Box(joistOak, new Vector3(face.center.x, face.min.y - .05f, face.center.z), new Vector3(face.size.x, .05f, face.size.z));
        // Balconies: a continuous boarded soffit (the old support blocks now sit in it), edge beams, and a load path
        // from soffit to diagonal brace to an anchor plate on the wall side.
        foreach (var b in slabs)
        {
            bool alongZ = b.size.z >= b.size.x;
            if (!undersides.Contains(b))
                kit.Box(joistOak, new Vector3(b.center.x, b.min.y - .16f, b.center.z), new Vector3(b.size.x, .06f, b.size.z));
            foreach (float edge in new[] { -1f, 1f })
                kit.Box(ironPaint, alongZ ? new Vector3(b.center.x + edge * (b.extents.x - .04f), b.min.y - .1f, b.center.z) : new Vector3(b.center.x, b.min.y - .1f, b.center.z + edge * (b.extents.z - .04f)),
                    alongZ ? new Vector3(.08f, .26f, b.size.z) : new Vector3(b.size.x, .26f, .08f));
            // The wall side is the edge furthest from the hall's centre line.
            float wallSign = alongZ ? Mathf.Sign(b.center.x - origin.x) : Mathf.Sign(b.center.z - origin.z);
            float length = alongZ ? b.size.z : b.size.x;
            for (float t = -length * .5f + .6f; t < length * .5f - .4f; t += 2.4f)
            {
                Vector3 wallEdge = alongZ ? new Vector3(b.center.x + wallSign * b.extents.x, 0, b.center.z + t) : new Vector3(b.center.x + t, 0, b.center.z + wallSign * b.extents.z);
                Vector3 inward = alongZ ? new Vector3(-wallSign, 0, 0) : new Vector3(0, 0, -wallSign);
                Vector3 anchor = wallEdge + Vector3.up * (b.min.y - 1.05f), carry = wallEdge + inward * 1.0f + Vector3.up * (b.min.y - .19f);
                kit.OrientedBox(ironPaint, (anchor + carry) * .5f, Quaternion.LookRotation(carry - anchor, Vector3.up), new Vector3(.08f, .12f, (carry - anchor).magnitude));
                kit.Box(ironPaint, wallEdge + Vector3.up * (b.min.y - .6f), alongZ ? new Vector3(.06f, 1.0f, .12f) : new Vector3(.12f, 1.0f, .06f));
                kit.Box(brass, wallEdge - inward * .02f + Vector3.up * (b.min.y - 1.05f), alongZ ? new Vector3(.03f, .2f, .2f) : new Vector3(.2f, .2f, .03f));
                brackets++;
            }
        }
        // Vault: one continuous framed clerestory along the crown, so the roof reads as glazed bays between
        // riveted arched ribs instead of loose beams against a void. It stays above the flywheel aperture.
        var vaultKit = new MillMeshKit();
        int bays = Clerestory(vaultKit, renderers, ironPaint, brass);
        vaultKit.Emit(Node(city.transform, "Finished shared vault"), "Mill vault", Folder, castShadows: false);
        RebuildVaultBays(city, ironPaint, brass);
        // Canal: sandstone coping on both quays, and readable water 0.9 m below the street.
        float canal = 1.93f;
        foreach (float side in new[] { -1f, 1f })
            kit.OrientedBox(coping, P(side * (canal - .02f), 11.25f, -.03f), along, new Vector3(.38f, .16f, 34.9f));
        kit.Emit(Node(city.transform, "Interior finish"), "Interior finish", Folder, castShadows: false);
        var waterMaterial = renderers.Select(r => r.sharedMaterial).FirstOrDefault(m => m != null && (m.name == "Canal water" || m.name == "Canal-Water"));
        if (waterMaterial == null)
            throw new BuildFailedException("Polish the canal before finishing the interior.");
        var water = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(water.GetComponent<Collider>());
        water.name = "Canal water surface";
        water.transform.SetParent(city.transform, true);
        water.transform.SetPositionAndRotation(P(0, 11.25f, -.9f), along);
        water.transform.localScale = new Vector3(canal * 2 - .1f, .02f, 34.9f);
        water.GetComponent<MeshRenderer>().sharedMaterial = waterMaterial;
        water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        // Every quay light pool gets a visible source: a lantern hung on a chain from the gallery level.
        int lanterns = 0;
        foreach (var lamp in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                     .Where(light => light.name.StartsWith("Quay lamp", StringComparison.Ordinal)))
        {
            Vector3 at = lamp.transform.position;
            var hang = Node(city.transform, "Hanging quay lantern");
            Shape(hang, PrimitiveType.Cylinder, at + Vector3.up * 1.9f, new Vector3(.025f, 1.6f, .025f), ironPaint);
            Shape(hang, PrimitiveType.Cube, at + Vector3.up * .2f, new Vector3(.26f, .04f, .26f), ironPaint);
            Shape(hang, PrimitiveType.Cube, at, new Vector3(.2f, .3f, .2f), lanternGlow);
            Shape(hang, PrimitiveType.Cube, at - Vector3.up * .17f, new Vector3(.24f, .04f, .24f), ironPaint);
            lamp.transform.position = at - Vector3.up * .05f;
            lanterns++;
        }
        int clock = ClockRoom(city, find, renderers, deckOak, brass, ironPaint);
        string hero = HeroSupport(city, decks, find("SQ_Probe_Stone1East").position);
        Debug.Log($"STARQUEST INTERIOR FINISH: clerestory {bays} glazed bays; {slabs.Length} balcony runs given soffits and braces ({boards.Length} soffit boards on underside faces, {undersides.Length} gallery runs braced); clock room {clock} trim and detail pieces; hero support {hero}; {surfaces} surfaces re-tiled with dressed materials, {decks.Length} gallery decks with joists, fascias and {brackets} brackets, canal coping and water surface, {lanterns} hanging lanterns.");
    }

    // Large downward-facing faces overhead are balcony and landing undersides. Cluster them by height, side of the
    // hall and run along it, so each gallery run gets one soffit rectangle.
    private static (Bounds[] boards, Bounds[] runs) Undersides(MeshRenderer[] renderers, float low, float high, Vector3 origin)
    {
        var faces = new List<Bounds>();
        foreach (var renderer in renderers)
        {
            var b = renderer.bounds;
            if (b.max.y < low || b.min.y > high)
                continue;
            var mesh = renderer.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null)
                continue;
            var matrix = renderer.localToWorldMatrix;
            var vertices = mesh.vertices.Select(v => matrix.MultiplyPoint3x4(v)).ToArray();
            var triangles = mesh.triangles;
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                Vector3 a = vertices[triangles[t]], c = vertices[triangles[t + 1]], d = vertices[triangles[t + 2]];
                Vector3 n = Vector3.Cross(c - a, d - a);
                float area = n.magnitude * .5f;
                // Downward-facing only (what the player sees from below); tops of walkways are not soffits.
                if (area < .25f || n.y > -.95f * n.magnitude)
                    continue;
                float y = (a.y + c.y + d.y) / 3f;
                if (y < low || y > high)
                    continue;
                var face = new Bounds(a, Vector3.zero);
                face.Encapsulate(c); face.Encapsulate(d);
                faces.Add(face);
            }
        }
        // Two triangles of one quad give the same board: keep one per rounded rectangle.
        var boards = faces.GroupBy(f => (Mathf.RoundToInt(f.min.x * 20), Mathf.RoundToInt(f.min.z * 20), Mathf.RoundToInt(f.max.x * 20),
                Mathf.RoundToInt(f.max.z * 20), Mathf.RoundToInt(f.center.y * 20)))
            .Select(g => g.Aggregate((a, n) => { a.Encapsulate(n); return a; })).Where(f => f.size.x > .3f && f.size.z > .3f).ToArray();
        var runs = new List<Bounds>();
        foreach (var group in boards.GroupBy(f => (Mathf.RoundToInt(f.center.y * 4f), Mathf.Sign(f.center.x - origin.x), Mathf.RoundToInt(f.center.x / 2.5f))))
        {
            Bounds? run = null;
            foreach (var face in group.OrderBy(f => f.min.z))
            {
                if (run is Bounds open && face.min.z <= open.max.z + .8f && face.min.x < open.max.x + .5f && face.max.x > open.min.x - .5f)
                {
                    open.Encapsulate(face);
                    run = open;
                    continue;
                }
                if (run is Bounds done) runs.Add(done);
                run = face;
            }
            if (run is Bounds last) runs.Add(last);
        }
        // Only narrow, long runs are galleries that want wall braces.
        return (boards, runs.Where(r => Mathf.Min(r.size.x, r.size.z) > .8f && Mathf.Min(r.size.x, r.size.z) < 3.5f && Mathf.Max(r.size.x, r.size.z) > 3f).ToArray());
    }

    private static int Clerestory(MillMeshKit kit, MeshRenderer[] renderers, Material iron, Material brass)
    {
        var skins = renderers.Where(r => r.transform.parent != null && r.transform.parent.name.Contains("vault skin")).ToArray();
        var ends = renderers.Where(r => r.transform.parent != null && (r.transform.parent.name == "East shell and rear wall" || r.transform.parent.name == "Front service end")
            && r.bounds.size.x > 25f && r.bounds.size.z < 1f).Select(r => r.bounds).ToArray();
        if (skins.Length == 0 || ends.Length < 2)
            throw new BuildFailedException("Could not find the vault skins and end walls for the clerestory.");
        var vault = skins.Select(r => r.bounds).Aggregate((a, n) => { a.Encapsulate(n); return a; });
        float radius = vault.extents.x - .45f;
        var centre = new Vector3(vault.center.x, vault.max.y - vault.extents.x, 0);
        float z0 = ends.Min(e => e.max.z) + .05f, z1 = ends.Max(e => e.min.z) - .05f;
        var glassMap = MillTextures.Make("Clerestory", 64, 64, (u, v) =>
        {
            bool frame = u < .07f || u > .93f || v < .07f || v > .93f || Mathf.Abs(u - .5f) < .025f;
            if (frame) return new Color(.07f, .08f, .1f, 1);
            float sky = .38f + .16f * v + .08f * MillTextures.Noise(u, v, 4, 7);
            return new Color(.5f * sky, .62f * sky, .78f * sky, 1);
        });
        var glassGlow = MillTextures.Make("Clerestory-Glow", 64, 64, (u, v) =>
        {
            bool frame = u < .07f || u > .93f || v < .07f || v > .93f || Mathf.Abs(u - .5f) < .025f;
            float g = frame ? 0 : .7f + .3f * v;
            return new Color(g, g, g, 1);
        });
        var glass = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/Finish - clerestory.mat");
        if (glass == null)
        {
            glass = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Finish - clerestory" };
            AssetDatabase.CreateAsset(glass, $"{Folder}/Finish - clerestory.mat");
        }
        glass.SetColor("_BaseColor", Color.white);
        glass.SetTexture("_BaseMap", glassMap);
        glass.SetFloat("_Smoothness", .9f);
        glass.SetFloat("_Metallic", .1f);
        glass.SetColor("_EmissionColor", new Color(.24f, .3f, .4f));
        glass.SetTexture("_EmissionMap", glassGlow);
        glass.EnableKeyword("_EMISSION");
        glass.SetFloat("_Cull", (float)CullMode.Off);
        EditorUtility.SetDirty(glass);
        var (steelMap, steelNormal) = MillTextures.QuayStone("Quay dressed granite");
        var panelling = Surface("Vault - patinated blue iron", new Color(.40f,.53f,.54f), .65f, .43f, steelMap, steelNormal, .32f);
        panelling.SetFloat("_Cull", (float)CullMode.Off);
        EditorUtility.SetDirty(panelling);
        const float from = 0f, to = 180f;
        const int arcs = 20;
        float bay = 2.6f;
        int bays = Mathf.Max(1, Mathf.RoundToInt((z1 - z0) / bay));
        bay = (z1 - z0) / bays;
        Vector3 Arc(float degrees, float z) => new(centre.x + Mathf.Cos(degrees * Mathf.Deg2Rad) * radius, centre.y + Mathf.Sin(degrees * Mathf.Deg2Rad) * radius, z);
        int panes = 0;
        for (int i = 0; i < arcs; i++)
        {
            float a0 = Mathf.Lerp(from, to, i / (float)arcs), a1 = Mathf.Lerp(from, to, (i + 1f) / arcs);
            for (int j = 0; j < bays; j++)
            {
                float za = z0 + j * bay, zb = za + bay;
                bool glazed = i >= 4 && i < arcs - 4;
                kit.QuadUV(glazed ? glass : panelling, Arc(a0, za), Arc(a1, za), Arc(a1, zb), Arc(a0, zb));
                if (glazed) panes++;
            }
            // Longitudinal glazing bars every second course.
            if (i % 2 == 0)
            {
                Vector3 bar = Arc(a0, (z0 + z1) * .5f);
                kit.OrientedBox(iron, bar, Quaternion.LookRotation(Vector3.forward, (centre - new Vector3(bar.x, bar.y, centre.z)).normalized), new Vector3(.1f, .14f, z1 - z0));
            }
        }
        // Riveted arched ribs every second bay and at both end walls, with brass bosses where they meet the crown.
        for (int j = 0; j <= bays; j++)
        {
            float z = j == bays ? z1 : z0 + j * bay;
            for (int i = 0; i < arcs; i++)
            {
                Vector3 p0 = Arc(Mathf.Lerp(from, to, i / (float)arcs), z), p1 = Arc(Mathf.Lerp(from, to, (i + 1f) / arcs), z);
                Vector3 inward = (centre - new Vector3((p0.x + p1.x) * .5f, (p0.y + p1.y) * .5f, centre.z)).normalized;
                kit.OrientedBox(iron, (p0 + p1) * .5f + inward * .12f, Quaternion.LookRotation(p1 - p0, inward), new Vector3(.22f, .3f, (p1 - p0).magnitude + .02f));
            }
            if (j % 2 == 0)
                kit.Cylinder(brass, Arc(90f, z) + Vector3.down * .5f, .2f, .12f, 10);
        }
        foreach (var skin in skins)
            skin.enabled = false;
        return panes;
    }

    private static void RebuildVaultBays(GameObject city, Material iron, Material brass)
    {
        var source = city.GetComponentsInChildren<Transform>(true).SingleOrDefault(part => part.name == "IronVaultBay");
        if (source == null)
            return;
        var old = source.GetComponentsInChildren<MeshRenderer>(true).Where(renderer => renderer.enabled).ToArray();
        if (old.Length == 0)
            return;
        var bounds = old.Select(renderer => renderer.bounds).Aggregate((all, next) => { all.Encapsulate(next); return all; });
        foreach (var renderer in old)
            renderer.enabled = false;

        var kit = new MillMeshKit();
        float halfSpan = bounds.extents.x - .3f;
        float spring = bounds.min.y + bounds.size.y * .49f;
        float rise = bounds.max.y - spring - .2f;
        float firstBay = bounds.min.z + 3f, lastBay = bounds.max.z - 3f;
        const int segments = 24;
        for (int bay = 0; bay < 3; bay++)
        {
            float z = Mathf.Lerp(firstBay, lastBay, bay * .5f);
            Vector3 Point(int joint)
            {
                float angle = Mathf.PI * joint / segments;
                return new Vector3(bounds.center.x + Mathf.Cos(angle) * halfSpan, spring + Mathf.Sin(angle) * rise, z);
            }
            for (int joint = 0; joint < segments; joint++)
            {
                Vector3 a = Point(joint), b = Point(joint + 1);
                Vector3 middle = (a + b) * .5f;
                Quaternion frame = Quaternion.LookRotation(b - a, Vector3.forward);
                kit.OrientedBox(iron, middle, frame, new Vector3(.32f, .24f, Vector3.Distance(a, b) + .018f));
                if (joint % 4 == 0)
                    kit.OrientedBox(brass, middle - Vector3.forward * .13f, frame, new Vector3(.38f, .034f, .19f));
            }
            foreach (float side in new[] { -1f, 1f })
            {
                float x = bounds.center.x + side * halfSpan;
                kit.Box(iron, new Vector3(x, (spring + bounds.min.y)*.5f, z),
                    new Vector3(.43f, spring - bounds.min.y, .42f));
                kit.Box(brass, new Vector3(x, spring - .09f, z), new Vector3(.55f, .20f, .55f));
                kit.Box(iron, new Vector3(x, bounds.min.y + .22f, z), new Vector3(.64f, .44f, .64f));
            }
        }
        kit.Emit(Node(city.transform, "Enclosed hall arched supports"), "Rebuilt iron vault bays", Folder);
        Debug.Log($"STARQUEST VAULT: replaced {old.Length} scanned renderers with three framed arches.");
    }

    // HungerG's close-up gallery support (optional): one hero bay under the wall gallery nearest the bridge
    // approach, at eye level. The repeated bays keep the light procedural braces.
    private static string HeroSupport(GameObject city, MeshRenderer[] decks, Vector3 near)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/HungerG/Gallery-Support.glb");
        if (asset == null || decks.Length == 0)
            return "not used (asset missing)";
        var deck = decks.OrderBy(d => d.bounds.min.y).ThenBy(d => d.bounds.SqrDistance(near)).First();
        var b = deck.bounds;
        float side = Mathf.Sign(b.center.x);
        float outer = b.center.x + side * b.extents.x;
        var support = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        support.name = "Hero gallery support (HungerG)";
        support.transform.SetParent(city.transform, true);
        support.transform.rotation = Quaternion.LookRotation(new Vector3(-side, 0, 0), Vector3.up);
        var parts = support.GetComponentsInChildren<Renderer>();
        var bounds = parts.Select(r => r.bounds).Aggregate((a, n) => { a.Encapsulate(n); return a; });
        float z = Mathf.Clamp(near.z, b.min.z + bounds.extents.z + .5f, b.max.z - bounds.extents.z - .5f);
        // Top against the deck soffit, back against the wall, centred on the bay nearest the approach.
        Vector3 shift = new(outer - side * .02f - (side > 0 ? bounds.max.x : bounds.min.x), b.min.y - .16f - bounds.max.y, z - bounds.center.z);
        support.transform.position += shift;
        foreach (var r in parts)
            r.shadowCastingMode = ShadowCastingMode.On;
        return $"{parts.Length} parts at {support.transform.position} under {deck.name}";
    }

    // The clock-room threshold: measure the doorway with temporary colliders, case both jambs in oak with a brass
    // edge, lay a threshold strip, give the bench feet a floor mat, and set a few workshop pieces off to the side.
    private static int ClockRoom(GameObject city, Func<string, Transform> find, MeshRenderer[] renderers, Material oak, Material brass, Material iron)
    {
        Vector3 eye = find("SQ_View_Clockroom").position, look = find("SQ_ViewTarget_Clockroom").position;
        Vector3 forward = Vector3.ProjectOnPlane(look - eye, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, forward);
        var temporary = new List<MeshCollider>();
        foreach (var r in renderers.Where(r => r.bounds.SqrDistance(eye) < 16f))
        {
            var collider = r.gameObject.AddComponent<MeshCollider>();
            collider.sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
            temporary.Add(collider);
        }
        Physics.SyncTransforms();
        var root = Node(city.transform, "Clock room finish");
        int pieces = 0;
        int mask = ~(1 << 2);
        try
        {
            Vector3 probe = eye + forward * .7f;
            float floor = Physics.Raycast(probe, Vector3.down, out var down, 3f, mask) ? down.point.y : eye.y - 1.53f;
            foreach (float side in new[] { -1f, 1f })
            {
                if (!Physics.Raycast(new Vector3(probe.x, floor + 1.2f, probe.z), right * side, out var jamb, 1.6f, mask))
                    continue;
                var flat = Vector3.ProjectOnPlane(jamb.normal, Vector3.up).normalized;
                var face = Quaternion.LookRotation(-flat, Vector3.up);
                Vector3 at = new Vector3(jamb.point.x, floor + 1.2f, jamb.point.z) + flat * .02f;
                Shape(root, PrimitiveType.Cube, at, face, new Vector3(.18f, 2.4f, .04f), oak);
                Shape(root, PrimitiveType.Cube, at + flat * .025f + forward * .085f, face, new Vector3(.02f, 2.4f, .02f), brass);
                Shape(root, PrimitiveType.Cube, new Vector3(at.x, floor + .08f, at.z) + flat * .01f, face, new Vector3(.22f, .16f, .05f), iron);
                pieces += 3;
            }
            Shape(root, PrimitiveType.Cube, new Vector3(probe.x, floor + .008f, probe.z), Quaternion.LookRotation(forward), new Vector3(1.1f, .016f, .14f), brass);
            pieces++;
            var bench = renderers.FirstOrDefault(r => r.name.StartsWith("Calibration bench", StringComparison.Ordinal));
            if (bench != null)
            {
                var b = bench.bounds;
                float benchFloor = Physics.Raycast(new Vector3(b.center.x, b.min.y + .05f, b.center.z), Vector3.down, out var under, 3f, mask) ? under.point.y : b.min.y;
                Shape(root, PrimitiveType.Cube, new Vector3(b.center.x, benchFloor + .006f, b.center.z), Quaternion.identity,
                    new Vector3(b.size.x + .25f, .012f, b.size.z + .25f), Surface("Finish - workshop mat", new Color(.12f, .07f, .05f), 0, .2f));
                Vector3 end = new(b.max.x + .25f, benchFloor, b.center.z);
                Shape(root, PrimitiveType.Cylinder, end + Vector3.up * .09f, Quaternion.identity, new Vector3(.12f, .09f, .12f), brass);
                Shape(root, PrimitiveType.Cube, end + new Vector3(0, .13f, .3f), Quaternion.Euler(0, 12, 0), new Vector3(.3f, .26f, .22f), oak);
                Shape(root, PrimitiveType.Cube, end + new Vector3(.02f, .29f, .3f), Quaternion.Euler(0, -8, 0), new Vector3(.22f, .06f, .16f), iron);
                pieces += 4;
            }
        }
        finally
        {
            foreach (var collider in temporary)
                Object.DestroyImmediate(collider);
        }
        return pieces;
    }

    // Straight copper pipes (long, round, metallic copper) get a bolted flange and a wall bracket at each end, so they
    // terminate deliberately where they meet a wall or a machine.
    internal static int FinishVisiblePipes(GameObject city)
    {
        var brass = Surface("Finish - aged brass", new Color(.62f, .42f, .17f), .85f, .6f);
        var root = Node(city.transform, "Pipe flanges");
        int count = 0;
        foreach (var r in city.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!r.enabled)
                continue;
            var m = r.sharedMaterial;
            if (m == null || !m.HasProperty("_BaseColor") || m.GetFloat("_Metallic") < .35f) continue;
            Color c = m.GetColor("_BaseColor");
            if (!(c.r > c.g * 1.6f && c.r > c.b * 2.5f && c.r > .2f)) continue;               // copper-coloured
            var b = r.bounds;
            float[] size = { b.size.x, b.size.y, b.size.z };
            int axis = size[0] >= size[1] && size[0] >= size[2] ? 0 : size[1] >= size[2] ? 1 : 2;
            float length = size[axis];
            float across = Mathf.Max(size[(axis + 1) % 3], size[(axis + 2) % 3]);
            float other = Mathf.Min(size[(axis + 1) % 3], size[(axis + 2) % 3]);
            if (length < 2f || across < .18f || across > 1.2f || other < across * .7f) continue;   // straight and round
            Vector3 dir = axis == 0 ? Vector3.right : axis == 1 ? Vector3.up : Vector3.forward;
            foreach (float end in new[] { -1f, 1f })
            {
                Vector3 at = b.center + dir * end * (length * .5f - .06f);
                var flange = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(flange.GetComponent<Collider>());
                flange.name = "Pipe flange";
                flange.transform.SetParent(root, true);
                flange.transform.SetPositionAndRotation(at, Quaternion.FromToRotation(Vector3.up, dir));
                flange.transform.localScale = new Vector3(across * 1.35f, .05f, across * 1.35f);
                flange.GetComponent<MeshRenderer>().sharedMaterial = brass;
                count++;
            }
        }
        return count;
    }

    internal static void RemoveDetachedPipePieces(GameObject city)
    {
        // The source mesh contains a loose ring and a cropped elbow over the quay. The usable pipe runs are
        // separate meshes. The import names and parent scope distinguish these fragments from actual couplings.
        foreach (var renderer in city.GetComponentsInChildren<MeshRenderer>(true))
            if (renderer.transform.parent == city.transform && (renderer.name == "Mesh_120" || renderer.name == "Mesh_121"))
                renderer.enabled = false;
    }

    // Projects UVs from world position along each vertex normal's dominant axis, so stone and boards tile at a
    // true size on every face instead of stretching one image across a 50 m wall.
    private static void BoxUV(MeshRenderer renderer, float tile)
    {
        var filter = renderer.GetComponent<MeshFilter>();
        var source = filter.sharedMesh;
        if (source == null || source.name.StartsWith("Finish ", StringComparison.Ordinal))
            return;
        var mesh = Object.Instantiate(source);
        mesh.name = "Finish " + source.name + " " + renderer.GetInstanceID();
        var vertices = mesh.vertices;
        var normals = mesh.normals;
        var matrix = renderer.localToWorldMatrix;
        var uvs = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = matrix.MultiplyPoint3x4(vertices[i]);
            Vector3 n = normals.Length == vertices.Length ? matrix.MultiplyVector(normals[i]) : Vector3.up;
            Vector3 a = new(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
            uvs[i] = a.x >= a.y && a.x >= a.z ? new Vector2(p.z, p.y) : a.y >= a.z ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y);
            uvs[i] /= tile;
        }
        mesh.uv = uvs;
        if (normals.Length == vertices.Length)
            mesh.RecalculateTangents();
        filter.sharedMesh = MillMeshKit.SaveMesh(mesh, $"{Folder}/{MillMeshKit.Safe(mesh.name)}.asset");
    }

    private static Material Surface(string name, Color color, float metallic, float smoothness, Texture2D map = null,
        Texture2D normal = null, float bump = 1, Color glow = default, Texture2D glowMap = null)
    {
        string path = $"{Folder}/{name}.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", smoothness);
        material.SetTexture("_BaseMap", map);
        material.SetTexture("_BumpMap", normal);
        material.SetFloat("_BumpScale", bump);
        if (normal != null) material.EnableKeyword("_NORMALMAP"); else material.DisableKeyword("_NORMALMAP");
        material.SetColor("_EmissionColor", glow);
        material.SetTexture("_EmissionMap", glowMap);
        if (glow.maxColorComponent > .01f) material.EnableKeyword("_EMISSION"); else material.DisableKeyword("_EMISSION");
        material.SetFloat("_Cull", (float)CullMode.Off);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Transform Node(Transform parent, string name)
    {
        var node = new GameObject(name).transform;
        node.SetParent(parent, false);
        return node;
    }

    private static void Shape(Transform parent, PrimitiveType kind, Vector3 at, Quaternion rotation, Vector3 size, Material material)
    {
        Shape(parent, kind, at, size, material);
        parent.GetChild(parent.childCount - 1).rotation = rotation;
    }

    private static void Shape(Transform parent, PrimitiveType kind, Vector3 at, Vector3 size, Material material)
    {
        var shape = GameObject.CreatePrimitive(kind);
        Object.DestroyImmediate(shape.GetComponent<Collider>());
        shape.transform.SetParent(parent, true);
        shape.transform.position = at;
        shape.transform.localScale = size;
        shape.GetComponent<MeshRenderer>().sharedMaterial = material;
        shape.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
    }
}
