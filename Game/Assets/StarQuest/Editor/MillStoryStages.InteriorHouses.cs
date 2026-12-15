using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Package 2 of the interior rebuild: the 66 interior houses, rebuilt from a British terrace kit in their existing
// footprints. Each keeps its SQ_Home_xx object (its old coarse renderer switches off); the new house hangs under it.
// Heights grow from shed-like 1.5–3 m blocks to two storeys plus roof, always clear of the gallery deck above.
// Kit: brick body with returns and a stone plinth, a dressed string course and cornice, 6-over-6 sashes with sills
// and lintels, a panelled door with fanlight, surround and step, a slate roof with ridge, gutter and gable walls,
// and a chimney stack with pots. Built in world space with the plan axes of the hall.
internal static partial class MillStoryStages
{
    private const float Storey = 1.55f, PlinthH = .22f, RoofRise = .75f;

    internal static string RebuildInteriorHouses(GameObject city, Func<string, Transform> find)
    {
        Vector3 origin = find("SQ_Probe_Stone1Crown").position;
        Vector3 east = Vector3.ProjectOnPlane(find("SQ_Probe_Stone1East").position - origin, Vector3.up).normalized;
        Vector3 north = Vector3.ProjectOnPlane(find("SQ_Probe_Stone2Crown").position - origin, Vector3.up).normalized;
        float street = find("SQ_Spawn").position.y;
        var look = TerraceMaterials();
        var homes = city.GetComponentsInChildren<MeshRenderer>(true)
            .Where(r => r.name.StartsWith("SQ_Home_", StringComparison.Ordinal)).OrderBy(r => r.name).ToArray();
        var random = new System.Random(66);
        // Everything above a house that it must stay under: other houses' floors, gallery decks, walk slabs.
        var overhead = city.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && !r.name.StartsWith("SQ_Home_", StringComparison.Ordinal)
            && r.bounds.size.y < .7f && Mathf.Max(r.bounds.size.x, r.bounds.size.z) > 1.2f).Select(r => r.bounds)
            .Concat(homes.Select(h => h.bounds)).ToArray();
        int built = 0;
        float tallest = 0, lowest = float.MaxValue;
        foreach (var home in homes)
        {
            var b = home.bounds;
            // Plan-space extents of the footprint.
            float ex = Mathf.Abs(Vector3.Dot(b.extents, east)) + Mathf.Abs(b.extents.x * east.x) * 0f;
            float halfAcross = Mathf.Abs(east.x) * b.extents.x + Mathf.Abs(east.z) * b.extents.z;
            float halfAlong = Mathf.Abs(north.x) * b.extents.x + Mathf.Abs(north.z) * b.extents.z;
            float floor = b.min.y;
            // Ceiling: the lowest thing above this footprint (gallery deck or the house stacked above), less a margin.
            float ceiling = floor + 6.5f;
            foreach (var other in overhead)
            {
                if (other.min.y <= floor + 1.2f) continue;
                bool overlaps = other.min.x < b.max.x - .05f && other.max.x > b.min.x + .05f && other.min.z < b.max.z - .05f && other.max.z > b.min.z + .05f;
                if (overlaps) ceiling = Mathf.Min(ceiling, other.min.y - .15f);
            }
            int storeys = ceiling - floor >= 2 * Storey + PlinthH + RoofRise * .8f ? 2 : 1;
            float wallTop = floor + PlinthH + storeys * Storey;
            float rise = Mathf.Min(RoofRise, Mathf.Max(.35f, ceiling - wallTop - .3f));
            if (wallTop + rise > ceiling) { storeys = 1; wallTop = floor + PlinthH + Storey; rise = Mathf.Min(RoofRise, Mathf.Max(.3f, ceiling - wallTop - .2f)); }
            // Faces the middle of the hall (the canal).
            Vector3 centre = new(b.center.x, floor, b.center.z);
            float side = Mathf.Sign(Vector3.Dot(origin - centre, east));
            Vector3 face = east * side, along = north;
            var kit = new MillMeshKit();
            foreach (var wall in look.Walls) kit.Tile(wall, .62f);
            kit.Tile(look.Slate, .7f); kit.Tile(look.Dressing, .8f);
            var wallMat = look.Walls[random.Next(look.Walls.Length)];
            int shop = home.name switch { "SQ_Home_37" => 0, "SQ_Home_39" => 1, "SQ_Home_40" => 2, _ => -1 };
            float front = halfAcross;
            // Body and plinth.
            if (shop >= 0)
                MarketShop(city.transform, kit, look, wallMat, centre, face, along, front, halfAlong, storeys, shop);
            else
            {
                Box(kit, look.Dressing, centre, face, along, 0, 0, PlinthH * .5f, halfAcross * 2 + .03f, halfAlong * 2 + .02f, PlinthH);
                Box(kit, wallMat, centre, face, along, 0, 0, PlinthH + storeys * Storey * .5f, halfAcross * 2, halfAlong * 2, storeys * Storey);
            }
            for (int s = 1; s < storeys; s++)
                Box(kit, look.Dressing, centre, face, along, front + .02f, 0, PlinthH + s * Storey, .05f, halfAlong * 2 + .02f, .08f);
            Box(kit, look.Dressing, centre, face, along, front + .03f, 0, wallTop - floor - .06f, .08f, halfAlong * 2 + .04f, .12f);   // cornice
            // Roof: two slate pitches along the frontage, ridge, gutter, brick gables.
            Vector3 W(float across, float alongOff, float up) => centre + face * across + along * alongOff + Vector3.up * up;
            float hw = halfAlong + .06f, eave = wallTop - floor;
            foreach (float dir in new[] { 1f, -1f })
            {
                kit.Polygon(look.Slate, face * dir + Vector3.up, W(dir * (halfAcross + .1f), -hw, eave - .04f), W(dir * (halfAcross + .1f), hw, eave - .04f), W(0, hw, eave + rise), W(0, -hw, eave + rise));
                Box(kit, look.Iron, centre, face, along, dir * (halfAcross + .1f), 0, eave - .07f, .09f, hw * 2, .07f);
            }
            Box(kit, look.Ridge, centre, face, along, 0, 0, eave + rise + .03f, .12f, hw * 2, .06f);
            foreach (float end in new[] { -1f, 1f })
                kit.Polygon(wallMat, along * end, W(halfAcross, end * halfAlong, eave), W(-halfAcross, end * halfAlong, eave), W(0, end * halfAlong, eave + rise));
            // Chimney stack with pots at one end.
            float stackAt = (random.Next(2) == 0 ? -1 : 1) * (halfAlong - .2f);
            Box(kit, wallMat, centre, face, along, -.15f, stackAt, eave + rise * .5f + .35f, .4f, .32f, rise + .7f);
            Box(kit, look.Dressing, centre, face, along, -.15f, stackAt, eave + rise + .72f, .46f, .38f, .07f);
            for (int p = 0; p < 2 + random.Next(2); p++)
                kit.Cylinder(look.Pot, W(-.15f, stackAt - .1f + p * .1f, eave + rise + .75f), .045f, .18f + (float)random.NextDouble() * .08f, 8, .038f);
            // Facade: door bay and window bays per storey.
            float bays = halfAlong * 2;
            float doorAt = (random.Next(2) == 0 ? -1 : 1) * (halfAlong - .42f);
            bool ground = Mathf.Abs(floor - street) < .6f;
            for (int s = shop >= 0 ? 1 : 0; s < storeys; s++)
            {
                float sill = PlinthH + s * Storey + (s == 0 ? .45f : .35f);
                int count = Mathf.Max(1, Mathf.FloorToInt((bays - (s == 0 && ground ? .9f : 0)) / .75f));
                for (int w = 0; w < count; w++)
                {
                    float t = count == 1 ? 0 : Mathf.Lerp(-halfAlong + .35f, halfAlong - .35f, w / (float)(count - 1));
                    if (s == 0 && ground && Mathf.Abs(t - doorAt) < .55f) continue;
                    Sash(kit, look, random, centre, face, along, front, t, sill, .46f, s == 0 ? .82f : .74f);
                }
            }
            if (shop < 0 && (ground || random.Next(3) == 0))
                FrontDoor(kit, look, random, centre, face, along, front, doorAt);
            var holder = new GameObject("Terrace house").transform;
            kit.Emit(holder, home.name + " terrace", Models);
            holder.SetParent(home.transform, true);
            foreach (var r in holder.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            home.enabled = false;
            built++;
            tallest = Mathf.Max(tallest, eave + rise);
            lowest = Mathf.Min(lowest, eave + rise);
        }
        return $"{built} interior houses rebuilt from the terrace kit (heights {lowest:0.0}–{tallest:0.0} m)";
    }

