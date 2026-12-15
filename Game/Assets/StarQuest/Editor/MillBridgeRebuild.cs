using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Package 1 of the interior rebuild (Art/Claude-Interior-Rebuild-Brief.md): the upper transmission bridge as clean,
// deliberately built parts replacing the scaled-down gallery module (whose chunky arch frame broke into stray
// faces at eye height). Measured constraints, in plan metres (Blender coordinates, z up):
//   deck top 6.045, deck x -4.91..4.91, y 19.36..21.33, removable span x -1.10..1.10,
//   existing guards and walk/collision meshes untouched.
// Fixed decks, span deck, span rails, seams, girders, cross beams, rails and two bowstring trusses are separate
// meshes; the span's parts are children of SQ_Vis_RemovableDeck / SQ_Vis_RemovableRails, so the repair state
// still shows or hides them.
internal static class MillBridgeRebuild
{
    private const string Folder = "Assets/StarQuest/GeneratedInterior/StoryModels";
    private const float Level = 6.045f, Y0 = 19.36f, Y1 = 21.33f, Span = 1.10f, End = 4.69f, RailEnd = 4.42f, Truss = 3.4f;
    // End: the old deck cut (the landing and inspection floors start there); RailEnd: rails stop short of the
    // landing junctions; Truss: the bowstrings stay clear of the north opening to the clock room (x >= 3.64).

