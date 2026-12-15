using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarQuest
{
    // A small mouth insert for the painted toy faces, which do not have facial blend shapes.
    internal sealed class MillDialogueMouth
    {
        private static Mesh outline;
        private static Material material;
        private readonly Transform character;
        private Transform mouth;
        private bool attempted;
        private float unit;

        public MillDialogueMouth(Transform character) => this.character = character;

        public void SetShape(int viseme)
        {
            if (!character.gameObject.activeInHierarchy)
                return;
            if (viseme != 0 && !attempted)
            {
                attempted = true;
                Attach();
            }
            if (mouth == null)
                return;
            var pose = viseme switch
            {
                1 or 2 or 9 or 11 => new Vector2(.34f, .18f),  // open vowels
                3 or 7 or 8 or 10 => new Vector2(.25f, .18f),  // rounded vowels
                4 or 5 or 6 => new Vector2(.41f, .095f),      // spread vowels
                16 or 18 => new Vector2(.29f, .061f),         // lip and teeth consonants
                0 or 21 => Vector2.zero,                    // silence, P/B/M
                _ => new Vector2(.33f, .072f),
            };
            if (pose == Vector2.zero)
            {
                mouth.gameObject.SetActive(false);
                return;
            }
            var target = new Vector3(pose.x * unit, pose.y * unit, unit);
            mouth.localScale = mouth.gameObject.activeSelf
                ? Vector3.Lerp(mouth.localScale, target, 1 - Mathf.Exp(-30f * Time.unscaledDeltaTime)) : target;
            mouth.gameObject.SetActive(true);
        }

        private void Attach()
        {
            var skin = character.GetComponentInChildren<SkinnedMeshRenderer>();
            var bones = character.GetComponentsInChildren<Transform>();
            Transform Bone(string name) => Array.Find(bones, bone => bone.name == name);
            var head = Bone("Head");
            var left = Bone("Left_Eye");
            var right = Bone("Right_Eye");
            if (skin == null || head == null || left == null || right == null)
                return;

            Vector3 eyes = (left.position + right.position) * .5f;
            Vector3 across = right.position - left.position;
            float span = across.magnitude;
            if (span < 1e-4f)
                return;
            Vector3 up = Vector3.ProjectOnPlane(character.up, across).normalized;
            Vector3 front = Vector3.Cross(across.normalized, up).normalized;
            if (Vector3.Dot(front, character.forward) < 0)
                front = -front;
            float drop = Mathf.Clamp(Vector3.Dot(eyes - head.position, up) * .48f, span * .43f, span * .90f);
            bool photographer = character.name == "Photographer";
            if (photographer)
                drop += .45f * span; // Larger eye sockets on this character put the painted lips farther down.
            Vector3 center = eyes - up * drop;
            if (!FaceSurface(skin, center, front, span, out Vector3 lip) &&
                !FaceSurface(skin, center + up * span * .18f, front, span, out lip))
                lip = center + front * span * .28f;

            if (outline == null)
                outline = CreateOutline();
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
                if (shader == null)
                    return;
                material = new Material(shader) { name = "Painted mouth interior" };
                material.SetColor(material.HasProperty("_BaseColor") ? "_BaseColor" : "_Color", new Color(.072f, .025f, .027f));
                material.SetFloat("_Cull", (float)CullMode.Off);
            }
            var insert = new GameObject("Timed mouth shape", typeof(MeshFilter), typeof(MeshRenderer));
            mouth = insert.transform;
            mouth.SetParent(head, false);
            float lipOffset = photographer ? .26f : .065f;
            mouth.SetPositionAndRotation(lip + front * span * lipOffset, Quaternion.LookRotation(front, up));
            unit = head.InverseTransformVector(front * span).magnitude;
            insert.GetComponent<MeshFilter>().sharedMesh = outline;
            var renderer = insert.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            insert.SetActive(false);
        }

        private static bool FaceSurface(SkinnedMeshRenderer skin, Vector3 center, Vector3 front, float span, out Vector3 hit)
        {
            var baked = new Mesh();
            skin.BakeMesh(baked);
            var vertices = baked.vertices;
            var faces = baked.triangles;
            if (Application.isPlaying)
                UnityEngine.Object.Destroy(baked);
            else
                UnityEngine.Object.DestroyImmediate(baked);
            var worldOrigin = center + front * span * 1.5f;
            Vector3 origin = skin.transform.InverseTransformPoint(worldOrigin);
            Vector3 direction = skin.transform.InverseTransformVector(-front);
            float nearest = span * 2.8f;
            bool found = false;
            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3 a = vertices[faces[i]], b = vertices[faces[i + 1]] - a, c = vertices[faces[i + 2]] - a;
                Vector3 p = Vector3.Cross(direction, c);
                float determinant = Vector3.Dot(b, p);
                if (Mathf.Abs(determinant) < 1e-10f)
                    continue;
                Vector3 offset = origin - a;
                float u = Vector3.Dot(offset, p) / determinant;
                if (u < 0 || u > 1)
                    continue;
                Vector3 q = Vector3.Cross(offset, b);
                float v = Vector3.Dot(direction, q) / determinant;
                if (v < 0 || u + v > 1)
                    continue;
                float depth = Vector3.Dot(c, q) / determinant;
                if (depth > 0 && depth < nearest)
                {
                    nearest = depth;
                    found = true;
                }
            }
            hit = worldOrigin - front * nearest;
            return found;
        }

        private static Mesh CreateOutline()
        {
            const int sides = 18;
            var vertices = new Vector3[sides + 1];
            var faces = new int[sides * 3];
            for (int i = 0; i < sides; i++)
            {
                float angle = i * (2 * Mathf.PI / sides);
                vertices[i + 1] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0);
                faces[i * 3 + 1] = i + 1;
                faces[i * 3 + 2] = (i + 1) % sides + 1;
            }
            var mesh = new Mesh { name = "Painted mouth outline", vertices = vertices, triangles = faces };
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