    // A box in a house's frame: across (toward the canal), along (the frontage), up from the house floor.
    private static void Box(MillMeshKit kit, Material material, Vector3 centre, Vector3 face, Vector3 along,
        float across, float alongOff, float up, float sizeAcross, float sizeAlong, float sizeUp)
    {
        kit.OrientedBox(material, centre + face * across + along * alongOff + Vector3.up * up,
            Quaternion.LookRotation(face, Vector3.up), new Vector3(sizeAlong, sizeUp, sizeAcross));
    }

    private static void Sash(MillMeshKit kit, TerraceLook look, System.Random random, Vector3 centre, Vector3 face, Vector3 along,
        float front, float at, float sill, float width, float tall)
    {
        Box(kit, look.Lead, centre, face, along, front + .005f, at, sill + tall * .5f, .02f, width + .06f, tall + .06f);   // reveal
        var glass = random.NextDouble() < .7 ? look.LitWindows[random.Next(3)] : look.DarkWindow;
        kit.Face(glass, centre + face * (front + .018f) + along * at + Vector3.up * (sill + tall * .5f), face, Vector3.up, width * .5f, tall * .5f, new Rect(0, 0, 1, 1));
        Box(kit, look.Dressing, centre, face, along, front + .04f, at, sill - .03f, .1f, width + .12f, .06f);                // sill
        Box(kit, look.Dressing, centre, face, along, front + .02f, at, sill + tall + .06f, .06f, width + .14f, .1f);        // lintel
    }

