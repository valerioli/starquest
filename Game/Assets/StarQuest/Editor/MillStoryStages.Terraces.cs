using System.Collections.Generic;
using StarQuest;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

internal static partial class MillStoryStages
{
    // Owner-approved exterior target (01-Exterior-British-Boroughs): 66 two- and three-storey brick terraced houses in
    // short contiguous rows, slate roofs on a common ridge, chimney stacks with pots on every party wall, sandstone
    // lintels, sills and string courses, recessed panelled doors with fanlights, area railings, rainwater goods and gas
    // lamps. Rows stand on both flanks of the mill, leaving the shell, side opening and front forecourt clear.
    private const int TerraceHouses = 66;

    private static Material TexMaterial(string name, Color tint, float metallic, float smoothness, Texture2D baseMap,
        Texture2D normalMap = null, float normalStrength = 1, Color glow = default, Texture2D emissionMap = null)
    {
        var surface = Material(name, tint, metallic, smoothness, glow);
        surface.SetTexture("_BaseMap", baseMap);
        surface.SetTexture("_BumpMap", normalMap);
        surface.SetFloat("_BumpScale", normalStrength);
        if (normalMap != null) surface.EnableKeyword("_NORMALMAP"); else surface.DisableKeyword("_NORMALMAP");
        surface.SetTexture("_EmissionMap", emissionMap);
        if (glow.maxColorComponent <= .01f) surface.DisableKeyword("_EMISSION");
        EditorUtility.SetDirty(surface);
        return surface;
    }

    internal sealed class TerraceLook
    {
        public Material[] Walls, Doors, LitWindows;
        public Material DarkWindow, Slate, Dressing, Ridge, Pot, Iron, Lead, Setts, Kerb, Flag, Lantern, LampPost;
    }

    private static TerraceLook TerraceMaterials()
    {
        var (brickA, brickAN) = MillTextures.Brick("Brick-SootRed", new Color(.5f, .22f, .14f), 3);
        var (brickB, brickBN) = MillTextures.Brick("Brick-Blackened", new Color(.38f, .17f, .12f), 8);
        var (slate, slateN) = MillTextures.Slate("Slate", 5);
        var (setts, settsN) = MillTextures.Setts("Setts", 9);
        var (flag, flagN) = MillTextures.Flagstone("Flagstone", 13);
        var (sandstone, sandstoneRelief) = MillTextures.QuayStone("Quay dressed granite");
        var glowMask = MillTextures.SashGlow("Sash-Glow");
        var look = new TerraceLook
        {
            Walls = new[]
            {
                TexMaterial("Terrace brick - soot red", Color.white, 0, .16f, brickA, brickAN, 1.1f),
                TexMaterial("Terrace brick - blackened", Color.white, 0, .14f, brickB, brickBN, 1.1f),
            },
            Slate = TexMaterial("Terrace slate", Color.white, .05f, .42f, slate, slateN, 1.3f),
            Dressing = TexMaterial("Terrace sandstone dressings", new Color(1.14f, 1.06f, .91f), 0, .24f, sandstone, sandstoneRelief, .65f),
            Ridge = Material("Terrace ridge tiles", new Color(.36f, .15f, .09f), 0, .3f),
            Pot = Material("Chimney pot terracotta", new Color(.56f, .25f, .13f), 0, .28f),
            Iron = Material("Terrace railing iron", new Color(.028f, .032f, .036f), .55f, .38f),
            Lead = Material("Lead flashing", new Color(.2f, .22f, .24f), .4f, .35f),
            Setts = TexMaterial("Borough granite setts", Color.white, 0, .38f, setts, settsN, 1.2f),
            Kerb = TexMaterial("Borough kerbstone", new Color(.85f, .82f, .78f), 0, .25f, sandstone, sandstoneRelief, .65f),
            Flag = TexMaterial("Borough flagstones", Color.white, 0, .3f, flag, flagN, .8f),
            LampPost = Material("Gas lamp post", new Color(.02f, .025f, .028f), .6f, .45f),
            Lantern = Material("Gas lamp glow", new Color(1f, .8f, .5f), 0, .4f, new Color(4.2f, 2.5f, 1f)),
            Doors = new[]
            {
                Material("Door - oxblood", new Color(.32f, .05f, .04f), 0, .55f),
                Material("Door - bottle green", new Color(.05f, .17f, .1f), 0, .55f),
                Material("Door - navy", new Color(.05f, .08f, .18f), 0, .55f),
                Material("Door - black", new Color(.03f, .03f, .03f), 0, .6f),
            },
            DarkWindow = TexMaterial("Terrace window - dark", Color.white, .1f, .86f, MillTextures.Sash("Sash-Dark", false, 2)),
        };
        // Three lit groups: the runtime wakes them one by one as the mill comes back to life.
        var litSash = MillTextures.Sash("Sash-Lit", true, 1);
        look.LitWindows = new Material[3];
        for (int i = 0; i < 3; i++)
            look.LitWindows[i] = TexMaterial($"Terrace window - lit {(char)('A' + i)}", Color.white, 0, .7f, litSash,
                null, 1, new Color(3.6f, 2.1f, .85f), glowMask);
        return look;
    }

