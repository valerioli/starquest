using UnityEngine;

namespace StarQuest
{
    // Bind to the tabletop copy of the city hatch by its imported mesh, not a second invented hatch location.
    internal sealed class MillHatchMount
    {
        internal Transform Dock { get; }
        internal Transform View { get; }
        internal Transform Hatch { get; }
        private readonly Transform flag;
        private readonly Light lamp;
        private readonly Pose originalHatchPose;
        private readonly Mesh bracket;
        private readonly Material bracketMaterial;

        private MillHatchMount(Transform dock, Transform view, Transform hatch, Transform flag, Light lamp,
            Pose originalHatchPose, Mesh bracket, Material bracketMaterial)
        {
            Dock = dock;
            View = view;
            Hatch = hatch;
            this.flag = flag;
            this.lamp = lamp;
            this.originalHatchPose = originalHatchPose;
            this.bracket = bracket;
            this.bracketMaterial = bracketMaterial;
        }

        internal static MillHatchMount Attach(Transform city, Transform miniature, Transform flag, Transform wedge)
        {
            var cityHatch = city.Find("RivetedServiceHatch");
            if (cityHatch == null || miniature == null)
                return null;
            var original = cityHatch.GetComponentInChildren<MeshFilter>(true);
            if (original == null || original.sharedMesh == null)
                return null;
            var model = FindCopy(miniature, original.sharedMesh);
            var endWall = FindServiceEnd(city, miniature);
            if (model == null || endWall == null)
                return null;

            Pose originalPose = new(model.transform.localPosition, model.transform.localRotation);
            Bounds meshBounds = model.sharedMesh.bounds;
            Bounds endBounds = endWall.bounds;
            Vector3 center = model.transform.TransformPoint(meshBounds.center);
            Vector3 oldNormal = Vector3.ProjectOnPlane(model.transform.right, Vector3.up).normalized;
            if (oldNormal.sqrMagnitude < .1f)
                return null;
            if (Vector3.Dot(oldNormal, center - miniature.position) < 0f)
                oldNormal = -oldNormal;

            // The city casting sits behind the terraces and overhead drive. Put its tabletop cover on the
            // authored service-end wall, along the same lateral line, so the exterior signal can be reached.
            Vector3 outward = endBounds.center.z >= miniature.position.z ? Vector3.forward : Vector3.back;
            float scale = miniature.lossyScale.y;
            float wallZ = outward.z > 0 ? endBounds.max.z : endBounds.min.z;
            Vector3 face = new(center.x, Mathf.Clamp(center.y, endBounds.min.y + .35f * scale, endBounds.max.y - .35f * scale), wallZ);
            float depth = Mathf.Abs(model.transform.lossyScale.x) * meshBounds.extents.x;
            model.transform.rotation = Quaternion.FromToRotation(oldNormal, outward) * model.transform.rotation;
            model.transform.position += face - model.transform.TransformPoint(meshBounds.center);

            var dock = new GameObject("External service hatch signal dock").transform;
            dock.SetParent(miniature, false);
            dock.SetPositionAndRotation(face + outward * (depth + .022f * scale), Quaternion.LookRotation(-outward, Vector3.up));

            flag.SetParent(dock, false);
            flag.localRotation = Quaternion.Euler(0, 90f, 0);
            flag.localScale = Vector3.one * .58f;
            wedge.SetParent(dock, false);
            wedge.SetLocalPositionAndRotation(new Vector3(.025f, -.085f, -.10f), Quaternion.Euler(0, 90f, 0));

            var holder = new MillBridgeLook.BevelMesh();
            holder.Block(new Vector3(-.32f, .045f, .012f), Quaternion.identity, new Vector3(.077f, .087f, .025f), .006f);
            holder.Block(new Vector3(-.32f, .048f, -.068f), Quaternion.identity, new Vector3(.036f, .034f, .145f), .005f);
            holder.Block(new Vector3(-.32f, .067f, -.109f), Quaternion.identity, new Vector3(.058f, .025f, .051f), .004f);
            var bracket = holder.Create("Riveted service-flag mount");
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(.41f, .25f, .11f) };
            material.SetFloat("_Metallic", .63f);
            material.SetFloat("_Smoothness", .37f);
            var cradle = new GameObject("Exterior flag mast bracket", typeof(MeshFilter), typeof(MeshRenderer));
            cradle.transform.SetParent(dock, false);
            cradle.GetComponent<MeshFilter>().sharedMesh = bracket;
            cradle.GetComponent<MeshRenderer>().sharedMaterial = material;

            var shot = new GameObject("Exterior inspection close-up").transform;
            shot.SetParent(dock, false);
            shot.localPosition = new Vector3(.10f, .47f, -1.14f);
            shot.localRotation = Quaternion.LookRotation(new Vector3(-.04f, .04f, -.025f) - shot.localPosition, Vector3.up);

            var bulb = new GameObject("Service face worklight", typeof(Light));
            bulb.transform.SetParent(dock, false);
            bulb.transform.localPosition = new Vector3(.22f, .23f, -.44f);
            var lamp = bulb.GetComponent<Light>();
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            lamp.color = new Color(1f, .89f, .76f);
            lamp.intensity = .67f;

            var mount = new MillHatchMount(dock, shot, model.transform, flag, lamp, originalPose, bracket, material);
            mount.SetRaised(false);
            return mount;
        }

        private static MeshFilter FindCopy(Transform miniature, Mesh mesh)
        {
            foreach (Transform part in miniature)
                if (part.TryGetComponent(out MeshFilter candidate) && candidate.sharedMesh == mesh)
                    return candidate;
            return null;
        }

        private static MeshRenderer FindServiceEnd(Transform city, Transform miniature)
        {
            var end = city.Find("Front service end");
            if (end == null)
                return null;
            foreach (var face in end.GetComponentsInChildren<MeshRenderer>(true))
                if (face.bounds.size.x > 25f && face.bounds.size.z < 1f && face.TryGetComponent(out MeshFilter source))
                {
                    var copy = FindCopy(miniature, source.sharedMesh);
                    if (copy != null && copy.TryGetComponent(out MeshRenderer renderer))
                        return renderer;
                }
            return null;
        }

        internal void RestoreAuthoredHatch() => Hatch.SetLocalPositionAndRotation(originalHatchPose.position, originalHatchPose.rotation);

        internal void ReleaseGraphics()
        {
            if (Application.isPlaying)
            {
                Object.Destroy(bracket);
                Object.Destroy(bracketMaterial);
            }
            else
            {
                Object.DestroyImmediate(bracket);
                Object.DestroyImmediate(bracketMaterial);
            }
        }

        internal void SetRaised(bool raised)
        {
            flag.localPosition = new Vector3(-.17f, raised ? .23f : .015f, -.11f);
            flag.gameObject.SetActive(raised);
            lamp.enabled = raised;
            lamp.range = 1.17f * Dock.lossyScale.y;
        }
    }
}