    private static void FrontDoor(MillMeshKit kit, TerraceLook look, System.Random random, Vector3 centre, Vector3 face, Vector3 along,
        float front, float at)
    {
        var paint = look.Doors[random.Next(look.Doors.Length)];
        const float w = .62f, h = 1.32f, z = PlinthH;
        Box(kit, look.Lead, centre, face, along, front + .004f, at, z + h * .5f + .12f, .02f, w + .12f, h + .3f);              // recess
        Box(kit, paint, centre, face, along, front + .012f, at, z + h * .5f, .03f, w, h);                                     // door
        foreach (float p in new[] { .32f, .85f })
            Box(kit, paint, centre, face, along, front + .03f, at, z + h * p, .01f, w * .7f, h * .32f);                       // panels
        kit.Face(look.LitWindows[0], centre + face * (front + .018f) + along * at + Vector3.up * (z + h + .13f), face, Vector3.up, w * .5f, .1f, new Rect(.1f, .55f, .8f, .4f));
        foreach (float s in new[] { -1f, 1f })
            Box(kit, look.Dressing, centre, face, along, front + .03f, at + s * (w * .5f + .06f), z + h * .5f + .12f, .07f, .1f, h + .3f);
        Box(kit, look.Dressing, centre, face, along, front + .04f, at, z + h + .3f, .09f, w + .32f, .1f);                     // head
        Box(kit, look.Dressing, centre, face, along, front + .18f, at, z - .08f, .34f, w + .2f, .16f);                        // step
        Box(kit, look.Iron, centre, face, along, front + .04f, at + w * .3f, z + h * .52f, .03f, .04f, .04f);                 // knob
    }
}