    public static string Apply(GameObject city, Func<string, Transform> find)
    {
        Vector3 origin = find("SQ_Probe_Stone1Crown").position;
        Vector3 east = Vector3.ProjectOnPlane(find("SQ_Probe_Stone1East").position - origin, Vector3.up).normalized;
        Vector3 north = Vector3.ProjectOnPlane(find("SQ_Probe_Stone2Crown").position - origin, Vector3.up).normalized;
        Vector3 P(float x, float y, float z) => origin + east * x + north * (y - 9.6f) + Vector3.up * (z - 1.035f);
        var parts = city.GetComponentsInChildren<Transform>(true);
        Transform Part(string name) => parts.FirstOrDefault(p => p.name == name);

        // Retire the old visuals (objects stay for state and names; only their renderers switch off).
        int hidden = 0;
        foreach (string name in new[] { "ArchFrame", "East fixed gallery deck", "West fixed gallery deck", "LampHolders" })
            foreach (var r in Part(name) is Transform t ? t.GetComponentsInChildren<MeshRenderer>(true) : new MeshRenderer[0])
            { r.enabled = false; hidden++; }
        // The span visuals were regrouped under the repair controller, outside the city root.
        var spanDeck = find("SQ_Vis_RemovableDeck");
        var spanRails = find("SQ_Vis_RemovableRails");
        if (spanDeck == null || spanRails == null)
            throw new BuildFailedException("The removable span visuals are missing.");
        foreach (var r in spanDeck.GetComponentsInChildren<MeshRenderer>(true).Concat(spanRails.GetComponentsInChildren<MeshRenderer>(true)))
        { r.enabled = false; hidden++; }

        var oak = Lit("Bridge - oak planks", new Color(.95f, .9f, .85f), 0, .32f, "Planks");
        var iron = Lit("Bridge - blue-black iron", new Color(.06f, .085f, .1f), .6f, .48f);
        var brass = Lit("Bridge - brass", new Color(.66f, .45f, .18f), .85f, .58f);
        var rivet = Lit("Bridge - rivet heads", new Color(.1f, .12f, .13f), .7f, .55f);

        Vector3 X = east, Yv = north, Up = Vector3.up;
        Quaternion along = Quaternion.LookRotation(X, Up);   // local z runs along the bridge (plan x)
        var root = new GameObject("Transmission bridge (rebuilt)").transform;
        root.SetParent(city.transform, true);

        MillMeshKit Kit() => new();
        // Geometry is built in world space: emit at the identity, then attach keeping world placement (the span and
        // guard nodes carry the source file's own rotation and scale).
        void Emit(MillMeshKit kit, Transform parent, string label)
        {
            var holder = new GameObject(label).transform;
            kit.Emit(holder, label, Folder);
            holder.SetParent(parent, true);
        }

        // Oriented box in plan coordinates: centre (x,y,z), size along plan x, y, z.
        void Box(MillMeshKit kit, Material m, float x, float y, float z, float sx, float sy, float sz)
            => kit.OrientedBox(m, P(x, y, z), along, new Vector3(sy, sz, sx));
        void Beam(MillMeshKit kit, Material m, Vector3 a, Vector3 b, float w, float h)
            => kit.OrientedBox(m, (a + b) * .5f, Quaternion.LookRotation(b - a, Vector3.Cross(b - a, Yv).normalized), new Vector3(w, h, (b - a).magnitude));

        void Deck(MillMeshKit kit, float x0, float x1)
        {
            // Planks run across the bridge with 8 mm seams; edge boards and a steel nosing plate at each end.
            for (float x = x0 + .015f; x < x1 - .02f; x += .2f)
            {
                float w = Mathf.Min(.19f, x1 - .015f - x);
                Box(kit, oak, x + w * .5f, (Y0 + Y1) * .5f, Level - .03f, w - .008f, Y1 - Y0 - .02f, .06f);
            }
            foreach (float y in new[] { Y0 + .05f, Y1 - .05f })
                Box(kit, oak, (x0 + x1) * .5f, y, Level - .02f, x1 - x0, .1f, .07f);
        }

        void Girders(MillMeshKit kit, float x0, float x1)
        {
            foreach (float y in new[] { Y0 + .12f, Y1 - .12f })
            {
                Box(kit, iron, (x0 + x1) * .5f, y, Level - .26f, x1 - x0, .16f, .4f);           // web
                Box(kit, iron, (x0 + x1) * .5f, y, Level - .075f, x1 - x0, .24f, .03f);         // top flange
                Box(kit, iron, (x0 + x1) * .5f, y, Level - .445f, x1 - x0, .24f, .03f);         // bottom flange
                for (float x = x0 + .1f; x < x1 - .05f; x += .2f)                             // rivet rows
                    foreach (float z in new[] { Level - .1f, Level - .42f })
                        Box(kit, rivet, x, y + (y < 20 ? -.085f : .085f), z, .025f, .02f, .025f);
            }
            for (float x = x0 + .2f; x < x1 - .1f; x += 1.1f)                                   // cross beams
                Box(kit, iron, x, (Y0 + Y1) * .5f, Level - .2f, .12f, Y1 - Y0 - .3f, .22f);
        }

        void Rails(MillMeshKit kit, float x0, float x1)
        {
            foreach (float y in new[] { 19.30f, 21.41f })
            {
                var section = new Vector2[] { new(-.038f,.90f), new(-.038f,.947f), new(-.023f,.963f),
                    new(.023f,.963f), new(.038f,.947f), new(.038f,.90f) };
                for (int edge = 0; edge < section.Length; edge++)
                {
                    var a = section[edge];
                    var b = section[(edge+1)%section.Length];
                    Vector3 outward = north * (a.x + b.x) + Vector3.up * (a.y + b.y - 1.868f);
                    kit.Polygon(brass, outward, P(x0,y+a.x,Level+a.y), P(x1,y+a.x,Level+a.y),
                        P(x1,y+b.x,Level+b.y), P(x0,y+b.x,Level+b.y));
                }
                foreach (var (x, outward) in new[] { (x0, -east), (x1, east) })
                    kit.Polygon(brass, outward, section.Select(p => P(x,y+p.x,Level+p.y)).ToArray());
                Box(kit, iron, (x0 + x1) * .5f, y, Level + .5f, x1 - x0, .03f, .03f);         // mid rail
                int posts = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 1.05f));
                for (int i = 0; i <= posts; i++)
                {
                    float x = Mathf.Lerp(x0 + .04f, x1 - .04f, i / (float)posts);
                    Box(kit, iron, x, y, Level + .46f, .06f, .06f, .92f);
                    Box(kit, iron, x, y, Level + .02f, .14f, .14f, .04f);                     // base plate
                    Box(kit, brass, x, y, Level + .985f, .09f, .09f, .03f);                   // post cap
                    foreach (float offset in new[] { -.045f, .045f })
                        kit.Cylinder(rivet, P(x + offset, y, Level + .039f), .017f, .015f, 6);
                }
            }
        }

        // Fixed decks (west and east of the gap).
        var fixedDecks = Kit();
        foreach (var (x0, x1) in new[] { (-End, -Span), (Span, End) })
        {
            Deck(fixedDecks, x0, x1);
            Girders(fixedDecks, x0, x1);
            Rails(fixedDecks, x0 < 0 ? -RailEnd : Span + .02f, x0 < 0 ? -Span - .02f : RailEnd);
            // Seam: an iron end plate where the span seats.
            float seam = x0 < 0 ? x1 : x0;
            Box(fixedDecks, iron, seam + (x0 < 0 ? -.02f : .02f), (Y0 + Y1) * .5f, Level - .2f, .04f, Y1 - Y0, .46f);
            Box(fixedDecks, brass, seam + (x0 < 0 ? -.035f : .035f), (Y0 + Y1) * .5f, Level - .005f, .03f, Y1 - Y0 - .1f, .01f);
        }
        Emit(fixedDecks, root, "Bridge fixed decks");

        // Bowstring trusses outside each rail: a riveted top chord over the whole bridge with verticals and diagonals.
        var trusses = Kit();
        foreach (float y in new[] { Y0 - .1f, Y1 + .1f })
        {
            int n = 18;
            Vector3 Chord(float t) => P(Mathf.Lerp(-Truss, Truss, t), y, Level - .05f + Mathf.Sin(t * Mathf.PI) * 2.0f);
            for (int i = 0; i < n; i++)
            {
                Vector3 a = Chord(i / (float)n), b = Chord((i + 1f) / n);
                Beam(trusses, iron, a, b, .14f, .16f);
                Vector3 foot = P(Mathf.Lerp(-Truss, Truss, i / (float)n), y, Level - .05f);
                if (i > 0) Beam(trusses, iron, foot, a, .06f, .06f);                            // vertical
                Vector3 nextFoot = P(Mathf.Lerp(-Truss, Truss, (i + 1f) / n), y, Level - .05f);
                if (i > 0 && i < n - 1) Beam(trusses, iron, i < n / 2 ? a : b, i < n / 2 ? nextFoot : foot, .04f, .04f);  // diagonal
            }
            Beam(trusses, iron, P(-Truss, y, Level - .05f), P(Truss, y, Level - .05f), .16f, .12f); // bottom chord
            foreach (float x in new[] { -Truss, Truss })
                Box(trusses, brass, x, y, Level + .02f, .26f, .26f, .1f);                     // bearing shoes
        }
        Emit(trusses, root, "Bridge trusses");

        // Every route rail (the old combined rail mesh had wooden duplicates of these lines): the same runs as the
        // original layout, rebuilt in one consistent iron-and-brass style, each run along plan x or plan y.
        var oldRails = Part("Continuous handrails and steel fixing plates");
        foreach (var r in oldRails != null ? oldRails.GetComponentsInChildren<MeshRenderer>(true) : new MeshRenderer[0])
        { r.enabled = false; hidden++; }
        var routeRails = Kit();
        void Run(float x0, float y0, float x1, float y1)
        {
            float length = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            bool alongX = Mathf.Abs(x1 - x0) > Mathf.Abs(y1 - y0);
            float cx = (x0 + x1) * .5f, cy = (y0 + y1) * .5f;
            Box(routeRails, brass, cx, cy, Level + .94f, alongX ? length : .07f, alongX ? .07f : length, .06f);
            Box(routeRails, iron, cx, cy, Level + .5f, alongX ? length : .03f, alongX ? .03f : length, .03f);
            int posts = Mathf.Max(1, Mathf.CeilToInt(length / 1.05f));
            for (int i = 0; i <= posts; i++)
            {
                float t = i / (float)posts, x = Mathf.Lerp(x0, x1, t), y = Mathf.Lerp(y0, y1, t);
                Box(routeRails, iron, x, y, Level + .46f, .06f, .06f, .92f);
                Box(routeRails, iron, x, y, Level + .02f, .14f, .14f, .04f);
                Box(routeRails, brass, x, y, Level + .985f, .09f, .09f, .03f);
            }
        }
        Run(4.41f, 19.34f, 5.78f, 19.34f);
        Run(5.78f, 19.34f, 5.78f, 22.92f);
        Run(3.71f, 21.38f, 3.71f, 24.56f);
        Run(-6.40f, 19.34f, -6.40f, 21.35f);
        Run(-5.00f, 19.34f, -4.42f, 19.34f);
        Run(-6.40f, 21.35f, -4.42f, 21.35f);
        Emit(routeRails, root, "Route rails");

        // The two repair-state barriers: neat iron gates with a brass "closed" plate, children of the guard visuals.
        foreach (var (name, x) in new[] { ("SQ_Vis_GuardWest", -1.15f), ("SQ_Vis_GuardEast", 1.15f) })
        {
            var guard = find(name);
            foreach (var r in guard.GetComponentsInChildren<MeshRenderer>(true)) { r.enabled = false; hidden++; }
            var gate = Kit();
            Box(gate, iron, x, (Y0 + Y1) * .5f, Level + .9f, .06f, Y1 - Y0 - .1f, .06f);
            Box(gate, iron, x, (Y0 + Y1) * .5f, Level + .12f, .06f, Y1 - Y0 - .1f, .05f);
            for (float y = Y0 + .12f; y < Y1 - .08f; y += .14f)
                Box(gate, iron, x, y, Level + .51f, .03f, .03f, .78f);
            foreach (float y in new[] { Y0 + .04f, Y1 - .04f })
                Box(gate, iron, x, y, Level + .52f, .08f, .08f, 1.04f);
            Box(gate, brass, x, (Y0 + Y1) * .5f, Level + .62f, .05f, .5f, .2f);
            Emit(gate, guard, "Repair barrier");
        }

        // The removable span: its own deck, girders and rails, parented to the state-controlled objects.
        var span = Kit();
        Deck(span, -Span + .01f, Span - .01f);
        Girders(span, -Span + .01f, Span - .01f);
        Emit(span, spanDeck, "Bridge span deck");
        var spanRailKit = Kit();
        Rails(spanRailKit, -Span + .03f, Span - .03f);
        Emit(spanRailKit, spanRails, "Bridge span rails");

        int meshes = root.GetComponentsInChildren<MeshRenderer>().Length + spanDeck.GetComponentsInChildren<MeshRenderer>().Count(r => r.enabled)
            + spanRails.GetComponentsInChildren<MeshRenderer>().Count(r => r.enabled);
        return $"{hidden} old bridge renderers retired, {meshes} rebuilt bridge meshes";
    }

    private static Material Lit(string name, Color color, float metallic, float smoothness, string map = null)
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
        if (map == "Planks")
        {
            // The planks already have physical seams. This map adds only the grain and small surface wear.
            var (albedo, normal) = MillTextures.MakeWithRelief("Bridge oak grain", 512, (u, v) =>
            {
                float grain = MillTextures.Noise(u * 3f, v * .19f, 54, 62);
                float wear = MillTextures.Fbm(u, v, 79);
                float pores = MillTextures.Noise(u, v, 176, 91);
                var color = Color.Lerp(new Color(.27f,.145f,.078f), new Color(.58f,.37f,.21f), grain*.7f+wear*.3f);
                return (color, .24f*grain+.038f*pores);
            }, 1.1f);
            material.SetTexture("_BaseMap", albedo);
            material.SetTexture("_BumpMap", normal);
            material.EnableKeyword("_NORMALMAP");
        }
        EditorUtility.SetDirty(material);
        return material;
    }
}
