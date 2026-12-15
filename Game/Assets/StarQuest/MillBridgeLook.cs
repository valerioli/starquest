using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarQuest
{
    internal sealed class MillBridgeLook : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly Color Brass = new(.62f, .37f, .15f);
        private static readonly Color Amber = new(1f, .62f, .29f);
        private static readonly Color Turquoise = new(.34f, .97f, .79f);

        private readonly List<Mesh> meshes = new();
        private readonly List<Material> materials = new();
        private MaterialPropertyBlock signalProperties;
        private MeshRenderer leftSignal, rightSignal;
        private LineRenderer pickupHint;
        private readonly Vector3[] pickupPoints = new Vector3[4];
        private Light fittingLamp;
        private GameObject inspectionPlate;
        private MillBridgeFit.Phase phase;
        private int progressLevel;

        internal static MillBridgeLook Attach(Transform seat, GameObject guide, Transform inspection = null)
        {
            if (seat == null || guide == null || !guide.transform.IsChildOf(seat))
                return null;
            if (guide.TryGetComponent(out MillBridgeLook existing))
                return existing;

            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null)
                return null;

            var look = guide.AddComponent<MillBridgeLook>();
            look.Build(lit, inspection);
            return look;
        }

        private void Build(Shader lit, Transform inspection)
        {
            Material iron = Surface(lit, "Oxidised fitting iron", new Color(.12f, .16f, .18f), .65f, .29f);
            Material brass = Surface(lit, "Machined bridge brass", Brass, .82f, .61f);
            Material signal = Surface(lit, "Bridge fitting light", Amber, 0f, .36f, Amber * .9f);
            var ironwork = new BevelMesh();
            var edgework = new BevelMesh();
            var leftLights = new BevelMesh();
            var rightLights = new BevelMesh();

            foreach (Transform oldSeat in transform)
            {
                if (oldSeat.name != "Lit bridge seat" || !oldSeat.TryGetComponent(out MeshRenderer marker))
                    continue;

                Vector3 position = oldSeat.localPosition;
                Quaternion rotation = oldSeat.localRotation;
                var lightwork = position.x < 0 ? leftLights : rightLights;
                float length = oldSeat.localScale.z;
                Vector3 Along(float x, float y, float z) => position + rotation * new Vector3(x, y, z);
                ironwork.Block(Along(0, -.015f, 0), rotation, new Vector3(.043f, .026f, length + .045f), .007f);
                edgework.Block(Along(-.016f, -.005f, 0), rotation, new Vector3(.007f, .009f, length + .008f), .002f);
                edgework.Block(Along(.016f, -.005f, 0), rotation, new Vector3(.007f, .009f, length + .008f), .002f);

                for (int end = -1; end <= 1; end += 2)
                {
                    float z = end * (length * .5f - .018f);
                    edgework.Block(Along(0, .001f, z + end * .027f), rotation, new Vector3(.034f, .013f, .025f), .004f);
                    lightwork.Block(Along(0, .003f, z), rotation, new Vector3(.015f, .008f, .018f), .002f);
                }
                lightwork.Block(Along(0, -.004f, 0), rotation, new Vector3(.007f, .007f, length * .64f), .0015f);
                marker.enabled = false;
            }

            AddMesh(transform, "Recessed iron sockets", iron, ironwork);
            AddMesh(transform, "Beveled brass edges and end stops", brass, edgework);
            leftSignal = AddMesh(transform, "Left fitting line", signal, leftLights);
            rightSignal = AddMesh(transform, "Right fitting line", signal, rightLights);
            fittingLamp = GetComponentInChildren<Light>(true);
            if (fittingLamp != null)
            {
                fittingLamp.shadows = LightShadows.None;
                fittingLamp.intensity = 1.35f;
                fittingLamp.color = new Color(1f, .81f, .57f);
            }

            if (inspection != null)
                BuildInspectionPlate(inspection, iron, brass, signal);
        }

        private void BuildInspectionPlate(Transform inspection, Material iron, Material brass, Material signal)
        {
            inspectionPlate = new GameObject("Bridge inspection landing marker");
            var root = inspectionPlate.transform;
            root.SetPositionAndRotation(inspection.position, Quaternion.Euler(0f, inspection.eulerAngles.y, 0f));
            root.SetParent(inspection, true);

            var basePlate = new BevelMesh();
            var edge = new BevelMesh();
            var mark = new BevelMesh();
            basePlate.Block(Vector3.up * .016f, Quaternion.identity, new Vector3(.54f, .016f, .38f), .007f);
            for (int side = -1; side <= 1; side += 2)
            {
                edge.Block(new Vector3(side * .233f, .025f, 0f), Quaternion.identity, new Vector3(.036f, .011f, .32f), .004f);
                for (int end = -1; end <= 1; end += 2)
                    edge.Block(new Vector3(side * .203f, .027f, end * .139f), Quaternion.identity,
                        new Vector3(.065f, .012f, .034f), .004f);
                mark.Block(new Vector3(side * .094f, .028f, 0f), Quaternion.identity, new Vector3(.024f, .008f, .21f), .003f);
            }
            AddMesh(root, "Inset inspection plate", iron, basePlate);
            AddMesh(root, "Inspection plate corner brackets", brass, edge);
            AddMesh(root, "Twin inspection markers", signal, mark);
        }

        internal void SetReady(bool canSeat)
            => SetPhase(canSeat ? MillBridgeFit.Phase.Ready : MillBridgeFit.Phase.Carrying, canSeat ? 1f : 0f);

        internal void SetOpeningGap(bool missing)
        {
            if (rightSignal != null)
                rightSignal.enabled = !missing;
            if (fittingLamp != null)
                fittingLamp.enabled = !missing;
        }

        internal void SetPhase(MillBridgeFit.Phase next, float progress)
        {
            int level = Mathf.RoundToInt(Mathf.Clamp01(progress) * 16f);
            if (phase == next && progressLevel == level)
                return;
            phase = next;
            progressLevel = level;
            bool left = phase != MillBridgeFit.Phase.Carrying;
            bool right = phase == MillBridgeFit.Phase.Ready;
            SetSignal(leftSignal, left ? Turquoise : Amber, left ? 1.3f : .9f);
            SetSignal(rightSignal, right ? Turquoise : Amber, right ? 1.3f : .9f + level * .06f);
        }

        private void SetSignal(MeshRenderer signal, Color color, float emission)
        {
            if (signal == null)
                return;
            signalProperties ??= new MaterialPropertyBlock();
            signalProperties.SetColor(BaseColor, color);
            signalProperties.SetColor(EmissionColor, color * emission);
            signal.SetPropertyBlock(signalProperties);
        }

        internal void SetPickupHint(Bounds bounds, bool shown)
        {
            if (!shown)
            {
                if (pickupHint != null) pickupHint.enabled = false;
                return;
            }
            if (pickupHint == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                    return;
                var marker = new GameObject("Bridge pinch proximity guide");
                marker.transform.SetParent(transform, false);
                pickupHint = marker.AddComponent<LineRenderer>();
                pickupHint.sharedMaterial = Surface(shader, "Near bridge pickup", Amber, 0, .4f, Amber * 1.4f);
                pickupHint.positionCount = pickupPoints.Length;
                pickupHint.loop = true;
                pickupHint.widthMultiplier = .003f;
                pickupHint.shadowCastingMode = ShadowCastingMode.Off;
                pickupHint.receiveShadows = false;
            }
            Vector3 min = bounds.min - Vector3.one * .008f;
            Vector3 max = bounds.max + Vector3.one * .008f;
            pickupPoints[0] = new Vector3(min.x, max.y, min.z);
            pickupPoints[1] = new Vector3(max.x, max.y, min.z);
            pickupPoints[2] = new Vector3(max.x, max.y, max.z);
            pickupPoints[3] = new Vector3(min.x, max.y, max.z);
            pickupHint.SetPositions(pickupPoints);
            pickupHint.enabled = true;
        }

        private Material Surface(Shader lit, string label, Color color, float metallic, float smoothness, Color? emission = null)
        {
            var material = new Material(lit) { name = label };
            material.SetColor(BaseColor, color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor(EmissionColor, emission.Value);
            }
            materials.Add(material);
            return material;
        }

        private MeshRenderer AddMesh(Transform parent, string label, Material material, BevelMesh geometry)
        {
            Mesh mesh = geometry.Create(label);
            if (mesh == null)
                return null;
            meshes.Add(mesh);
            var group = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            group.layer = parent.gameObject.layer;
            group.transform.SetParent(parent, false);
            group.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = group.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            return renderer;
        }

        private void OnDisable()
        {
            SetReady(false);
            SetPickupHint(default, false);
        }

        private void OnDestroy()
        {
            if (inspectionPlate != null)
                Destroy(inspectionPlate);
            foreach (Mesh mesh in meshes)
                Destroy(mesh);
            foreach (Material material in materials)
                Destroy(material);
        }

        // Combine all the pieces of each finish into a single mesh. Chamfer faces keep a separate normal
        // so the existing lighting catches the machined edges from both eyes.
        internal sealed class BevelMesh
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<int> triangles = new();

            internal void Block(Vector3 center, Quaternion rotation, Vector3 size, float maxBevel)
            {
                Vector3 half = size * .5f;
                float bevel = Mathf.Min(maxBevel, half.x * .4f, half.y * .45f, half.z * .4f);
                Vector3[] bottom = Ring(-half.y, 0f);
                Vector3[] shoulder = Ring(half.y - bevel, 0f);
                Vector3[] top = Ring(half.y, bevel * .7f);
                for (int i = 0; i < top.Length; i++)
                {
                    int next = (i + 1) % top.Length;
                    Quad(bottom[i], bottom[next], shoulder[next], shoulder[i]);
                    Quad(shoulder[i], shoulder[next], top[next], top[i]);
                    Triangle(center + rotation * (Vector3.up * half.y), top[i], top[next]);
                    Triangle(center - rotation * (Vector3.up * half.y), bottom[next], bottom[i]);
                }

                Vector3[] Ring(float y, float inset)
                {
                    float x = half.x - inset, z = half.z - inset;
                    return new[]
                    {
                        Point(-x + bevel, -z), Point(-x, -z + bevel), Point(-x, z - bevel), Point(-x + bevel, z),
                        Point(x - bevel, z), Point(x, z - bevel), Point(x, -z + bevel), Point(x - bevel, -z),
                    };
                    Vector3 Point(float a, float b) => center + rotation * new Vector3(a, y, b);
                }
            }

            private void Triangle(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = vertices.Count;
                vertices.Add(a);
                vertices.Add(b);
                vertices.Add(c);
                triangles.Add(i);
                triangles.Add(i + 1);
                triangles.Add(i + 2);
            }

            private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Triangle(a, b, c);
                Triangle(a, c, d);
            }

            internal Mesh Create(string label)
            {
                if (vertices.Count == 0)
                    return null;
                var mesh = new Mesh { name = label };
                mesh.SetVertices(vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }
    }
}
