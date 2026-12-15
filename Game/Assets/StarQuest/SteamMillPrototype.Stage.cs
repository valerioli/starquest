using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace StarQuest
{
    public sealed partial class SteamMillPrototype
    {
        private static readonly Color Parchment = new(1f, 0.88f, 0.66f);
        private static readonly Color Cream = new(0.94f, 0.90f, 0.78f);
        private static readonly Color Gold = new(0.97f, 0.69f, 0.31f);
        private readonly List<(Transform Head, Quaternion NeutralRotation, Vector3 Forward)> residents = new();
        private readonly List<Material> materials = new();
        private readonly List<Transform> meteors = new();
        private readonly List<Vector3> meteorVelocity = new();
        private Quaternion flywheelAtRest;
        private Material amber, teal, stone, iron, paper, copper, pale, glow;
        private Vector3 showerOrigin;

        private void BuildTabletop()
        {
            amber = MakeMaterial("Honeyed wood", new Color(0.46f, 0.24f, 0.105f), 0.06f, 0.35f);
            teal = MakeMaterial("Deep enamel", new Color(0.11f, 0.32f, 0.32f), 0.21f, 0.42f);
            stone = MakeMaterial("Sandstone", new Color(0.56f, 0.46f, 0.33f), 0f, 0.22f);
            iron = MakeMaterial("Blue cast iron", new Color(0.11f, 0.19f, 0.22f), 0.34f, 0.4f);
            paper = MakeMaterial("Sticky note", Parchment, 0f, 0.13f);
            copper = MakeMaterial("Patinated copper", new Color(0.65f, 0.30f, 0.17f), 0.30f, 0.29f);
            pale = MakeMaterial("Cream canvas", Cream, 0f, 0.22f);
            glow = MakeMaterial("Amber signal", Gold, 0f, 0.36f);
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", Gold * 0.65f);
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.080f, 0.147f, 0.185f);
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.38f, 0.49f, 0.60f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.021f;
            RenderSettings.fogColor = view.backgroundColor;

            StageLight("Window light", new Color(1f, 0.82f, 0.61f), 2.15f, new Vector3(43, -29, 0), true);
            StageLight("Cool fill", new Color(0.47f, 0.71f, 1f), 0.85f, new Vector3(29, 127, 0), false);

            Shape(world, "Display table", PrimitiveType.Cube, new Vector3(0, -2.98f, 0), new Vector3(13, 0.44f, 8.3f), amber);
            Shape(world, "Brass inlay", PrimitiveType.Cube, new Vector3(0, -2.73f, 0), new Vector3(12.65f, 0.065f, 7.96f), copper);
            Shape(world, "Teal base", PrimitiveType.Cube, new Vector3(0, -2.66f, 0), new Vector3(12.48f, 0.105f, 7.83f), teal);
            Shape(world, "Front terrace", PrimitiveType.Cube, new Vector3(0.5f, -1.51f, -3.04f), new Vector3(10.6f, 2.51f, 1.45f), stone);
            Shape(world, "Left crossing pier", PrimitiveType.Cube, new Vector3(-3.62f, -0.41f, -2.43f), new Vector3(1.83f, 1.27f, 0.81f), stone);
            Shape(world, "Right crossing pier", PrimitiveType.Cube, new Vector3(-0.60f, -0.41f, -2.43f), new Vector3(1.85f, 1.27f, 0.81f), stone);
            Shape(world, "Right mill promenade", PrimitiveType.Cube, new Vector3(1.79f, -0.41f, -2.43f), new Vector3(2.93f, 1.27f, 0.81f), stone);
            AddCityBackdrop();

            for (int row = 0; row < 4; row++)
            {
                for (int brick = 0; brick < 20; brick++)
                {
                    float x = -4.44f + 0.51f * brick + 0.17f * (row % 2);
                    var shade = (brick + row * 3) % 7 == 0 ? copper : stone;
                    Shape(world, "Terrace face block", PrimitiveType.Cube, new Vector3(x, -0.48f - row * 0.48f, -3.78f),
                        new Vector3(0.49f, 0.445f, 0.047f), shade);
                }
            }

            var engine = Instantiate(engineModel, world);
            engine.name = "La Esperanza exterior study";
            Transform cylinder = null;
            Transform walkingBeam = null;
            foreach (var child in engine.GetComponentsInChildren<Transform>())
            {
                switch (child.name)
                {
                    case "Flywheel":
                        flywheel = child;
                        flywheelAtRest = child.localRotation;
                        break;
                    case "Cylinder casting":
                        cylinder = child;
                        break;
                    case "Walking_Beam":
                        walkingBeam = child;
                        break;
                }
            }
            // Orient the FBX so the cylinder is on the left in the measured side elevation.
            if (world.InverseTransformPoint(flywheel.position).x < world.InverseTransformPoint(cylinder.position).x)
                engine.transform.Rotate(0f, 180f, 0f, Space.World);
            BuildMillTerrace();
            foreach (var renderer in engine.GetComponentsInChildren<MeshRenderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string name = slots[i] != null ? slots[i].name : "";
                    slots[i] = name.Contains("bronze") ? copper : name.Contains("steel") ? pale :
                        name.Contains("moulding") || name.Contains("teal") ? teal : iron;
                }
                renderer.sharedMaterials = slots;
            }

            note = Shape(world, "Folded note", PrimitiveType.Cube, bridgeDock + Vector3.up * 0.09f, new Vector3(1.3f, 0.045f, 0.84f), paper);
            var noteFold = Shape(note, "Folded corner", PrimitiveType.Cube, new Vector3(0.34f, 0.82f, 0.28f), new Vector3(0.22f, 0.65f, 0.24f), glow);
            noteFold.localRotation = Quaternion.Euler(0, 20, 0);
            for (int i = 0; i < 3; i++)
                Shape(note, "Pencil line", PrimitiveType.Cube, new Vector3(-0.11f, 0.63f, -0.19f + i * 0.16f), new Vector3(0.32f + i * 0.045f, 0.15f, 0.023f), copper);
            bridge = Group(world, "Missing bridge span", bridgeLoose);
            if (AddTripoModel(bridge, "BridgeSpan", 1.36f, new Vector3(1.36f, 0.137f, 0.72f)) == null)
            {
                for (int i = 0; i < 8; i++)
                    Shape(bridge, "Bridge plank", PrimitiveType.Cube, new Vector3(-0.59f + i * 0.168f, 0, 0), new Vector3(0.16f, 0.078f, 0.71f), i == 0 || i == 7 ? glow : amber);
                for (int side = -1; side <= 1; side += 2)
                    Shape(bridge, "Bridge stringer", PrimitiveType.Cube, new Vector3(0, -0.06f, side * 0.23f), new Vector3(1.36f, 0.068f, 0.077f), iron);
            }

            for (int i = 0; i < 9; i++)
            {
                float x = i < 4 ? -3.94f + i * 0.32f : -0.95f + (i - 4) * 0.73f;
                var position = new Vector3(x, 0.215f, -2.40f + (i % 2) * 0.25f);
                if (i != 2 || !AddMechanic(position))
                    Resident(position, i);
            }

            cylinderMarker = Marker("Cylinder marker", world.InverseTransformPoint(cylinder.position) + new Vector3(0f, 0.1f, -0.34f));
            beamMarker = Marker("Beam pivot marker", world.InverseTransformPoint(walkingBeam.position) + new Vector3(0f, 0.08f, -0.25f));
            wheelMarker = Marker("Flywheel marker", world.InverseTransformPoint(flywheel.position) + new Vector3(1.72f, 1.95f, -0.22f));

            asteroid = Group(world, "Asteroid", Vector3.zero);
            if (AddTripoModel(asteroid, "Asteroid", 1.40f) != null)
                return;
            for (int i = 0; i < 9; i++)
            {
                float orbit = 2.4f * i;
                var offset = new Vector3(Mathf.Cos(orbit), Mathf.Sin(orbit), Mathf.Sin(i * 4.12f)) * (i == 0 ? 0f : 0.27f);
                var rock = Shape(asteroid, "Asteroid rock", PrimitiveType.Sphere, offset, new Vector3(0.95f, 0.84f, 0.73f) * (i == 0 ? 1.2f : 0.69f),
                    i == 2 || i == 4 ? copper : iron);
                rock.localRotation = Quaternion.Euler(i * 15.4f, i * 21.4f, i * 35.6f);
            }
        }

        private void BuildMillTerrace()
        {
            var terrace = new Bounds(new Vector3(-0.3f, -1.51f, -0.49f), new Vector3(7.60f, 2.51f, 2.93f));
            Vector3 axle = world.InverseTransformPoint(flywheel.position);
            float radius = 0f;
            float halfDepth = 0f;
            foreach (var renderer in flywheel.GetComponentsInChildren<MeshRenderer>())
            {
                Bounds mesh = renderer.localBounds;
                Matrix4x4 toStage = world.worldToLocalMatrix * renderer.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = new Vector3((corner & 1) == 0 ? mesh.min.x : mesh.max.x,
                        (corner & 2) == 0 ? mesh.min.y : mesh.max.y,
                        (corner & 4) == 0 ? mesh.min.z : mesh.max.z);
                    Vector3 offset = toStage.MultiplyPoint3x4(point) - axle;
                    radius = Mathf.Max(radius, Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y)));
                    halfDepth = Mathf.Max(halfDepth, Mathf.Abs(offset.z));
                }
            }

            const float clearance = 0.08f;
            float left = Mathf.Max(terrace.min.x, axle.x - radius - clearance);
            float right = Mathf.Min(terrace.max.x, axle.x + radius + clearance);
            float near = Mathf.Max(terrace.min.z, axle.z - halfDepth - clearance);
            float far = Mathf.Min(terrace.max.z, axle.z + halfDepth + clearance);

            // Open the pit toward the nearest terrace edge so the lower rim is visible from the canal.
            if (axle.z < terrace.center.z)
                near = terrace.min.z;
            else
                far = terrace.max.z;

            AddSection("Mill foundation", terrace.min.x, terrace.max.x, terrace.min.z, near);
            AddSection("Mill foundation", terrace.min.x, terrace.max.x, far, terrace.max.z);
            AddSection("Left wheel pit wall", terrace.min.x, left, near, far);
            AddSection("Right wheel pit wall", right, terrace.max.x, near, far);

            void AddSection(string name, float x0, float x1, float z0, float z1)
            {
                if (x1 <= x0 || z1 <= z0)
                    return;
                Shape(world, name, PrimitiveType.Cube,
                    new Vector3((x0 + x1) * 0.5f, terrace.center.y, (z0 + z1) * 0.5f),
                    new Vector3(x1 - x0, terrace.size.y, z1 - z0), stone);
            }
        }

        private void AddCityBackdrop()
        {
            var prefab = Resources.Load<GameObject>("CityBackdrop/MillCityBackdrop");
            if (prefab == null)
                return;

            var backdrop = Instantiate(prefab, world);
            backdrop.name = "Outer mill city";

            var mappedMaterials = new Dictionary<Material, Material>();
            foreach (var renderer in backdrop.GetComponentsInChildren<MeshRenderer>())
            {
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;

                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var source = slots[i];
                    if (source == null)
                        continue;
                    if (!mappedMaterials.TryGetValue(source, out var mapped))
                    {
                        Color color = source.HasProperty("_BaseColor")
                            ? source.GetColor("_BaseColor")
                            : source.HasProperty("_Color") ? source.GetColor("_Color") : stone.color;
                        mapped = MakeMaterial(source.name, color, 0f, 0.23f);
                        if (source.name == "Amber glass")
                        {
                            mapped.EnableKeyword("_EMISSION");
                            mapped.SetColor("_EmissionColor", color * 0.75f);
                        }
                        mappedMaterials.Add(source, mapped);
                    }
                    slots[i] = mapped;
                }
                renderer.sharedMaterials = slots;
            }
        }

        private static Transform AddTripoModel(Transform parent, string name, float scaleTo, Vector3? bridgeSize = null, bool standOnGround = false)
        {
            var prefab = Resources.Load<GameObject>($"StarQuestTripo/{name}/{name}");
            if (prefab == null)
                return null;

            var fit = Group(parent, "Tripo " + name, Vector3.zero);
            var model = Instantiate(prefab, fit);
            var renderers = model.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                Destroy(fit.gameObject);
                return null;
            }

            Bounds bounds = CombinedBounds(renderers);
            if (bridgeSize.HasValue && bounds.size.z > bounds.size.x)
            {
                fit.localRotation = Quaternion.Euler(0f, 90f, 0f);
                bounds = CombinedBounds(renderers);
            }
            if (Mathf.Min(bounds.size.x, bounds.size.y, bounds.size.z) < 0.00001f)
            {
                Destroy(fit.gameObject);
                return null;
            }

            // A separate parent preserves world-axis fit after an import needs a quarter turn.
            var sizeRoot = Group(parent, name + " fit", Vector3.zero);
            fit.SetParent(sizeRoot, false);
            var center = bounds.center;
            if (standOnGround)
                center.y = bounds.min.y;
            fit.localPosition -= parent.InverseTransformPoint(center);
            if (bridgeSize is Vector3 size)
                sizeRoot.localScale = new Vector3(size.x / bounds.size.x, size.y / bounds.size.y, size.z / bounds.size.z);
            else
                sizeRoot.localScale = Vector3.one * (scaleTo / (standOnGround ? bounds.size.y : Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z)));
            return sizeRoot;
        }

        private static Bounds CombinedBounds(Renderer[] renderers)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        private bool AddMechanic(Vector3 position)
        {
            var figure = Group(world, "Mill mechanic", position);
            var model = AddTripoModel(figure, "MillMechanicRig", 0.37f, standOnGround: true);
            if (model != null)
            {
                Transform head = null, left = null, right = null;
                foreach (var joint in model.GetComponentsInChildren<Transform>())
                {
                    switch (joint.name)
                    {
                        case "Head": head = joint; break;
                        case "Left_Shoulder": left = joint; break;
                        case "Right_Shoulder": right = joint; break;
                    }
                }
                if (head != null)
                {
                    if (left != null && right != null)
                    {
                        var facing = Vector3.Cross(right.position - left.position, Vector3.up);
                        if (facing.sqrMagnitude > 0.00001f)
                            figure.Rotate(0, Vector3.SignedAngle(facing, Vector3.back, Vector3.up), 0);
                    }
                    residents.Add((head, head.localRotation, head.parent.InverseTransformDirection(Vector3.back)));
                    return true;
                }
            }
            Destroy(figure.gameObject);
            return false;
        }

        private void Resident(Vector3 position, int i)
        {
            var figure = Group(world, "Mill resident", position);
            figure.localRotation = Quaternion.Euler(0, -8 + i * 11 % 54, 0);
            var garment = i % 3 == 0 ? copper : i % 3 == 1 ? teal : pale;
            for (int side = -1; side <= 1; side += 2)
            {
                Shape(figure, "Boot", PrimitiveType.Cube, new Vector3(side * 0.044f, 0.028f, 0.017f), new Vector3(0.06f, 0.061f, 0.115f), iron);
                Shape(figure, "Arm", PrimitiveType.Capsule, new Vector3(side * 0.085f, 0.14f, 0), new Vector3(0.044f, 0.083f, 0.048f), garment)
                    .localRotation = Quaternion.Euler(11f, 0, side * 16f);
            }
            Shape(figure, "Coat", PrimitiveType.Capsule, new Vector3(0, 0.13f, 0), new Vector3(0.15f, 0.101f, 0.115f), garment);
            var head = Group(figure, "Head pivot", new Vector3(0, 0.233f, 0.01f));
            Shape(head, "Face", PrimitiveType.Sphere, new Vector3(0, 0.045f, 0), new Vector3(0.118f, 0.13f, 0.112f), paper);
            Shape(head, "Nose", PrimitiveType.Sphere, new Vector3(0, 0.035f, 0.05f), Vector3.one * 0.039f, paper);
            Shape(head, "Cap brim", PrimitiveType.Cylinder, new Vector3(0, 0.090f, 0.004f), new Vector3(0.163f, 0.009f, 0.153f), iron);
            Shape(head, "Cap", PrimitiveType.Cylinder, new Vector3(0, 0.116f, 0), new Vector3(0.109f, 0.024f + i % 3 * 0.007f, 0.109f), garment);
            residents.Add((head, head.localRotation, Vector3.forward));
        }

        private Transform Marker(string name, Vector3 location)
        {
            var marker = Group(world, name, location);
            Shape(marker, "Signal diamond", PrimitiveType.Cube, Vector3.zero, Vector3.one * 0.14f, glow)
                .localRotation = Quaternion.Euler(23f, 17f, 45f);
            return marker;
        }

        private void BeginShower()
        {
            showerOrigin = asteroid.localPosition;
            var random = new System.Random(1861);
            for (int i = 0; i < 37; i++)
            {
                var meteor = Shape(world, "Meteor streak", PrimitiveType.Sphere, showerOrigin,
                    new Vector3(0.04f, 0.04f, 0.4f), i % 3 == 0 ? paper : glow);
                Vector3 velocity = new((float)random.NextDouble() * 20f - 10f,
                    (float)random.NextDouble() * 5f - 1.15f, (float)random.NextDouble() * 4f - 1.65f);
                meteorVelocity.Add(velocity);
                meteors.Add(meteor);
            }
        }

        private void UpdateShower()
        {
            for (int i = 0; i < meteors.Count; i++)
            {
                float age = beatTime - i * 0.025f;
                var streak = meteors[i];
                streak.gameObject.SetActive(age >= 0f && age < 3.6f);
                if (!streak.gameObject.activeSelf)
                    continue;
                var velocity = meteorVelocity[i];
                streak.localPosition = showerOrigin + velocity * age + Vector3.down * (age * age * 1.33f);
                streak.localRotation = Quaternion.LookRotation(velocity + Vector3.down * (age * 2.66f));
                float fade = 1f - Mathf.SmoothStep(0.78f, 1f, Mathf.Clamp01(age / 3.6f));
                streak.localScale = new Vector3(0.108f * fade, 0.108f * fade, Mathf.Lerp(0.93f, 2.22f, age / 3.6f) * fade);
            }
        }

        private void ClearShower()
        {
            foreach (var meteor in meteors)
                Destroy(meteor.gameObject);
            meteors.Clear();
            meteorVelocity.Clear();
        }

        private void StageLight(string name, Color color, float intensity, Vector3 rotation, bool shadows)
        {
            var fixture = new GameObject(name);
            fixture.transform.SetParent(transform, false);
            fixture.transform.rotation = Quaternion.Euler(rotation);
            var light = fixture.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        }

        private Material MakeMaterial(string name, Color color, float metallic, float smoothness)
        {
            var material = new Material(litShader) { name = name, enableInstancing = true };
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            materials.Add(material);
            return material;
        }

        private static Transform Group(Transform parent, string name, Vector3 position)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = position;
            return group;
        }

        private Transform Shape(Transform parent, string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }

        private void OnDestroy()
        {
            foreach (var material in materials)
                Destroy(material);
        }
    }
}
