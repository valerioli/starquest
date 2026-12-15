using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Accumulates generated geometry per material and writes one mesh asset per material, so a whole district
// costs a handful of draw calls. UVs are projected from position (in metres of the parent space), which keeps
// brick courses, slates and setts continuous across neighbouring pieces.
internal sealed class MillMeshKit
{
    private sealed class Part
    {
        public readonly List<Vector3> Vertices = new();
        public readonly List<Vector3> Normals = new();
        public readonly List<Vector2> Uvs = new();
        public readonly List<int> Triangles = new();
    }

    private readonly Dictionary<Material, Part> parts = new();
    private readonly Dictionary<Material, float> tiles = new();

    // Metres covered by one texture repeat for a material's projected UVs.
    public void Tile(Material material, float metres) => tiles[material] = metres;

    private Part Get(Material material)
    {
        if (!parts.TryGetValue(material, out var part))
            parts[material] = part = new Part();
        return part;
    }

    private float TileOf(Material material) => tiles.TryGetValue(material, out float metres) ? metres : 1f;

    // A rectangle facing `normal` with `up` as its vertical; UVs projected unless given explicitly.
    public void Face(Material material, Vector3 center, Vector3 normal, Vector3 up, float halfWidth, float halfHeight,
        Rect? uv = null)
    {
        normal.Normalize();
        Vector3 right = Vector3.Cross(normal, up).normalized;
        up = Vector3.Cross(right, normal).normalized;
        Vector3 r = right * halfWidth, u = up * halfHeight;
        Vector3 a = center - r - u, b = center - r + u, c = center + r + u, d = center + r - u;
        if (uv is Rect box)
            Quad(material, a, b, c, d, normal, new Vector2(box.xMin, box.yMin), new Vector2(box.xMin, box.yMax),
                new Vector2(box.xMax, box.yMax), new Vector2(box.xMax, box.yMin));
        else
            Quad(material, a, b, c, d, normal, Project(material, a, right, up), Project(material, b, right, up),
                Project(material, c, right, up), Project(material, d, right, up));
    }

    private Vector2 Project(Material material, Vector3 point, Vector3 right, Vector3 up)
    {
        float tile = TileOf(material);
        return new Vector2(Vector3.Dot(point, right) / tile, Vector3.Dot(point, up) / tile);
    }

    private void Quad(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal,
        Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        var part = Get(material);
        int i = part.Vertices.Count;
        part.Vertices.AddRange(new[] { a, b, c, d });
        part.Normals.AddRange(new[] { normal, normal, normal, normal });
        part.Uvs.AddRange(new[] { ua, ub, uc, ud });
        part.Triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
    }

    // Any planar polygon (3 or 4 corners) with its front facing `outward`; UVs projected on the face plane.
    public void Polygon(Material material, Vector3 outward, params Vector3[] corners)
    {
        Vector3 normal = Vector3.Cross(corners[1] - corners[0], corners[2] - corners[0]).normalized;
        if (Vector3.Dot(normal, outward) < 0)
        {
            Array.Reverse(corners);
            normal = -normal;
        }
        Vector3 up = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > .95f ? Vector3.forward : Vector3.up;
        up = Vector3.ProjectOnPlane(up, normal).normalized;
        Vector3 right = Vector3.Cross(normal, up).normalized;
        var part = Get(material);
        int start = part.Vertices.Count;
        foreach (var corner in corners)
        {
            part.Vertices.Add(corner);
            part.Normals.Add(normal);
            part.Uvs.Add(Project(material, corner, right, up));
        }
        for (int k = 1; k + 1 < corners.Length; k++)
            part.Triangles.AddRange(new[] { start, start + k, start + k + 1 });
    }

    public void Box(Material material, Vector3 center, Vector3 size, bool bottom = false)
    {
        Vector3 h = size * .5f;
        Face(material, center + Vector3.right * h.x, Vector3.right, Vector3.up, h.z, h.y);
        Face(material, center - Vector3.right * h.x, Vector3.left, Vector3.up, h.z, h.y);
        Face(material, center + Vector3.forward * h.z, Vector3.forward, Vector3.up, h.x, h.y);
        Face(material, center - Vector3.forward * h.z, Vector3.back, Vector3.up, h.x, h.y);
        Face(material, center + Vector3.up * h.y, Vector3.up, Vector3.forward, h.x, h.z);
        if (bottom)
            Face(material, center - Vector3.up * h.y, Vector3.down, Vector3.forward, h.x, h.z);
    }