    private static void BuildTerraces(Transform cityBase, int sourceHomes)
    {
        if (sourceHomes != TerraceHouses)
            throw new BuildFailedException($"The tabletop boroughs require {TerraceHouses} houses, got {sourceHomes}.");
        var look = TerraceMaterials();
        var kit = new MillMeshKit();
        foreach (var wall in look.Walls) kit.Tile(wall, .17f);
        kit.Tile(look.Slate, .2f);
        kit.Tile(look.Setts, .16f);
        kit.Tile(look.Flag, .34f);
        kit.Tile(look.Dressing, .3f);
        kit.Tile(look.Kerb, .3f);

        // The borough plan (tray metres; x across the mill, z along it, the mill front and forecourt at +z):
        //  * East mill street is the MAIN APPROACH: a wider carriageway lined by long continuous frontage, opening onto
        //    a small square (fountain, lamps, benches, a tree) half-way along, and ending at a market corner by the
        //    forecourt where the lamp stands.
        //  * Corner shops with fascias and awnings face the square and the market.
        //  * The east terrace street is quieter; the west side has a narrow side lane between the backs.
        //  * Terrace lengths, house widths, setbacks and storey counts change from block to block.
        var plan = new[]
        {
            // side, row X, face, terraces: (start z, end z, houses, storeys, setback, shop at start, shop at end)
            (1f, 3.62f, -1f, new[] { (-4.62f, -1.25f, 5, 3, 0f, false, true), (-.25f, 1.28f, 3, 2, .05f, true, false), (1.58f, 2.9f, 3, 3, 0f, false, true) }),
            (1f, 5.08f, 1f, new[] { (-4.62f, -1.25f, 4, 2, .04f, false, true), (-.25f, 2.9f, 7, 3, 0f, true, false) }),
            (1f, 6.62f, -1f, new[] { (-4.62f, -2.0f, 4, 3, .08f, false, false), (-1.6f, .9f, 4, 2, 0f, false, false), (1.3f, 2.9f, 3, 2, .04f, false, false) }),
            (-1f, 3.62f, 1f, new[] { (-4.62f, -1.9f, 4, 2, 0f, false, false), (-1.5f, .2f, 3, 3, .06f, false, true), (.55f, 2.9f, 4, 2, 0f, false, false) }),
            (-1f, 5.08f, -1f, new[] { (-4.62f, -2.6f, 3, 3, 0f, false, false), (-2.28f, .6f, 5, 2, .05f, false, false), (1.1f, 2.9f, 3, 3, 0f, false, false) }),
            (-1f, 6.62f, 1f, new[] { (-4.62f, -1.8f, 4, 2, .03f, false, false), (-1.38f, 1.2f, 4, 3, 0f, false, false), (1.5f, 2.9f, 3, 2, .07f, false, false) }),
        };
        const float depth = .62f, deck = .045f;
        var random = new System.Random(1861);
        int houses = 0, lamps = 0, shops = 0;
        var lampPoints = new List<Vector3>();
        var fascias = new[] { look.Doors[1], look.Doors[0], look.Doors[2] };
        foreach (var (side, rowX, face, terraces) in plan)
        {
            for (int t = 0; t < terraces.Length; t++)
            {
                var (z0, z1, count, floors, setback, shopStart, shopEnd) = terraces[t];
                float front = side * rowX + face * (.22f - setback);
                bool bays = random.NextDouble() < .35;
                var wall = look.Walls[random.Next(look.Walls.Length)];
                // House widths vary by up to ±12% inside a terrace while the terrace keeps its length.
                var widths = new float[count];
                float total = 0;
                for (int h = 0; h < count; h++) total += widths[h] = 1f + ((float)random.NextDouble() - .5f) * .24f;
                float z = z0;
                for (int h = 0; h < count; h++, houses++)
                {
                    float width = (z1 - z0) * widths[h] / total;
                    bool shop = h == 0 && shopStart || h == count - 1 && shopEnd;
                    // Corner shops and the odd house rise a storey above their neighbours, breaking the roofline.
                    int storeysHere = shop ? Mathf.Min(floors + 1, 4) : floors;
                    bool raised = storeysHere != floors;
                    House(kit, look, random, front, face, depth, deck, z, width, storeysHere, wall, bays && !shop,
                        h == 0, h == count - 1, h % 2 == 1, shop ? fascias[shops++ % fascias.Length] : null,
                        raised && h > 0, raised && h < count - 1);
                    z += width;
                }
                Railings(kit, look, front + face * .03f, deck, z0, z1);
                // Pavement in front of the terrace (reaching the kerb), and a gas lamp at alternate terrace ends.
                float pavement = .2f + setback;
                kit.Box(look.Flag, new Vector3(front + face * pavement * .5f, deck - .004f, (z0 + z1) * .5f), new Vector3(pavement, .012f, z1 - z0));
                if ((t + (int)(rowX * 10)) % 2 == 0 || t == terraces.Length - 1)
                {
                    Vector3 lampAt = new(front + face * (pavement - .03f), deck, z1 + .12f);
                    GasLamp(kit, look, lampAt);
                    lampPoints.Add(lampAt);
                    lamps++;
                }
                // Cross lane to the next terrace.
                if (t < terraces.Length - 1)
                {
                    float gap = terraces[t + 1].Item1 - z1;
                    kit.Box(look.Setts, new Vector3(side * rowX, deck - .006f, z1 + gap * .5f), new Vector3(1.1f, .012f, gap));
                }
            }
        }
        // Streets: (x, width) per side. The east mill street is the main approach.
        foreach (var (x, width, edges) in new[]
        {
            (2.975f, .45f, true), (-2.975f, .45f, true), (5.85f, .7f, true), (-5.85f, .5f, true), (4.35f, .3f, false), (-4.35f, .26f, false),
        })
        {
            kit.Box(look.Setts, new Vector3(x, deck - .006f, -.82f), new Vector3(width, .012f, 7.9f));
            if (!edges) continue;
            foreach (float edge in new[] { -.5f, .5f })
                kit.Box(look.Kerb, new Vector3(x + edge * width, deck, -.82f), new Vector3(.024f, .018f, 7.9f));
            for (float gz = -4.3f; gz < 2.8f; gz += 1.1f)
                kit.Box(look.Iron, new Vector3(x + .5f * width - .03f, deck + .001f, gz), new Vector3(.035f, .004f, .06f));
        }
        // Mill-side pavements.
        foreach (float x in new[] { 2.65f, -2.65f })
            kit.Box(look.Flag, new Vector3(x, deck - .004f, -.82f), new Vector3(.2f, .012f, 7.9f));

        kitRoot = cityBase;
        Square(kit, look, new Vector3(4.42f, deck, -.75f), lampPoints);
        Market(kit, look, new Vector3(5.4f, deck, 3.45f), random);
        // Forecourt lamps flanking the mill front.
        foreach (float side in new[] { -1f, 1f })
            for (int k = 0; k < 3; k++)
            {
                Vector3 lampAt = new(side * (2.25f + k * 1.6f), deck, 3.15f);
                if (side > 0 && k == 2) continue;     // the market corner takes this spot
                GasLamp(kit, look, lampAt);
                lampPoints.Add(lampAt);
                lamps++;
            }
        if (houses != TerraceHouses)
            throw new BuildFailedException($"Terraces placed {houses} of {TerraceHouses} houses.");

        var root = Node("British boroughs", cityBase, Vector3.zero);
        int vertices = kit.Emit(root, "Borough terraces", Models);
        // A warm pool of light under a selection of lamps (forward rendering lights a few per object).
        for (int i = 0; i < lampPoints.Count; i += 3)
        {
            var light = new GameObject("Gas lamp light", typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = lampPoints[i] + Vector3.up * .36f;
            light.type = LightType.Point;
            light.color = new Color(1f, .7f, .4f);
            light.range = 1.6f;
            light.intensity = 1.6f;
            light.shadows = LightShadows.None;
        }
        Debug.Log($"STARQUEST BOROUGHS: {houses} terraced houses ({shops} corner shops), a square, a market corner, {lamps} gas lamps, {vertices} vertices.");
    }

    // The junction square on the main approach: setts, a drinking fountain, four lamps, benches and a plane tree.
    private static Transform kitRoot;

    private static void Square(MillMeshKit kit, TerraceLook look, Vector3 at, List<Vector3> lamps)
    {
        kit.Box(look.Setts, at + new Vector3(0, -.004f, 0), new Vector3(2.3f, .012f, 1.0f));
        kit.Cylinder(look.Dressing, at, .14f, .05f, 12);
        kit.Cylinder(look.Dressing, at + Vector3.up * .05f, .05f, .12f, 8, .035f);
        kit.Cylinder(look.Iron, at + Vector3.up * .17f, .06f, .02f, 8);
        foreach (var corner in new[] { new Vector3(-.85f, 0, -.38f), new Vector3(.85f, 0, -.38f), new Vector3(-.85f, 0, .38f), new Vector3(.85f, 0, .38f) })
        {
            GasLamp(kit, look, at + corner);
            lamps.Add(at + corner);
        }
        foreach (float z in new[] { -.3f, .3f })
        {
            kit.Box(look.LampPost, at + new Vector3(.45f, .025f, z), new Vector3(.16f, .012f, .04f));
            kit.Box(look.LampPost, at + new Vector3(.45f, .045f, z + .018f * Mathf.Sign(z)), new Vector3(.16f, .03f, .006f));
        }
        var trunk = at + new Vector3(-.45f, 0, 0);
        kit.Cylinder(look.Ridge, trunk, .025f, .32f, 6, .018f);
        // Canopy: a cluster of overlapping crowns.
        var crowns = Node("Plane tree", kitRoot, Vector3.zero);
        foreach (var (offset, size) in new[] { (new Vector3(0, .36f, 0), .26f), (new Vector3(.08f, .31f, .05f), .2f),
                     (new Vector3(-.08f, .32f, -.04f), .21f), (new Vector3(.02f, .44f, -.06f), .18f), (new Vector3(-.04f, .29f, .09f), .17f) })
            Orb(crowns, "Leaf crown", trunk + offset, new Vector3(size, size * .85f, size), Leaves());
    }

    private static Material Leaves() => Material("Plane tree leaves", new Color(.16f, .26f, .11f), 0, .3f);

    // The market corner by the forecourt: three stalls under striped awnings with crates and produce.
    private static void Market(MillMeshKit kit, TerraceLook look, Vector3 at, System.Random random)
    {
        var canvasA = Material("Awning canvas - red", new Color(.55f, .09f, .07f), 0, .35f);
        var canvasB = Material("Awning canvas - cream", new Color(.78f, .7f, .55f), 0, .35f);
        var timber = Material("Stall timber", new Color(.3f, .17f, .08f), 0, .3f);
        Color[] produce = { new(.75f, .32f, .08f), new(.3f, .5f, .12f), new(.62f, .1f, .1f), new(.8f, .65f, .2f) };
        for (int s = 0; s < 3; s++)
        {
            var stall = at + new Vector3(-.75f + s * .72f, 0, (s % 2) * .08f);
            kit.Box(timber, stall + new Vector3(0, .06f, 0), new Vector3(.4f, .012f, .2f));
            foreach (var leg in new[] { new Vector3(-.18f, 0, -.08f), new Vector3(.18f, 0, -.08f), new Vector3(-.18f, 0, .08f), new Vector3(.18f, 0, .08f) })
                kit.Box(timber, stall + leg + Vector3.up * .06f, new Vector3(.012f, .12f, .012f));
            for (int stripe = 0; stripe < 6; stripe++)
                kit.Polygon(stripe % 2 == 0 ? canvasA : canvasB, Vector3.up,
                    stall + new Vector3(-.22f + stripe * .0733f, .2f, -.14f), stall + new Vector3(-.22f + (stripe + 1) * .0733f, .2f, -.14f),
                    stall + new Vector3(-.22f + (stripe + 1) * .0733f, .16f, .16f), stall + new Vector3(-.22f + stripe * .0733f, .16f, .16f));
            for (int c = 0; c < 6; c++)
            {
                var tone = Material($"Produce {c % produce.Length}", produce[c % produce.Length], 0, .45f);
                kit.Box(tone, stall + new Vector3(-.15f + (c % 3) * .15f, .075f, -.04f + (c / 3) * .08f), new Vector3(.1f, .018f, .06f));
            }
            kit.Box(timber, stall + new Vector3(.24f, .025f, .1f), new Vector3(.06f, .05f, .06f));
        }
    }

    private static void House(MillMeshKit kit, TerraceLook look, System.Random random, float front, float face,
        float depth, float deck, float z0, float width, int floors, Material wall, bool bays, bool first, bool last,
        bool mirrored, Material fascia = null, bool gable0 = false, bool gable1 = false)
    {
        const float plinth = .035f, storey = .25f, pitch = .2f;
        float height = plinth + floors * storey;
        float back = front - face * depth, mid = (front + back) * .5f, zc = z0 + width * .5f, z1 = z0 + width;
        var outward = new Vector3(face, 0, 0);
        float eaves = deck + height, ridge = eaves + pitch;

        // Walls, plinth and a string course at each floor.
        kit.Box(look.Dressing, new Vector3(mid, deck + plinth * .5f, zc), new Vector3(depth + .008f, plinth, width));
        kit.Box(wall, new Vector3(mid, deck + plinth + floors * storey * .5f, zc), new Vector3(depth, floors * storey, width));
        for (int s = 1; s < floors; s++)
            kit.Box(look.Dressing, new Vector3(front + face * .004f, deck + plinth + s * storey, zc), new Vector3(.008f, .012f, width));
        kit.Box(look.Dressing, new Vector3(front + face * .008f, eaves - .012f, zc), new Vector3(.016f, .024f, width));

        // Pitched slate roof with ridge tiles and gables at the terrace ends.
        float overhang = .028f;
        Vector3 ridge0 = new(mid, ridge, z0), ridge1 = new(mid, ridge, z1);
        foreach (float edge in new[] { front + face * overhang, back - face * overhang })
        {
            Vector3 e0 = new(edge, eaves - .01f, z0), e1 = new(edge, eaves - .01f, z1);
            kit.Polygon(look.Slate, new Vector3(Mathf.Sign(edge - mid), 1, 0), ridge0, ridge1, e1, e0);
            // Cast-iron gutter along the eaves.
            kit.Box(look.Iron, new Vector3(edge, eaves - .018f, zc), new Vector3(.016f, .014f, width));
        }
        kit.Box(look.Ridge, new Vector3(mid, ridge + .006f, zc), new Vector3(.03f, .014f, width));
        foreach (var (gz, start) in new[] { (z0, true), (z1, false) })
        {
            if (!(start ? first || gable0 : last || gable1))
                continue;
            var gableOut = new Vector3(0, 0, start ? -1 : 1);
            kit.Polygon(wall, gableOut, new Vector3(front, eaves, gz), new Vector3(back, eaves, gz), new Vector3(mid, ridge, gz));
            kit.Polygon(look.Slate, gableOut, new Vector3(front + face * overhang, eaves - .01f, gz),
                new Vector3(back - face * overhang, eaves - .01f, gz), new Vector3(mid, ridge + .01f, gz));
            // Sandstone quoins on the end corners.
            for (int q = 0; q < floors * 4; q++)
            {
                float y = deck + plinth + (q + .5f) * storey / 4;
                float long_ = q % 2 == 0 ? .05f : .03f;
                kit.Box(look.Dressing, new Vector3(front - face * long_ * .5f + face * .003f, y, gz + (start ? .003f : -.003f)),
                    new Vector3(long_, storey / 4 - .006f, .006f));
            }
        }

        // Chimney stack on the party wall (and on the end gable), with a cap and terracotta pots.
        Chimney(kit, look, wall, mid, ridge, z0, random);
        if (last)
            Chimney(kit, look, wall, mid, ridge, z1, random);

        // Facade: a door bay and a window bay, mirrored in pairs like real terraces.
        float doorZ = mirrored ? z1 - .13f : z0 + .13f, windowZ = mirrored ? z0 + .2f : z1 - .2f;
        float ground = deck + plinth;
        if (fascia != null)
            ShopFront(kit, look, random, front, face, ground, z0, width, fascia);
        else
            Door(kit, look, random, front, face, ground, doorZ);
        if (fascia != null) { }
        else if (bays)
            Bay(kit, look, random, wall, front, face, ground, windowZ);
        else
            Window(kit, look, random, front, face, ground + .05f, windowZ, .13f, .15f);
        for (int s = 1; s < floors; s++)
        {
            float sill = ground + s * storey + .04f;
            float tall = s == floors - 1 && floors == 3 ? .12f : .15f;
            Window(kit, look, random, front, face, sill, doorZ, .085f, tall);
            Window(kit, look, random, front, face, sill, windowZ, .11f, tall);
        }
        // Rear: one window per floor and a downpipe.
        for (int s = 0; s < floors; s++)
            Window(kit, look, random, back, -face, ground + s * storey + .05f, zc, .1f, .13f);
        kit.Box(look.Iron, new Vector3(front + face * .01f, deck + height * .5f, z0 + .012f), new Vector3(.009f, height, .009f));
    }

    // A corner shop: a wide lit shop window with stall risers, a painted fascia, a side door and a striped awning.
    private static void ShopFront(MillMeshKit kit, TerraceLook look, System.Random random, float facade, float face,
        float ground, float z0, float width, Material fascia)
    {
        var outward = new Vector3(face, 0, 0);
        float zc = z0 + width * .5f, glass = width - .2f;
        kit.Box(fascia, new Vector3(facade + face * .006f, ground + .02f, zc - .04f), new Vector3(.012f, .04f, glass));
        kit.Box(look.Lead, new Vector3(facade + face * .003f, ground + .12f, zc - .04f), new Vector3(.006f, .16f, glass + .01f));
        kit.Face(look.LitWindows[random.Next(3)], new Vector3(facade + face * .007f, ground + .12f, zc - .04f), outward, Vector3.up,
            glass * .5f, .075f, new Rect(0, 0, 1, 1));
        kit.Box(fascia, new Vector3(facade + face * .012f, ground + .225f, zc), new Vector3(.024f, .045f, width - .02f));
        kit.Box(look.Dressing, new Vector3(facade + face * .016f, ground + .25f, zc), new Vector3(.03f, .008f, width));
        var paint = look.Doors[random.Next(look.Doors.Length)];
        kit.Box(paint, new Vector3(facade + face * .004f, ground + .08f, z0 + width - .07f), new Vector3(.006f, .16f, .06f));
        var awning = Material("Shop awning - green stripe", new Color(.1f, .26f, .16f), 0, .35f);
        var awningB = Material("Awning canvas - cream", new Color(.78f, .7f, .55f), 0, .35f);
        int stripes = Mathf.Max(4, Mathf.RoundToInt(glass / .05f));
        for (int s = 0; s < stripes; s++)
        {
            float a = zc - .04f - glass * .5f + s * glass / stripes, b = a + glass / stripes;
            kit.Polygon(s % 2 == 0 ? awning : awningB, new Vector3(face, 1, 0),
                new Vector3(facade + face * .01f, ground + .2f, a), new Vector3(facade + face * .01f, ground + .2f, b),
                new Vector3(facade + face * .09f, ground + .16f, b), new Vector3(facade + face * .09f, ground + .16f, a));
        }
    }

    private static void Chimney(MillMeshKit kit, TerraceLook look, Material wall, float x, float ridge, float z, System.Random random)
    {
        kit.Box(wall, new Vector3(x, ridge + .04f, z), new Vector3(.15f, .26f, .1f));
        kit.Box(look.Dressing, new Vector3(x, ridge + .175f, z), new Vector3(.17f, .018f, .12f));
        kit.Box(look.Lead, new Vector3(x, ridge - .07f, z), new Vector3(.17f, .03f, .12f));
        int pots = 2 + random.Next(3);
        for (int p = 0; p < pots; p++)
        {
            float px = x + (p - (pots - 1) * .5f) * .042f;
            float tall = .04f + (float)random.NextDouble() * .025f;
            kit.Cylinder(look.Pot, new Vector3(px, ridge + .184f, z), .0125f, tall, 8, .0105f);
        }
    }

    private static Material Lit(TerraceLook look, System.Random random)
    {
        double roll = random.NextDouble();
        return roll < .44 ? look.LitWindows[0] : roll < .64 ? look.LitWindows[1] : roll < .84 ? look.LitWindows[2] : look.DarkWindow;
    }

    private static void Window(MillMeshKit kit, TerraceLook look, System.Random random, float facade, float face,
        float sill, float z, float width, float tall)
    {
        var outward = new Vector3(face, 0, 0);
        // Reveal: a dark recess frame, the sash, then sandstone lintel and sill.
        kit.Box(look.Lead, new Vector3(facade + face * .002f, sill + tall * .5f, z), new Vector3(.004f, tall + .012f, width + .012f));
        kit.Face(Lit(look, random), new Vector3(facade + face * .0045f, sill + tall * .5f, z), outward, Vector3.up,
            width * .5f, tall * .5f, new Rect(0, 0, 1, 1));
        kit.Box(look.Dressing, new Vector3(facade + face * .006f, sill + tall + .011f, z), new Vector3(.012f, .02f, width + .03f));
        kit.Box(look.Dressing, new Vector3(facade + face * .009f, sill - .006f, z), new Vector3(.018f, .01f, width + .022f));
    }

    private static void Door(MillMeshKit kit, TerraceLook look, System.Random random, float facade, float face, float ground, float z)
    {
        var outward = new Vector3(face, 0, 0);
        var paint = look.Doors[random.Next(look.Doors.Length)];
        const float width = .075f, tall = .16f;
        // A recessed doorway: dark reveal, panelled door, fanlight, sandstone surround and step.
        kit.Box(look.Lead, new Vector3(facade + face * .002f, ground + tall * .5f + .02f, z), new Vector3(.004f, tall + .05f, width + .014f));
        kit.Box(paint, new Vector3(facade + face * .004f, ground + tall * .5f, z), new Vector3(.004f, tall, width));
        for (int panel = 0; panel < 2; panel++)
            kit.Box(paint, new Vector3(facade + face * .0065f, ground + .04f + panel * .075f, z), new Vector3(.002f, .055f, width * .7f));
        kit.Box(look.Iron, new Vector3(facade + face * .0075f, ground + tall * .52f, z + width * .3f), new Vector3(.003f, .008f, .006f));
        kit.Face(look.LitWindows[0], new Vector3(facade + face * .0045f, ground + tall + .022f, z), outward, Vector3.up,
            width * .5f, .018f, new Rect(.1f, .55f, .8f, .4f));
        foreach (float side in new[] { -1f, 1f })
            kit.Box(look.Dressing, new Vector3(facade + face * .007f, ground + tall * .55f + .01f, z + side * (width * .5f + .012f)),
                new Vector3(.014f, tall + .06f, .016f));
        kit.Box(look.Dressing, new Vector3(facade + face * .009f, ground + tall + .052f, z), new Vector3(.018f, .022f, width + .05f));
        kit.Box(look.Dressing, new Vector3(facade + face * .025f, ground - .012f, z), new Vector3(.05f, .022f, width + .04f));
    }

    private static void Bay(MillMeshKit kit, TerraceLook look, System.Random random, Material wall, float facade,
        float face, float ground, float z)
    {
        const float project = .055f, width = .19f, tall = .19f;
        float x = facade + face * project * .5f;
        kit.Box(look.Dressing, new Vector3(x, ground + .02f, z), new Vector3(project, .04f, width));
        kit.Box(look.Dressing, new Vector3(x, ground + .04f + tall * .5f, z), new Vector3(project, tall, width));
        var outward = new Vector3(face, 0, 0);
        kit.Face(Lit(look, random), new Vector3(facade + face * (project + .002f), ground + .05f + tall * .45f, z), outward,
            Vector3.up, width * .38f, tall * .4f, new Rect(0, 0, 1, 1));
        foreach (float side in new[] { -1f, 1f })
            kit.Face(Lit(look, random), new Vector3(x, ground + .05f + tall * .45f, z + side * (width * .5f + .002f)),
                new Vector3(0, 0, side), Vector3.up, project * .32f, tall * .4f, new Rect(.2f, 0, .6f, 1));
        kit.Box(look.Slate, new Vector3(x, ground + .05f + tall, z), new Vector3(project + .012f, .02f, width + .012f));
    }

    private static void Railings(MillMeshKit kit, TerraceLook look, float x, float deck, float z0, float z1)
    {
        kit.Box(look.Dressing, new Vector3(x, deck + .006f, (z0 + z1) * .5f), new Vector3(.022f, .012f, z1 - z0));
        kit.Box(look.Iron, new Vector3(x, deck + .07f, (z0 + z1) * .5f), new Vector3(.008f, .006f, z1 - z0));
        for (float bar = z0 + .03f; bar < z1 - .01f; bar += .045f)
            kit.Box(look.Iron, new Vector3(x, deck + .04f, bar), new Vector3(.004f, .06f, .004f));
    }

    private static void GasLamp(MillMeshKit kit, TerraceLook look, Vector3 at)
    {
        kit.Cylinder(look.LampPost, at, .022f, .03f, 8);
        kit.Cylinder(look.LampPost, at + Vector3.up * .03f, .011f, .27f, 8, .008f);
        kit.Box(look.LampPost, at + Vector3.up * .3f, new Vector3(.03f, .01f, .03f));
        kit.Cylinder(look.Lantern, at + Vector3.up * .305f, .016f, .05f, 6, .022f);
        kit.Cylinder(look.LampPost, at + Vector3.up * .355f, .025f, .018f, 6, .004f);
    }
}
