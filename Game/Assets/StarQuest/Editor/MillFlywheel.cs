using System.Collections.Generic;
using System.Linq;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

// The exposed flywheel came out of the layout turned 26° off the mill wall, so its 16 m rim swept diagonally
// through the west shell panels while it turned. Square it to the wall (axle in line with the main shaft),
// give it a visible axle on two bearing pedestals, and open any stationary piece its swept volume would cut,
// keeping a clear gap round the whole revolution. Runs before the tabletop copy, so both scales agree.
internal static class MillFlywheel
{
    public const string Bearings = "Flywheel axle and bearings";
    private const float Clearance = .35f;
    public static float Radius { get; private set; }

    public static Vector3 Seat(GameObject city, Transform wheel, Material iron, Material brass, float ground)
    {
        var parts = wheel.GetComponentsInChildren<MeshFilter>(true);
        var rim = parts.OrderByDescending(filter => filter.sharedMesh.vertexCount).First();
        Vector3 center = wheel.position;
        Vector3 normal = DiscNormal(rim);
        var target = new Vector3(Mathf.Sign(normal.x), 0, 0);
        float turned = Vector3.Angle(normal, target);
        wheel.RotateAround(center, Vector3.Cross(normal, target).normalized, turned);
        Vector3 axis = target;

        // Swept volume: everything within the outer radius, across the wheel's full axial thickness.
        float radius = 0, half = 0;
        foreach (var filter in parts)
            foreach (var vertex in filter.sharedMesh.vertices)
            {
                Vector3 offset = filter.transform.TransformPoint(vertex) - center;
                float along = Vector3.Dot(offset, axis);
                half = Mathf.Max(half, Mathf.Abs(along));
                radius = Mathf.Max(radius, (offset - axis * along).magnitude);
            }

        // Structural pieces (the vault ribs that frame the side opening) are never cut: the wheel moves out along
        // its own axle until its whole sweep clears them, and the axle carries the drive back through the wall.
        var homes = city.GetComponentsInChildren<MeshRenderer>(true).Where(renderer => renderer.name.StartsWith("SQ_Home_", System.StringComparison.Ordinal))
            .Select(renderer => renderer.bounds.center).ToArray();
        Vector3 middle = homes.Aggregate(Vector3.zero, (a, b) => a + b) / Mathf.Max(1, homes.Length);
        float outward = Mathf.Sign(Vector3.Dot(center - middle, axis));
        Vector3 wallSide = center;
        var stationary = city.GetComponentsInChildren<MeshRenderer>(true).Where(renderer => renderer.enabled
            && !renderer.transform.IsChildOf(wheel) && !renderer.name.StartsWith("SQ_", System.StringComparison.Ordinal)
            && renderer.bounds.size.magnitude >= 14f && renderer.GetComponent<MeshFilter>() != null
            && (renderer.transform.parent == null || renderer.transform.parent.name != "Interior finish")).ToArray();
        float shift = 0;
        foreach (var renderer in stationary)
        {
            var matrix = renderer.localToWorldMatrix;
            foreach (var vertex in renderer.GetComponent<MeshFilter>().sharedMesh.vertices)
            {
                Vector3 offset = matrix.MultiplyPoint3x4(vertex) - center;
                float along = Vector3.Dot(offset, axis) * outward;
                if (along > -(half + Clearance) && along < half + 6f
                    && (offset - axis * Vector3.Dot(offset, axis)).magnitude <= radius + Clearance)
                    shift = Mathf.Max(shift, along + half + Clearance);
            }
        }
        wheel.position += axis * outward * shift;
        Radius = radius;
        center = wheel.position;

        // Axle from the wall through the hub, carried on a bearing pedestal each side of the wheel.
        var root = new GameObject(Bearings).transform;
        root.SetParent(city.transform, true);
        Vector3 shaftOuter = center + axis * outward * (half + 1.7f), shaftInner = wallSide - axis * outward * 1.2f;
        Cylinder(root, "Flywheel axle", (shaftOuter + shaftInner) * .5f, axis, .42f, (shaftOuter - shaftInner).magnitude, iron);
        float floor = ground;
        if (Physics.Raycast(center + axis * (half + 1.2f), Vector3.down, out var hit, 40f) && hit.point.y > ground - 1f)
            floor = hit.point.y;
        foreach (float side in new[] { -1f, 1f })
        {
            Vector3 bearing = center + axis * side * (half + 1.1f);
            Cylinder(root, "Flywheel bearing housing", bearing, axis, .85f, .9f, brass);
            Cylinder(root, "Flywheel bearing cap", bearing, axis, .62f, 1.08f, iron);
            float height = bearing.y - floor;
            var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(post.GetComponent<Collider>());
            post.name = "Flywheel bearing pedestal";
            post.transform.SetParent(root, true);
            post.transform.position = new Vector3(bearing.x, floor + height * .5f - .45f, bearing.z);
            post.transform.localScale = new Vector3(1.1f, height - .9f, 1.9f);
            post.GetComponent<MeshRenderer>().sharedMaterial = iron;
            var foot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(foot.GetComponent<Collider>());
            foot.name = "Flywheel pedestal footing";
            foot.transform.SetParent(root, true);
            foot.transform.position = new Vector3(bearing.x, floor + .3f, bearing.z);
            foot.transform.localScale = new Vector3(2.2f, .6f, 3.2f);
            foot.GetComponent<MeshRenderer>().sharedMaterial = iron;
        }

        // Generated finish trim (braces, soffits) is cut back out of the sweep triangle by triangle.
        int trimmed = 0;
        foreach (var finish in city.GetComponentsInChildren<MeshFilter>(true).Where(f => f.transform.parent != null && f.transform.parent.name == "Interior finish"))
        {
            var mesh = finish.sharedMesh;
            var vertices = mesh.vertices;
            var keep = new List<int>();
            var source = mesh.triangles;
            for (int t = 0; t + 2 < source.Length; t += 3)
            {
                bool cut = false;
                for (int k = 0; k < 3 && !cut; k++)
                {
                    Vector3 offset = finish.transform.TransformPoint(vertices[source[t + k]]) - center;
                    float along = Vector3.Dot(offset, axis);
                    cut = Mathf.Abs(along) <= half + Clearance && (offset - axis * along).magnitude <= radius + Clearance;
                }
                if (cut) { trimmed++; continue; }
                keep.Add(source[t]); keep.Add(source[t + 1]); keep.Add(source[t + 2]);
            }
            if (keep.Count != source.Length)
            {
                mesh.SetTriangles(keep, 0);
                UnityEditor.EditorUtility.SetDirty(mesh);
            }
        }

        // Open whatever stationary geometry the turning wheel would cut.
        var own = new HashSet<Renderer>(wheel.GetComponentsInChildren<Renderer>(true).Concat(root.GetComponentsInChildren<Renderer>(true)));
        int opened = 0;
        var openedNames = new List<string>();
        var kept = new List<string>();
        foreach (var renderer in city.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!renderer.enabled || own.Contains(renderer) || renderer.name.StartsWith("SQ_", System.StringComparison.Ordinal)
                || renderer.transform.parent != null && renderer.transform.parent.name == "Interior finish")   // trimmed above
                continue;
            var bounds = renderer.bounds;
            if (!bounds.Intersects(new Bounds(center, new Vector3(half * 2, radius * 2, radius * 2) + Vector3.one * Clearance * 2)))
                continue;
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null)
                continue;
            int inside = 0;
            var matrix = renderer.localToWorldMatrix;
            foreach (var vertex in filter.sharedMesh.vertices)
            {
                Vector3 offset = matrix.MultiplyPoint3x4(vertex) - center;
                float along = Vector3.Dot(offset, axis);
                if (Mathf.Abs(along) <= half + Clearance && (offset - axis * along).magnitude <= radius + Clearance)
                    inside++;
            }
            if (inside == 0)
                continue;
            if (bounds.size.magnitude < 14f)
            {
                renderer.enabled = false;
                openedNames.Add(renderer.name);
                renderer.gameObject.name += " (opened for flywheel)";
                opened++;
            }
            else
                kept.Add($"{renderer.transform.parent?.name}/{renderer.name} ({inside} of {filter.sharedMesh.vertexCount} vertices, bounds {bounds.center} {bounds.size}, materials {string.Join("+", renderer.sharedMaterials.Select(m => m != null ? m.name : "none"))})");
        }
        if (kept.Count > 0)
            throw new BuildFailedException($"Large pieces still cut the flywheel sweep: {string.Join(", ", kept)}.");
        Debug.Log($"STARQUEST FLYWHEEL: moved {shift:0.00} m out along the axle to clear the vault ribs; squared {turned:0.0}° to the wall, axle {axis}, radius {radius:0.00} m, half-width {half:0.00} m, {opened} stationary pieces opened and {trimmed} finish triangles trimmed for {Clearance} m clearance, bearings on {floor:0.00} m. Opened: {string.Join(", ", openedNames)}.");
        return axis;
    }

    private static Vector3 DiscNormal(MeshFilter filter)
    {
        var points = filter.sharedMesh.vertices.Select(filter.transform.TransformPoint).ToArray();
        Vector3 mean = points.Aggregate(Vector3.zero, (a, b) => a + b) / points.Length;
        float xx = 0, yy = 0, zz = 0, xy = 0, xz = 0, yz = 0;
        foreach (var point in points)
        {
            var d = point - mean;
            xx += d.x * d.x; yy += d.y * d.y; zz += d.z * d.z; xy += d.x * d.y; xz += d.x * d.z; yz += d.y * d.z;
        }
        Vector3 best = Vector3.up;
        float least = float.MaxValue;
        // A deterministic sweep of horizontal and tilted directions (the axle is close to horizontal).
        for (int yaw = 0; yaw < 360; yaw++)
            for (int pitch = -30; pitch <= 30; pitch += 2)
            {
                var n = Quaternion.Euler(pitch, yaw, 0) * Vector3.forward;
                float spread = n.x * n.x * xx + n.y * n.y * yy + n.z * n.z * zz + 2 * (n.x * n.y * xy + n.x * n.z * xz + n.y * n.z * yz);
                if (spread < least) { least = spread; best = n; }
            }
        return best.normalized;
    }

    private static Transform Cylinder(Transform parent, string name, Vector3 center, Vector3 axis, float radius, float length, Material material)
    {
        var shape = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(shape.GetComponent<Collider>());
        shape.name = name;
        shape.transform.SetParent(parent, true);
        shape.transform.position = center;
        shape.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis);
        shape.transform.localScale = new Vector3(radius * 2, length * .5f, radius * 2);
        shape.GetComponent<MeshRenderer>().sharedMaterial = material;
        shape.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.On;
        return shape.transform;
    }
}