    // A quad with 0..1 UVs (one texture per panel), double-sided by its material.
    public void QuadUV(Material material, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
        Quad(material, a, b, c, d, normal, new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1));
    }

    // A box with any orientation (for braces, stringers and brackets).
    public void OrientedBox(Material material, Vector3 center, Quaternion rotation, Vector3 size)
    {
        Vector3 h = size * .5f;
        Vector3 C(float x, float y, float z) => center + rotation * new Vector3(x * h.x, y * h.y, z * h.z);
        Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up, forward = rotation * Vector3.forward;
        Polygon(material, right, C(1, -1, -1), C(1, 1, -1), C(1, 1, 1), C(1, -1, 1));
        Polygon(material, -right, C(-1, -1, -1), C(-1, 1, -1), C(-1, 1, 1), C(-1, -1, 1));
        Polygon(material, up, C(-1, 1, -1), C(1, 1, -1), C(1, 1, 1), C(-1, 1, 1));
        Polygon(material, -up, C(-1, -1, -1), C(1, -1, -1), C(1, -1, 1), C(-1, -1, 1));
        Polygon(material, forward, C(-1, -1, 1), C(1, -1, 1), C(1, 1, 1), C(-1, 1, 1));
        Polygon(material, -forward, C(-1, -1, -1), C(1, -1, -1), C(1, 1, -1), C(-1, 1, -1));
    }

    public void Cylinder(Material material, Vector3 baseCenter, float radius, float height, int sides = 8,
        float topRadius = -1, bool cap = true)
    {
        if (topRadius < 0) topRadius = radius;
        var part = Get(material);
        float tile = TileOf(material);
        for (int s = 0; s < sides; s++)
        {
            float a0 = s * Mathf.PI * 2 / sides, a1 = (s + 1) * Mathf.PI * 2 / sides;
            Vector3 d0 = new(Mathf.Cos(a0), 0, Mathf.Sin(a0)), d1 = new(Mathf.Cos(a1), 0, Mathf.Sin(a1));
            Vector3 p0 = baseCenter + d0 * radius, p1 = baseCenter + d1 * radius;
            Vector3 q0 = baseCenter + d0 * topRadius + Vector3.up * height, q1 = baseCenter + d1 * topRadius + Vector3.up * height;
            int i = part.Vertices.Count;
            part.Vertices.AddRange(new[] { p0, q0, q1, p1 });
            part.Normals.AddRange(new[] { d0, d0, d1, d1 });
            float u0 = a0 * radius / tile, u1 = a1 * radius / tile;
            part.Uvs.AddRange(new[] { new Vector2(u0, 0), new Vector2(u0, height / tile), new Vector2(u1, height / tile), new Vector2(u1, 0) });
            part.Triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        if (!cap)
            return;
        var ring = new Vector3[sides];
        for (int s = 0; s < sides; s++)
        {
            float a = -s * Mathf.PI * 2 / sides;
            ring[s] = baseCenter + Vector3.up * height + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * topRadius;
        }
        Polygon(material, Vector3.up, ring);
    }

    // Writes the accumulated geometry under `parent`, one renderer per material, and clears the kit.
    public int Emit(Transform parent, string label, string folder, bool castShadows = true)
    {
        int count = 0;
        foreach (var (material, part) in parts)
        {
            if (part.Vertices.Count == 0)
                continue;
            string name = $"{label} - {material.name}";
            var mesh = new Mesh { name = name };
            if (part.Vertices.Count > 65000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(part.Vertices);
            mesh.SetNormals(part.Normals);
            mesh.SetUVs(0, part.Uvs);
            mesh.SetTriangles(part.Triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            mesh = SaveMesh(mesh, $"{folder}/{Safe(name)}.asset");
            var node = new GameObject(name);
            node.transform.SetParent(parent, false);
            node.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = node.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            count += part.Vertices.Count;
        }
        parts.Clear();
        return count;
    }

    // A smooth UV sphere (radius 0.5, like Unity's primitive) whose equirectangular UVs read unmirrored from outside.
    internal static Mesh Globe(string folder, int segments = 128, int rings = 64)
    {
        var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var uvs = new List<Vector2>(); var triangles = new List<int>();
        for (int r = 0; r <= rings; r++)
        {
            float lat = Mathf.Lerp(-Mathf.PI * .5f, Mathf.PI * .5f, r / (float)rings);
            for (int s = 0; s <= segments; s++)
            {
                float lon = s / (float)segments * Mathf.PI * 2f;
                var n = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon));
                vertices.Add(n * .5f); normals.Add(n); uvs.Add(new Vector2(s / (float)segments, r / (float)rings));
            }
        }
        int row = segments + 1;
        for (int r = 0; r < rings; r++)
            for (int s = 0; s < segments; s++)
            {
                int a = r * row + s, b = a + row;
                triangles.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        var mesh = new Mesh { name = "Globe", indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return SaveMesh(mesh, $"{folder}/Globe.asset");
    }

    internal static string Safe(string name)
    {
        foreach (char bad in Path.GetInvalidFileNameChars())
            name = name.Replace(bad, '-');
        return name.Replace('·', '-');
    }

    internal static Mesh SaveMesh(Mesh mesh, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }
        EditorUtility.CopySerialized(mesh, existing);
        Object.DestroyImmediate(mesh);
        return existing;
    }
}

// Deterministic procedural textures, written as PNGs so they import with mipmaps, anisotropy and (for normal maps)
// the correct importer type.
internal static class MillTextures
{
    private const string Folder = "Assets/StarQuest/GeneratedInterior/Textures";
    private const int ArchitecturalMapSize = 512;

    public static Texture2D Make(string name, int width, int height, Func<float, float, Color> pixel, bool linear = false,
        bool clamp = false)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false, linear);
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = pixel((x + .5f) / width, (y + .5f) / height);
        texture.SetPixels(pixels);
        return Save(name, texture, false, linear, clamp);
    }

    // Builds an albedo and a tangent-space normal map from one height field.
    public static (Texture2D albedo, Texture2D normal) MakeWithRelief(string name, int size,
        Func<float, float, (Color color, float height)> sample, float relief, bool smoothnessAlpha = false)
    {
        var colors = new Color[size * size];
        var heights = new float[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var (color, height) = sample((x + .5f) / size, (y + .5f) / size);
                colors[y * size + x] = color;
                heights[y * size + x] = height;
            }
        var albedo = new Texture2D(size, size, TextureFormat.RGBA32, false);
        albedo.SetPixels(colors);
        var normals = new Color[size * size];
        float derivativeStrength = relief * size / 256f;
        float H(int x, int y) => heights[((y % size + size) % size) * size + (x % size + size) % size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (H(x + 1, y) - H(x - 1, y)) * derivativeStrength;
                float dy = (H(x, y + 1) - H(x, y - 1)) * derivativeStrength;
                var n = new Vector3(-dx, -dy, 1).normalized;
                normals[y * size + x] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1);
            }
        var normal = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
        normal.SetPixels(normals);
        return (Save(name, albedo, false, false, false, smoothnessAlpha), Save(name + "-Normal", normal, true, true, false));
    }

    private static Texture2D Save(string name, Texture2D texture, bool normalMap, bool linear, bool clamp, bool smoothnessAlpha = false)
    {
        string path = $"{Folder}/Procedural-{name}.png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = !linear;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 8;
        importer.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Trilinear;
        importer.alphaIsTransparency = !normalMap && !smoothnessAlpha;
        importer.SaveAndReimport();
        var result = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (result == null)
            throw new BuildFailedException($"Procedural texture {name} did not import.");
        return result;
    }

    public static float Hash(int a, int b, int seed = 0)
    {
        unchecked
        {
            uint h = (uint)(a * 374761393 + b * 668265263 + seed * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffff) / (float)0x1000000;
        }
    }

    // Tileable value noise for weathering.
    public static float Noise(float u, float v, int cells, int seed)
    {
        float x = u * cells, y = v * cells;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        float C(int i, int j) => Hash(((i % cells) + cells) % cells, ((j % cells) + cells) % cells, seed);
        return Mathf.Lerp(Mathf.Lerp(C(x0, y0), C(x0 + 1, y0), fx), Mathf.Lerp(C(x0, y0 + 1), C(x0 + 1, y0 + 1), fx), fy);
    }

    public static float Fbm(float u, float v, int seed) =>
        Noise(u, v, 4, seed) * .5f + Noise(u, v, 8, seed + 1) * .25f + Noise(u, v, 16, seed + 2) * .15f + Noise(u, v, 32, seed + 3) * .1f;

    private static float Hash3(int x, int y, int z, int seed) => Hash(x * 73856093 ^ z * 83492791, y * 19349663 + z, seed);

    private static float Noise3(Vector3 p, int seed)
    {
        int x0 = Mathf.FloorToInt(p.x), y0 = Mathf.FloorToInt(p.y), z0 = Mathf.FloorToInt(p.z);
        Vector3 f = p - new Vector3(x0, y0, z0);
        f = new Vector3(f.x * f.x * (3 - 2 * f.x), f.y * f.y * (3 - 2 * f.y), f.z * f.z * (3 - 2 * f.z));
        float L(float a, float b, float t) => a + (b - a) * t;
        float c(int i, int j, int k) => Hash3(x0 + i, y0 + j, z0 + k, seed);
        return L(L(L(c(0, 0, 0), c(1, 0, 0), f.x), L(c(0, 1, 0), c(1, 1, 0), f.x), f.y),
                 L(L(c(0, 0, 1), c(1, 0, 1), f.x), L(c(0, 1, 1), c(1, 1, 1), f.x), f.y), f.z);
    }

    private static float Fbm3(Vector3 p, int seed)
    {
        float sum = 0, amplitude = .5f;
        for (int o = 0; o < 6; o++) { sum += Noise3(p, seed + o) * amplitude; p *= 2.03f; amplitude *= .5f; }
        return sum;
    }

    // Equirectangular cloud cover for the cloud shell: swirled storm systems, a tropical belt and stormier mid
    // latitudes, clear subtropics.
    public static Texture2D Clouds(string name) => Make(name, 2048, 1024, (u, v) =>
    {
        float lon = u * Mathf.PI * 2, lat = (v - .5f) * Mathf.PI;
        var p = new Vector3(Mathf.Cos(lat) * Mathf.Cos(lon), Mathf.Sin(lat), Mathf.Cos(lat) * Mathf.Sin(lon)) * 4.0f;
        var warp = new Vector3(Fbm3(p + Vector3.one * 3.1f, 401), Fbm3(p + Vector3.one * 7.7f, 411), Fbm3(p + Vector3.one * 1.3f, 421));
        float n = (Fbm3(p + warp * 2.2f, 431) - .5f) * 2.6f + .5f;          // stretch: value-noise fbm sits near .5
        float latitude = Mathf.Abs(v - .5f) * 2f;
        // Wetter tropics and storm-track mid latitudes, drier subtropics and poles.
        float belts = .18f * Mathf.Exp(-latitude * latitude * 30f) + .2f * Mathf.Exp(-Mathf.Pow((latitude - .62f) * 4f, 2))
            - .16f * Mathf.Exp(-Mathf.Pow((latitude - .3f) * 6f, 2));
        float cover = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.6f, .82f, n + belts));
        cover *= .65f + .35f * Mathf.InverseLerp(.4f, .9f, Fbm3(p * 3.1f, 441));   // wispy texture inside the decks
        return new Color(cover, cover, cover, 1);
    }, true);

    public static (Texture2D, Texture2D) Brick(string name, Color baseColor, int seed)
    {
        const int courses = 8, perCourse = 4;
        return MakeWithRelief(name, 1024, (u, v) =>
        {
            int row = Mathf.FloorToInt(v * courses);
            float rowV = v * courses - row;
            float shifted = u * perCourse + (row % 2) * .5f;
            int col = Mathf.FloorToInt(shifted);
            float colU = shifted - col;
            float mortarV = Mathf.Min(rowV, 1 - rowV) * 2, mortarU = Mathf.Min(colU, 1 - colU) * 2;
            float wear = Noise(u, v, 52, seed + 18) - .5f;
            float edge = Mathf.Min(Mathf.SmoothStep(0, 1, (mortarV + wear * .052f) / .13f),
                Mathf.SmoothStep(0, 1, (mortarU + wear * .036f) / .065f));
            float pick = Hash(row, col % perCourse, seed);
            Color brick = baseColor * (.78f + .42f * Hash(col % perCourse, row, seed + 5));
            if (pick < .12f) brick = Color.Lerp(brick, new Color(.16f, .09f, .07f), .55f);       // soot-blackened
            else if (pick > .95f) brick = Color.Lerp(brick, new Color(.6f, .45f, .28f), .55f);   // yellow stock
            float grain = Fbm(u, v, seed + 11) * .62f + Noise(u, v, 176, seed + 12) * .38f;
            brick *= .81f + .39f * grain;
            Color mortar = new Color(.38f, .34f, .29f) * (.83f + .32f * grain);
            Color color = Color.Lerp(mortar, brick, edge);
            color = Color.Lerp(color, color * .62f, Mathf.Clamp01((Fbm(u, v, seed + 20) - .55f) * 3));
            color.a = 1;
            return (color, edge * (.77f + .23f * grain) + .025f * wear);
        }, 2.2f);
    }

    public static (Texture2D, Texture2D) QuayStone(string name) => MakeWithRelief(name, 1024, (u, v) =>
    {
        float bed = Fbm(u + .13f, v * .72f, 151);
        float grain = Noise(u, v, 180, 167);
        float worn = Fbm(u, v, 173);
        var granite = Color.Lerp(new Color(.34f,.34f,.32f), new Color(.71f,.67f,.59f),
            Mathf.Clamp01(bed * .82f + grain * .24f));
        granite *= .85f + grain * .32f;
        granite.a = Mathf.SmoothStep(.22f, .92f, Mathf.InverseLerp(.25f, .74f, worn));
        return (granite, .31f * bed + .065f * grain);
    }, 2.1f, smoothnessAlpha: true);

    public static (Texture2D, Texture2D) Slate(string name, int seed)
    {
        const int rows = 10, across = 7;
        return MakeWithRelief(name, ArchitecturalMapSize, (u, v) =>
        {
            int row = Mathf.FloorToInt(v * rows);
            float rowV = v * rows - row;
            float shifted = u * across + (row % 2) * .5f;
            int col = Mathf.FloorToInt(shifted);
            float colU = shifted - col;
            float gap = Mathf.SmoothStep(0, 1, Mathf.Min(colU, 1 - colU) * 2 / .08f);
            float tone = Hash(row, col % across, seed);
            Color slate = Color.Lerp(new Color(.15f, .17f, .2f), new Color(.24f, .26f, .3f), tone);
            slate = Color.Lerp(slate, new Color(.22f, .2f, .17f), Hash(col, row, seed + 3) > .9f ? .5f : 0);
            float lap = Mathf.SmoothStep(0, 1, rowV / .25f);           // the lower edge of each course sits proud
            slate *= .72f + .38f * lap * gap;
            slate *= .9f + .2f * Fbm(u, v, seed + 7);
            slate.a = 1;
            return (slate, (1 - rowV) * .6f * gap + .4f * gap);
        }, 1.6f);
    }

    public static (Texture2D, Texture2D) Setts(string name, int seed)
    {
        const int rows = 6, across = 5;
        return MakeWithRelief(name, ArchitecturalMapSize, (u, v) =>
        {
            int row = Mathf.FloorToInt(v * rows);
            float rowV = v * rows - row;
            float shifted = u * across + (row % 2) * .5f;
            int col = Mathf.FloorToInt(shifted);
            float colU = shifted - col;
            float dx = Mathf.Abs(colU - .5f) * 2, dy = Mathf.Abs(rowV - .5f) * 2;
            float round = 1 - Mathf.Pow(Mathf.Pow(dx, 4) + Mathf.Pow(dy, 4), .25f);
            float stone = Mathf.SmoothStep(0, 1, round / .18f);
            float tone = Hash(row, col % across, seed);
            Color sett = Color.Lerp(new Color(.3f, .29f, .27f), new Color(.46f, .42f, .36f), tone);
            float grain = Fbm(u, v, seed + 4) * .8f + Noise(u, v, 128, seed + 6) * .2f;
            sett *= .85f + .3f * grain;
            Color joint = new Color(.1f, .095f, .085f);
            Color color = Color.Lerp(joint, sett, stone);
            color.a = 1;
            return (color, stone * (.68f + .3f * round + .02f * grain));
        }, 2.6f);
    }

    // Coursed ashlar: long dressed blocks of varying length, fine joints, a warm sandstone with grey stones.
    public static (Texture2D, Texture2D) Ashlar(string name, int seed)
    {
        const int courses = 4;
        return MakeWithRelief(name, ArchitecturalMapSize, (u, v) =>
        {
            int row = Mathf.FloorToInt(v * courses);
            float rowV = v * courses - row;
            // Three blocks per course with jittered joints.
            float j1 = .3f + .12f * Hash(row, 1, seed), j2 = .64f + .12f * Hash(row, 2, seed);
            float shifted = Mathf.Repeat(u + .37f * row, 1f);
            int block = shifted < j1 ? 0 : shifted < j2 ? 1 : 2;
            float left = block == 0 ? 0 : block == 1 ? j1 : j2, right = block == 0 ? j1 : block == 1 ? j2 : 1;
            float du = Mathf.Min(shifted - left, right - shifted) * 4f, dv = Mathf.Min(rowV, 1 - rowV);
            float edge = Mathf.Min(Mathf.SmoothStep(0, 1, du / .05f), Mathf.SmoothStep(0, 1, dv / .07f));
            float tone = Hash(row, block, seed + 4);
            Color stone = Color.Lerp(new Color(.5f, .44f, .35f), new Color(.64f, .58f, .48f), tone);
            if (Hash(block, row, seed + 9) > .82f) stone = Color.Lerp(stone, new Color(.46f, .46f, .44f), .6f);
            float grain = Fbm(u, v, seed + 2) * .8f + Noise(u, v, 112, seed + 3) * .2f;
            stone *= .86f + .26f * grain;
            Color color = Color.Lerp(new Color(.3f, .27f, .23f), stone, edge);
            color.a = 1;
            return (color, edge * (.9f + .1f * grain));
        }, 1.8f);
    }

    public static (Texture2D, Texture2D) Planks(string name, int seed) => MakeWithRelief(name, ArchitecturalMapSize, (u, v) =>
    {
        const int boards = 6;
        int board = Mathf.FloorToInt(u * boards);
        float bu = u * boards - board;
        float gap = Mathf.SmoothStep(0, 1, Mathf.Min(bu, 1 - bu) / .05f);
        float end = Mathf.Repeat(v + Hash(board, 0, seed), 1f);
        gap *= Mathf.SmoothStep(0, 1, Mathf.Min(end, 1 - end) / .01f);
        float grain = Mathf.Sin((v * 30 + Fbm(u, v, seed + 3) * 4) * Mathf.PI) * .5f + .5f;
        Color wood = Color.Lerp(new Color(.26f, .15f, .08f), new Color(.42f, .26f, .14f), Hash(board, 3, seed) * .6f + grain * .4f);
        wood *= .94f + .12f * Noise(u, v, 112, seed + 7);
        Color color = Color.Lerp(new Color(.06f, .04f, .03f), wood, gap);
        color.a = 1;
        return (color, gap * (.98f + .02f * grain));
    }, 1.4f);

    public static (Texture2D, Texture2D) Flagstone(string name, int seed) => MakeWithRelief(name, ArchitecturalMapSize, (u, v) =>
    {
        float dx = Mathf.Min(u, 1 - u), dy = Mathf.Min(v, 1 - v);
        float bevel = Mathf.SmoothStep(0, 1, Mathf.Min(dx, dy) / .035f);
        float grain = Fbm(u, v, seed);
        Color stone = Color.Lerp(new Color(.47f, .42f, .34f), new Color(.6f, .55f, .45f), grain);
        stone = Color.Lerp(stone, stone * .7f, Mathf.Clamp01((Fbm(u * .7f, v * .7f, seed + 9) - .6f) * 4));
        Color color = Color.Lerp(new Color(.17f, .15f, .13f), stone, bevel);
        color.a = 1;
        return (color, bevel);
    }, 1.4f);

    public static Texture2D Walnut(string name) => Make(name, 512, 512, (u, v) =>
    {
        float warp = Fbm(u, v, 31) * 2.2f;
        float rings = Mathf.Sin((v * 46 + warp * 6) * Mathf.PI);
        float fleck = Fbm(u * 3, v * 3, 37);
        Color dark = new(.16f, .08f, .045f), light = new(.36f, .2f, .11f);
        Color color = Color.Lerp(dark, light, .5f + .32f * rings + .2f * (fleck - .5f));
        color.a = 1;
        return color;
    });

    // A Georgian six-over-six sash: painted frame, glazing bars and either warm lamplight or dark glass.
    public static Texture2D Sash(string name, bool lit, int seed) => Make(name, 128, 192, (u, v) =>
    {
        float frame = .1f, bar = .035f;
        bool outer = u < frame || u > 1 - frame || v < frame * .7f || v > 1 - frame * .7f;
        bool meeting = Mathf.Abs(v - .5f) < .04f;
        bool vertical = Mathf.Abs(u - .5f) < bar * .7f || Mathf.Abs(u - .25f) < bar * .5f || Mathf.Abs(u - .75f) < bar * .5f;
        bool horizontal = Mathf.Abs(v - .27f) < bar * .5f || Mathf.Abs(v - .73f) < bar * .5f;
        if (outer || meeting || vertical || horizontal)
            return new Color(.82f, .8f, .74f, 1);
        if (!lit)
        {
            float sheen = Mathf.Clamp01(1 - Mathf.Abs(u + v - 1.1f) * 3) * .25f;
            return new Color(.05f + sheen, .07f + sheen, .1f + sheen * 1.2f, 1);
        }
        // Curtains at the sides, a warmer glow low in the room.
        float curtain = Mathf.SmoothStep(.0f, .18f, Mathf.Min(u - frame, 1 - frame - u));
        float glow = Mathf.Lerp(.75f, 1f, 1 - v) * (.85f + .3f * Hash(seed, Mathf.FloorToInt(v * 4)));
        Color room = new Color(1f, .74f, .42f) * glow;
        return Color.Lerp(new Color(.45f, .16f, .1f), room, Mathf.Lerp(.35f, 1f, curtain));
    });

    // Emission mask matching Sash: glass only.
    public static Texture2D SashGlow(string name) => Make(name, 64, 96, (u, v) =>
    {
        float frame = .1f, bar = .035f;
        bool solid = u < frame || u > 1 - frame || v < frame * .7f || v > 1 - frame * .7f || Mathf.Abs(v - .5f) < .04f
            || Mathf.Abs(u - .5f) < bar * .7f || Mathf.Abs(u - .25f) < bar * .5f || Mathf.Abs(u - .75f) < bar * .5f
            || Mathf.Abs(v - .27f) < bar * .5f || Mathf.Abs(v - .73f) < bar * .5f;
        if (solid) return Color.black;
        float curtain = Mathf.SmoothStep(.0f, .18f, Mathf.Min(u - frame, 1 - frame - u));
        float level = Mathf.Lerp(.35f, 1f, curtain) * Mathf.Lerp(.8f, 1f, 1 - v);
        return new Color(level, level, level, 1);
    });

    // Soft round sprite and a vertical shaft gradient for the Glow shader.
    public static Texture2D Dot(string name) => Make(name, 64, 64, (u, v) =>
    {
        float d = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f)) * 2;
        float a = Mathf.Clamp01(1 - d);
        a = a * a * (3 - 2 * a);
        return new Color(1, 1, 1, a);
    }, false, true);

    public static Texture2D Puff(string name) => Make(name, 128, 128, (u, v) =>
    {
        float d = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f)) * 2;
        float body = Mathf.Clamp01(1 - d);
        float cloud = Fbm(u, v, 71);
        float a = Mathf.Clamp01(body * body * (.55f + cloud));
        return new Color(1, 1, 1, a);
    }, false, true);

    public static Texture2D Shaft(string name) => Make(name, 64, 256, (u, v) =>
    {
        float across = Mathf.Sin(u * Mathf.PI);
        across *= across;
        float along = Mathf.SmoothStep(0, .25f, v) * Mathf.SmoothStep(1, .55f, v);
        float dust = .8f + .4f * Fbm(u * .5f, v * 2, 91);
        return new Color(1, 1, 1, Mathf.Clamp01(across * along * dust));
    }, false, true);

    public static Texture2D Ripples(string name)
    {
        var (_, normal) = MakeWithRelief(name, 256, (u, v) =>
        {
            float h = Fbm(u, v, 141) * .6f + Fbm(u * 2, v * 2, 151) * .4f;
            return (Color.white, h);
        }, 3.2f);
        return normal;
    }
}
