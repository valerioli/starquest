using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

internal static class MillQuaySurfaces
{
    private const string Folder = "Assets/StarQuest/GeneratedInterior/StoryModels";

    internal static void Apply(GameObject city, Func<string, Transform> find)
    {
        var renderers = city.GetComponentsInChildren<MeshRenderer>(true);
        var street = renderers.Where(r => r.name == "Jointed pavers and sandstone sett bands" ||
            r.name == "Individually jointed sandstone pavers").ToArray();
        var approaches = renderers.Where(r => r.name.Contains("setted approach")).ToArray();
        if (street.Length != 2 || approaches.Length != 4)
            throw new BuildFailedException($"Expected two street source meshes and four bridge approaches, got {street.Length} and {approaches.Length}.");
        foreach (var renderer in street.Concat(approaches))
            renderer.enabled = false;

        Vector3 crown = find("SQ_Probe_Stone1Crown").position;
        Vector3 east = Vector3.ProjectOnPlane(find("SQ_Probe_Stone1East").position - crown, Vector3.up).normalized;
        Vector3 along = Vector3.ProjectOnPlane(find("SQ_Probe_Stone2Crown").position - crown, Vector3.up).normalized;
        Vector3 P(float x, float z, float y) => crown + east * x + along * (z - 9.60f) + Vector3.up * (y - 1.035f);

        var (map, relief) = MillTextures.QuayStone("Quay dressed granite");
        var stone = new[] {
            Material("Quay granite warm", new Color(.86f,.79f,.70f), .71f),
            Material("Quay granite neutral", new Color(.78f,.77f,.74f), .67f),
            Material("Quay granite worn", new Color(.95f,.90f,.82f), .64f),
        };
        Material Material(string name, Color tint, float smoothness)
        {
            var path = $"{Folder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", tint);
            material.SetTexture("_BaseMap", map);
            material.SetTexture("_BumpMap", relief);
            material.SetFloat("_BumpScale", .85f);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_SmoothnessTextureChannel", 1);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            EditorUtility.SetDirty(material);
            return material;
        }

        var root = new GameObject("Finished granite quay and matching bridge approaches").transform;
        root.SetParent(city.transform, true);
        var kit = new MillMeshKit();
        foreach (var material in stone)
            kit.Tile(material, .82f);
        var random = new System.Random(1868);

        void CourseStone(Material material, float x0, float x1, float z0, float z1, float y0, float y1,
            float bevel, float depth)
        {
            float Height(float x) => Mathf.LerpUnclamped(y0, y1, (x - x0) / (x1 - x0));
            Vector3 Point(float x, float z, float inset) => P(x, z, Height(x) - inset);
            Vector3[] rim = { Point(x0,z0,bevel), Point(x0,z1,bevel), Point(x1,z1,bevel), Point(x1,z0,bevel) };
            Vector3[] top = { Point(x0+bevel,z0+bevel,0), Point(x0+bevel,z1-bevel,0),
                Point(x1-bevel,z1-bevel,0), Point(x1-bevel,z0+bevel,0) };
            kit.Polygon(material, Vector3.up, (Vector3[])top.Clone());
            Vector3[] outward = { -east, along, east, -along };
            for (int edge = 0; edge < rim.Length; edge++)
            {
                int next = (edge + 1) % rim.Length;
                kit.Polygon(material, outward[edge] + Vector3.up, rim[edge], rim[next], top[next], top[edge]);
                if (depth > bevel)
                    kit.Polygon(material, outward[edge], rim[edge] - Vector3.up * depth,
                        rim[next] - Vector3.up * depth, rim[next], rim[edge]);
            }
        }

        // The paving is one layer, following the original bank limits and leaving the canal bed open.
        for (int side = -1; side <= 1; side += 2)
        {
            float z = -6.10f;
            for (int row = 0; row < 63; row++)
            {
                float length = .52f + (float)random.NextDouble() * .05f;
                float x = 2.02f;
                for (int i = 0; i < 11; i++)
                {
                    float width = i == 0 && row % 2 != 0 ? .39f : .66f + (float)random.NextDouble() * .09f;
                    float start = Mathf.Min(side*x, side*(x+width));
                    float height = .015f + (float)random.NextDouble() * .007f;
                    CourseStone(stone[random.Next(stone.Length)], start+.009f, start+width-.009f, z+.008f,
                        z+length-.008f, height, height, .014f, .021f);
                    x += width;
                }
                z += length;
            }
        }
        kit.Emit(root, "Quay staggered dressed granite", Folder, false);

        // Join each scanned bridge at its original walking elevation. Every block has the same signed depth
        // at both ends, including on the descending banks.
        foreach (var (z, half, west, westJoin, westHeight, eastJoin, eastHeight, eastEnd) in new[] {
            (9.60f,.60f,-4.93f,-3.12f,1.26f,2.50f,.64f,3.35f),
            (22.50f,.51f,-4.22f,-2.72f,1.02f,2.00f,.55f,2.81f),
        })
        {
            foreach (var (start, end, h0, h1) in new[] {
                (west, westJoin, .029f, westHeight), (eastJoin, eastEnd, eastHeight, .029f),
            })
            {
                int courses = Mathf.CeilToInt((end - start) / .25f);
                for (int j = 0; j < courses; j++)
                {
                    float a = j / (float)courses, b = (j+1f) / courses;
                    for (int lane = 0; lane < 4; lane++)
                    {
                        float width = half * .5f;
                        float near = z - half + lane * width;
                        CourseStone(stone[(j + lane) % stone.Length], Mathf.Lerp(start, end, a),
                            Mathf.Lerp(start, end, b)-.008f, near+.004f, near+width-.004f,
                            Mathf.Lerp(h0, h1, a), Mathf.Lerp(h0, h1, b), .012f, .096f);
                    }
                }
                foreach (float border in new[] { z - half, z + half })
                {
                    // Long coping blocks visually tie the sloped approach into the scrolled bridge end.
                    float joinHeight = .046f;
                    CourseStone(stone[0], start, end, border-.045f, border+.045f,
                        h0+joinHeight, h1+joinHeight, .014f, .18f);
                }
            }
        }
        kit.Emit(root, "Stone bridge approach courses", Folder);
        Debug.Log("STARQUEST QUAY: one staggered granite paving layer and four matched stone bridge approaches.");
    }
}
