using System;
using System.Collections.Generic;
using System.Linq;
using StarQuest;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Picture and atmosphere for the three worlds, matched to the approved targets: warm lamplit tabletop under a soft
// workshop key; cool high windows, light shafts, drifting dust, warm practicals and wet reflections in the city;
// a sunlit Earth limb in orbit. Gameplay geometry, collision and anchors are not touched.
internal static class MillLook
{
    private const string Folder = "Assets/StarQuest/GeneratedInterior/StoryModels";

    public static void Apply(GameObject table, GameObject city, GameObject space, Camera view, MillInteriorStory story,
        MillInteriorWalkthrough walker, Transform[] parts, Func<float, float, float, Vector3> plan, Transform miniature,
        Vector3 miniatureCenter, float miniatureScale, GameObject bridgeFitting)
    {
        Transform Find(string name) => parts.Single(part => part.name == name);
        view.GetUniversalAdditionalCameraData().renderPostProcessing = true;

        // ---- Per-world grading ----
        Grade(table, "Tabletop", focus: true, bloom: .6f, threshold: .95f, exposure: .55f, contrast: 14, saturation: 8,
            temperature: 7, vignette: .3f, shadows: new Color(.92f, .97f, 1.05f), highlights: new Color(1.06f, .98f, .9f));
        Grade(city, "City", bloom: .33f, threshold: 1.08f, exposure: .72f, contrast: 7, saturation: 3, neutral: true,
            temperature: 4, vignette: .15f, shadows: new Color(.96f, .99f, 1.06f), highlights: new Color(1.06f, 1.02f, .92f));
        Grade(space, "Orbit", bloom: 1.1f, threshold: .8f, exposure: .1f, contrast: 18, saturation: 12,
            temperature: -4, vignette: .38f, shadows: new Color(.92f, .96f, 1.1f), highlights: new Color(1.05f, 1f, .95f));

        // ---- Per-world light and ambient ----
        foreach (var name in new[] { "High window light", "Warm workshop bounce" })
        {
            var light = GameObject.Find(name);
            if (light == null)
                throw new BuildFailedException($"Missing city light {name}.");
            light.transform.SetParent(city.transform, true);
        }
        var key = Sun(table.transform, "Workshop key lamp", new Color(1f, .87f, .72f), 2.1f, Quaternion.Euler(42, -165, 0), true);
        key.shadowStrength = .82f;
        Sun(table.transform, "Window sky fill", new Color(.58f, .68f, .9f), .55f, Quaternion.Euler(28, 60, 0), false);
        var rock = new Vector3(.38f, 1f, 9.25f);
        var sunDirection = new Vector3(-.86f, -.22f, -.46f).normalized;   // the way the sunlight travels
        foreach (var (label, offset, colour, power, range) in new[]
        {
            ("Asteroid sun rim", -sunDirection * 2.4f + Vector3.up * .4f, new Color(1f, .86f, .66f), 11f, 4.2f),
            ("Asteroid fill", new Vector3(-.6f, .5f, -2.4f), new Color(.45f, .6f, 1f), 1.6f, 3.6f),
        })
        {
            var point = new GameObject(label, typeof(Light)).GetComponent<Light>();
            point.transform.SetParent(space.transform, false);
            point.transform.localPosition = rock + offset;
            point.type = LightType.Point;
            point.color = colour;
            point.intensity = power;
            point.range = range;
            point.shadows = LightShadows.None;
        }
        Sun(space.transform, "Earthshine", new Color(.35f, .55f, 1f), 1.15f, Quaternion.Euler(-35, 160, 0), false);
        Sun(space.transform, "Sun", new Color(1f, .96f, .9f), 2.2f, Quaternion.LookRotation(sunDirection), false);
        var glareMaterial = Glow("Sun glare", MillTextures.Dot("Dot"), new Color(1f, .93f, .8f), 5f, true, 0, 0);
        var haloMaterial = Glow("Sun halo", MillTextures.Dot("Dot"), new Color(1f, .78f, .5f), .45f, true, 0, 0);
        foreach (var (label, size, material) in new[] { ("Sun disc", 7f, glareMaterial), ("Sun halo", 46f, haloMaterial) })
        {
            var sprite = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(sprite.GetComponent<Collider>());
            sprite.name = label;
            sprite.transform.SetParent(space.transform, false);
            sprite.transform.localPosition = -sunDirection * 120f;
            sprite.transform.localScale = Vector3.one * size;
            var renderer = sprite.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            sprite.AddComponent<MillSpaceMotion>().Configure(Vector3.up, 0, true);
        }
        Mood(table, new Color(.58f, .6f, .68f), new Color(.46f, .39f, .33f), new Color(.22f, .15f, .1f), RenderSettings.fogColor, .017f, 32);
        // The dark iron shell and brass need something to reflect: a probe baked over the tabletop only.
        var tableProbe = new GameObject("Tabletop reflection probe", typeof(ReflectionProbe)).GetComponent<ReflectionProbe>();
        tableProbe.transform.SetParent(table.transform, false);
        tableProbe.transform.localPosition = new Vector3(0, 3, 0);
        tableProbe.size = new Vector3(24, 10, 18);
        tableProbe.mode = ReflectionProbeMode.Custom;
        tableProbe.resolution = 256;
        tableProbe.farClipPlane = 30;
        tableProbe.intensity = 1.1f;
        city.SetActive(false); space.SetActive(false);
        const string tableCube = "Assets/StarQuest/GeneratedInterior/Materials/Tabletop-Reflection.exr";
        if (!Lightmapping.BakeReflectionProbe(tableProbe, tableCube))
            throw new BuildFailedException("Could not bake the tabletop reflection probe.");
        city.SetActive(true); space.SetActive(true);
        AssetDatabase.ImportAsset(tableCube);
        tableProbe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(tableCube);
        Mood(city, new Color(.67f, .73f, .82f), new Color(.69f, .63f, .55f), new Color(.49f, .42f, .34f),
            new Color(.26f, .32f, .40f), .0095f, 42);
        var sky = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/City daylight sky.mat");
        if (sky == null)
        {
            sky = new Material(Shader.Find("Skybox/Procedural")) { name = "City daylight sky" };
            AssetDatabase.CreateAsset(sky, $"{Folder}/City daylight sky.mat");
        }
        sky.SetColor("_SkyTint", new Color(.58f, .66f, .78f));
        sky.SetColor("_GroundColor", new Color(.3f, .26f, .22f));
        sky.SetFloat("_Exposure", 1.05f);
        sky.SetFloat("_AtmosphereThickness", .8f);
        sky.SetFloat("_SunSize", .03f);
        EditorUtility.SetDirty(sky);
        city.GetComponent<MillWorldMood>().Sky = sky;
        Mood(space, new Color(.03f, .04f, .07f), new Color(.02f, .025f, .04f), new Color(.01f, .01f, .015f),
            Color.black, 0, 150);
        // The real sky: NASA SVS Deep Star Maps 2020 (credit in README).
        var stars = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/StarQuest/Earth/Starmap-4k.jpg");
        var starSky = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/Orbit star field.mat");
        if (starSky == null)
        {
            starSky = new Material(Shader.Find("Skybox/Panoramic")) { name = "Orbit star field" };
            AssetDatabase.CreateAsset(starSky, $"{Folder}/Orbit star field.mat");
        }
        starSky.SetTexture("_MainTex", stars);
        starSky.SetFloat("_Exposure", 1.35f);
        starSky.SetFloat("_Rotation", 200f);
        starSky.SetFloat("_Mapping", 1f);
        EditorUtility.SetDirty(starSky);
        space.GetComponent<MillWorldMood>().Sky = starSky;
        story.SetSkies(sky, starSky);
        // The tabletop focus follows the lamp.
        var tableVolume = table.transform.Find("Tabletop grade");
        var lamp = table.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.StartsWith("ScaleLampBody", StringComparison.Ordinal));
        if (tableVolume != null && lamp != null)
            tableVolume.gameObject.AddComponent<MillFocus>().Configure(lamp, bridgeFitting);
        EnsureAmbientOcclusion();

        // Lamps and windows read as light sources once bloom is on.
        var boosted = new HashSet<Material>();
        foreach (var renderer in city.GetComponentsInChildren<MeshRenderer>(true))
            foreach (var material in renderer.sharedMaterials)
                if (material != null && material.IsKeywordEnabled("_EMISSION") && boosted.Add(material))
                {
                    // Counted only: the city's own emissive values already read well under bloom.
                }

        // ---- City atmosphere ----
        var homes = city.GetComponentsInChildren<MeshRenderer>(true)
            .Where(renderer => renderer.enabled && renderer.name.StartsWith("SQ_Home_", StringComparison.Ordinal)).ToArray();
        var vaultSource = parts.FirstOrDefault(part => part.name == "West vault skin and ribs");
        var homeBounds = homes.Select(renderer => renderer.bounds).Aggregate((all, next) => { all.Encapsulate(next); return all; });
        var vault = vaultSource != null ? vaultSource.GetComponentsInChildren<Renderer>(true)
            .Select(renderer => renderer.bounds).Aggregate((all, next) => { all.Encapsulate(next); return all; })
            : new Bounds(homeBounds.center, homeBounds.size + Vector3.up * 24f);
        float floor = plan(0, 10, 0).y;
        var air = new GameObject("City air").transform;
        air.SetParent(city.transform, false);
        var daylight = city.transform.Find("High window light");
        Vector3 beam = daylight.forward;
        var shaftMaterial = Glow("Light shaft", MillTextures.Shaft("Shaft"), new Color(.72f, .80f, .95f), .33f, true, 7f, .9f);
        var shaftMesh = ShaftMesh();
        int shafts = 0;
        foreach (var (x, y) in new[] { (-2.6f, 1.5f), (2.2f, 7.5f), (-1.4f, 13.5f), (3.0f, 18.5f), (-2.8f, 24.5f), (.8f, 4.5f) })
        {
            Vector3 top = plan(x, y, 0);
            top.y = vault.max.y - 2.4f;
            float length = (top.y - floor) / Mathf.Max(.3f, -beam.y);
            var shaft = new GameObject("Light shaft", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            shaft.SetParent(air, true);
            shaft.position = top + beam * (length * .5f);
            shaft.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, beam).normalized, -beam);
            shaft.localScale = new Vector3(2.4f, length, 2.4f);
            shaft.GetComponent<MeshFilter>().sharedMesh = shaftMesh;
            var renderer = shaft.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = shaftMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            shafts++;
        }
        var dust = Particles(air, "Drifting dust", Glow("Dust mote", MillTextures.Dot("Dot"), new Color(1f, .9f, .75f), 1.6f, true, 1.2f, 0));
        dust.transform.SetPositionAndRotation(plan(0, 11, 4.5f), Quaternion.LookRotation(plan(0, 12, 0) - plan(0, 11, 0)));
        {
            var main = dust.main;
            main.startLifetime = 14; main.startSpeed = 0; main.maxParticles = 600;
            main.startSize = new ParticleSystem.MinMaxCurve(.018f, .04f);
            main.startColor = new Color(1, 1, 1, .55f);
            main.prewarm = true; main.loop = true;
            var emission = dust.emission; emission.rateOverTime = 42;
            var shape = dust.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(17, 8, 33);
            var noise = dust.noise; noise.enabled = true; noise.strength = .09f; noise.frequency = .25f;
            var fade = dust.colorOverLifetime; fade.enabled = true; fade.color = FadeInOut();
        }

        // Chimney smoke from the houses and steam at the drive once the engine runs (enabled at runtime).
        var smokeMaterial = Glow("Chimney smoke", MillTextures.Puff("Puff"), new Color(.62f, .62f, .66f), 1f, false, 2.5f, 0);
        var smoke = new List<ParticleSystem>();
        for (int i = 3; i < homes.Length; i += 11)
        {
            var b = homes[i].bounds;
            smoke.Add(Smoke(air, "House chimney smoke", new Vector3(b.center.x, b.max.y, b.center.z), smokeMaterial, .45f, 1f));
        }
        smoke.Add(Smoke(air, "Drive steam", Find("SQ_Light_Drive").position, smokeMaterial, .8f, 2.5f));
        var chimneys = parts.FirstOrDefault(part => part.name == "Exterior chimneys");
        foreach (var chimney in chimneys != null ? chimneys.GetComponentsInChildren<Renderer>(true).Take(4) : Enumerable.Empty<Renderer>())
        {
            Vector3 top = chimney.bounds.center + Vector3.up * chimney.bounds.extents.y;
            var puff = Smoke(miniature, "Mill chimney smoke", miniature.TransformPoint((top - miniatureCenter) * miniatureScale),
                smokeMaterial, .32f, 1.4f);
            smoke.Add(puff);
        }

        // Canal surface ripples.
        var water = city.GetComponentsInChildren<MeshRenderer>(true).FirstOrDefault(renderer =>
            renderer.sharedMaterial != null && renderer.sharedMaterial.name is "Canal water" or "Canal-Water");
        if (water != null)
        {
            var surface = water.sharedMaterial;
            surface.SetTexture("_BumpMap", MillTextures.Ripples("Ripples"));
            surface.SetTextureScale("_BumpMap", new Vector2(9, 9));
            surface.SetFloat("_BumpScale", .35f);
            surface.EnableKeyword("_NORMALMAP");
            EditorUtility.SetDirty(surface);
        }

        // ---- Star shards: optional finds along every route ----
        var shardMesh = Octahedron();
        var gold = Gold();
        var shardRoot = new GameObject("Star shards").transform;
        shardRoot.SetParent(city.transform, false);
        var shards = new List<Transform>();
        Vector3 east = (plan(1, 10, 0) - plan(0, 10, 0)).normalized, north = (plan(0, 11, 0) - plan(0, 10, 0)).normalized;
        foreach (string marker in new[] { "SQ_Probe_Street", "SQ_Probe_Stair", "SQ_Probe_Landing", "SQ_Path_WestQuay1",
                     "SQ_Path_WestQuay2", "SQ_Probe_Stone1Crown", "SQ_Probe_Stone2Crown", "SQ_Path_WestAisle",
                     "SQ_Path_WestStairTurnWest", "SQ_Probe_Inspection", "SQ_Probe_Clockroom", "SQ_Probe_Stone2East" })
        {
            Vector3 at = Find(marker).position;
            Vector3? floorPoint = null;
            foreach (var offset in new[] { east * .9f, -east * .9f, north * .9f, -north * .9f, Vector3.zero })
            {
                var floorHits = Physics.RaycastAll(at + offset + Vector3.up * .9f, Vector3.down, 1.6f, 1 << 2)
                    .Where(h => h.collider.name.StartsWith("SQ_Walk_", StringComparison.Ordinal) && Mathf.Abs(h.point.y - at.y) < .25f)
                    .OrderBy(h => h.distance).ToArray();
                // The shard must also have clear air above it (no solid architecture inside it).
                if (floorHits.Length > 0 && !Physics.CheckSphere(floorHits[0].point + Vector3.up * 1.05f, .2f, 1 << 2))
                {
                    floorPoint = floorHits[0].point;
                    break;
                }
            }
            if (floorPoint == null)
                throw new BuildFailedException($"No floor for the star shard at {marker}.");
            var shard = new GameObject("Star shard", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            shard.SetParent(shardRoot, true);
            shard.position = floorPoint.Value + Vector3.up * 1.05f;
            shard.localScale = new Vector3(.13f, .22f, .13f);
            shard.GetComponent<MeshFilter>().sharedMesh = shardMesh;
            shard.GetComponent<MeshRenderer>().sharedMaterial = gold;
            shard.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            shards.Add(shard);
        }
        var sparkle = Particles(story.transform, "Shard sparkle", Glow("Sparkle", MillTextures.Dot("Dot"), new Color(1f, .82f, .4f), 3f, true, .3f, 0));
        {
            var main = sparkle.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.5f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.6f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(.03f, .07f);
            main.gravityModifier = .35f; main.loop = false; main.playOnAwake = false; main.maxParticles = 200;
            var emission = sparkle.emission; emission.rateOverTime = 0;
            var shape = sparkle.shape; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = .08f;
            var fade = sparkle.colorOverLifetime; fade.enabled = true; fade.color = FadeInOut();
        }

        // ---- Runtime life and sound ----
        var windowGroups = new Renderer[3];
        foreach (var renderer in table.GetComponentsInChildren<MeshRenderer>(true))
            for (int i = 0; i < 3; i++)
                if (renderer.sharedMaterial != null && renderer.sharedMaterial.name == $"Terrace window - lit {(char)('A' + i)}")
                    windowGroups[i] = renderer;
        if (windowGroups.Any(group => group == null))
            throw new BuildFailedException("The borough window groups are missing.");
        var life = story.gameObject.AddComponent<MillCityLife>();
        life.Configure(story, walker, view, shards.ToArray(), sparkle, windowGroups, smoke.ToArray(), water);
        // The 12-shard reward: festival strings across the hall (off until every shard is found). Clear of the stairs,
        // the bridges and head height on every route; one renderer per string so they can switch on in turn.
        var festival = new GameObject("Festival lights").transform;
        festival.SetParent(city.transform, false);
        var bulb = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/Festival bulbs.mat");
        if (bulb == null) { bulb = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Festival bulbs" }; AssetDatabase.CreateAsset(bulb, $"{Folder}/Festival bulbs.mat"); }
        bulb.SetColor("_BaseColor", new Color(1f, .86f, .6f));
        bulb.SetColor("_EmissionColor", new Color(5.5f, 3.6f, 1.6f));
        bulb.EnableKeyword("_EMISSION");
        EditorUtility.SetDirty(bulb);
        var cord = AssetDatabase.LoadAssetAtPath<Material>($"{Folder}/Finish - blue-black painted iron.mat");
        var strings = new List<Renderer>();
        var pools = new List<Light>();
        foreach (var (y, x0, x1) in new[] { (-2f, -5.5f, 5.5f), (3f, -5.5f, 5.5f), (7.6f, -5.5f, 5.5f), (13f, -3.1f, 4.8f), (17.6f, -3.1f, 4.8f), (26f, -5.5f, 5.5f) })
        {
            var kit = new MillMeshKit();
            Vector3 At(float t) => plan(Mathf.Lerp(x0, x1, t), y, 0) + Vector3.up * (3.75f - Mathf.Sin(t * Mathf.PI) * .55f);
            int bulbs = Mathf.RoundToInt((x1 - x0) / .42f);
            for (int i = 0; i < bulbs; i++)
            {
                Vector3 a = At(i / (float)bulbs), b = At((i + 1f) / bulbs);
                kit.OrientedBox(cord, (a + b) * .5f, Quaternion.LookRotation(b - a), new Vector3(.015f, .015f, (b - a).magnitude));
                kit.Cylinder(bulb, a + Vector3.down * .09f, .045f, .1f, 8, .03f);
            }
            var holder = new GameObject($"Festival string {strings.Count + 1}").transform;
            holder.SetParent(festival, false);
            kit.Emit(holder, holder.name, Folder, castShadows: false);
            strings.AddRange(holder.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial == bulb));
            var pool = new GameObject("Festival glow", typeof(Light)).GetComponent<Light>();
            pool.transform.SetParent(festival, false);
            pool.transform.position = At(.5f) + Vector3.down * .4f;
            pool.type = LightType.Point; pool.color = new Color(1f, .78f, .5f); pool.range = 7f; pool.intensity = 2.2f; pool.shadows = LightShadows.None;
            pools.Add(pool);
        }
        festival.gameObject.SetActive(false);
        Transform Point(string name, Vector3 at) { var t = new GameObject(name).transform; t.SetParent(city.transform, false); t.position = at; return t; }
        var glow = city.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.enabled && r.sharedMaterials.Any(m => m != null && m.IsKeywordEnabled("_EMISSION"))
            && !r.transform.IsChildOf(festival)).ToArray();
        life.ConfigureFestival(festival.gameObject, strings.ToArray(), pools.ToArray(),
            Point("Celebration fly from", plan(0, -3.5f, 5.2f)), Point("Celebration fly to", plan(0, 15.2f, 4.4f)), Point("Celebration look", plan(0, 31f, 1.5f)), glow);
        story.Attach(life);
        story.gameObject.AddComponent<MillAudio>().Configure(story);
        Debug.Log($"STARQUEST LOOK: graded 3 worlds, {shafts} light shafts, {smoke.Count} smoke emitters, {shards.Count} star shards, {boosted.Count} emissive city materials boosted.");
    }

    private static void Grade(GameObject world, string label, float bloom, float threshold, float exposure, float contrast,
        float saturation, float temperature, float vignette, Color shadows, Color highlights, bool neutral = false, bool focus = false)
    {
        string path = $"{Folder}/Look-{label}.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        T Add<T>() where T : VolumeComponent
        {
            var component = profile.Add<T>(true);
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }
        var tone = Add<Tonemapping>();
        tone.mode.value = neutral ? TonemappingMode.Neutral : TonemappingMode.ACES;
        var glow = Add<Bloom>();
        glow.intensity.value = bloom; glow.threshold.value = threshold; glow.scatter.value = .68f;
        glow.tint.value = new Color(1f, .93f, .84f); glow.highQualityFiltering.value = false;
        glow.downscale.value = BloomDownscaleMode.Quarter; glow.maxIterations.value = 5;
        var grade = Add<ColorAdjustments>();
        grade.postExposure.value = exposure; grade.contrast.value = contrast; grade.saturation.value = saturation;
        var balance = Add<WhiteBalance>();
        balance.temperature.value = temperature;
        var tones = Add<ShadowsMidtonesHighlights>();
        tones.shadows.value = new Vector4(shadows.r, shadows.g, shadows.b, 0);
        tones.highlights.value = new Vector4(highlights.r, highlights.g, highlights.b, 0);
        if (focus)
        {
            var depth = Add<DepthOfField>();
            depth.mode.value = DepthOfFieldMode.Bokeh;
            depth.focusDistance.value = 9f;
            depth.focalLength.value = 85f;
            depth.aperture.value = 4f;
            depth.bladeCount.value = 6;
        }
        var edge = Add<Vignette>();
        edge.intensity.value = vignette; edge.smoothness.value = .42f; edge.color.value = new Color(.04f, .03f, .03f);
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        var holder = new GameObject($"{label} grade", typeof(Volume));
        holder.transform.SetParent(world.transform, false);
        var volume = holder.GetComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    // Screen-space ambient occlusion on the desktop renderer only (the headset renderer stays lean).
    private static void EnsureAmbientOcclusion()
    {
        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
        var type = typeof(UniversalRendererData).Assembly.GetType("UnityEngine.Rendering.Universal.ScreenSpaceAmbientOcclusion");
        if (renderer == null || type == null || renderer.rendererFeatures.Any(f => f != null && f.GetType() == type))
            return;
        var feature = (ScriptableRendererFeature)ScriptableObject.CreateInstance(type);
        feature.name = "Screen Space Ambient Occlusion";
        AssetDatabase.AddObjectToAsset(feature, renderer);
        renderer.rendererFeatures.Add(feature);
        renderer.SetDirty();
        EditorUtility.SetDirty(renderer);
        AssetDatabase.SaveAssets();
        Debug.Log("STARQUEST LOOK: ambient occlusion added to the desktop renderer.");
    }

    private static Light Sun(Transform parent, string name, Color color, float intensity, Quaternion rotation, bool shadows)
    {
        var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
        light.transform.SetParent(parent, false);
        light.transform.rotation = rotation;
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        light.shadowBias = .04f;
        light.shadowNormalBias = .3f;
        return light;
    }

    private static void Mood(GameObject world, Color sky, Color equator, Color ground, Color fog, float density, float shadows)
    {
        var mood = world.AddComponent<MillWorldMood>();
        mood.Configure(sky, equator, ground, fog, density, shadows);
    }

    internal static Material Glow(string name, Texture2D texture, Color color, float strength, bool additive, float nearFade, float edgeFade)
    {
        string path = $"{Folder}/{name}.mat";
        var shader = Shader.Find("StarQuest/Glow");
        if (shader == null)
            throw new BuildFailedException("Missing the StarQuest glow shader.");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetTexture("_MainTex", texture);
        material.SetColor("_Color", color);
        material.SetFloat("_Strength", strength);
        material.SetFloat("_NearFade", nearFade);
        material.SetFloat("_EdgeFade", edgeFade);
        material.SetFloat("_SrcBlend", additive ? (float)BlendMode.One : (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        material.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        return material;
    }

    internal static ParticleSystem Particles(Transform parent, string name, Material material)
    {
        var holder = new GameObject(name, typeof(ParticleSystem));
        holder.transform.SetParent(parent, false);
        var system = holder.GetComponent<ParticleSystem>();
        var main = system.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return system;
    }

    private static ParticleSystem Smoke(Transform parent, string name, Vector3 at, Material material, float size, float rate)
    {
        var smoke = Particles(parent, name, material);
        smoke.transform.position = at;
        smoke.transform.rotation = Quaternion.LookRotation(Vector3.up);
        var main = smoke.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5, 8);
        main.startSpeed = new ParticleSystem.MinMaxCurve(size * .5f, size * .9f);
        main.startSize = new ParticleSystem.MinMaxCurve(size * .6f, size);
        main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
        main.startColor = new Color(1, 1, 1, .42f);
        main.maxParticles = 40;
        var emission = smoke.emission;
        emission.rateOverTime = rate;
        emission.enabled = false;
        var shape = smoke.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 9; shape.radius = size * .12f;
        var grow = smoke.sizeOverLifetime; grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 3.2f));
        var spin = smoke.rotationOverLifetime; spin.enabled = true; spin.z = new ParticleSystem.MinMaxCurve(-.3f, .3f);
        var fade = smoke.colorOverLifetime; fade.enabled = true; fade.color = FadeInOut();
        var drift = smoke.noise; drift.enabled = true; drift.strength = size * .25f; drift.frequency = .3f;
        return smoke;
    }

    internal static ParticleSystem.MinMaxGradient FadeInOut()
    {
        var gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .2f), new GradientAlphaKey(.8f, .7f), new GradientAlphaKey(0, 1) });
        return new ParticleSystem.MinMaxGradient(gradient);
    }

    // Two crossed unit quads, pivot at the centre, length along local Y, UV v = 1 at the window end.
    private static Mesh ShaftMesh()
    {
        var mesh = new Mesh { name = "Light shaft" };
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var triangles = new List<int>();
        foreach (var across in new[] { Vector3.right, Vector3.forward })
        {
            int i = vertices.Count;
            Vector3 normal = Vector3.Cross(across, Vector3.up);
            vertices.AddRange(new[] { -across * .5f + Vector3.down * .5f, -across * .5f + Vector3.up * .5f,
                across * .5f + Vector3.up * .5f, across * .5f + Vector3.down * .5f });
            normals.AddRange(new[] { normal, normal, normal, normal });
            uvs.AddRange(new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) });
            triangles.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        mesh.SetVertices(vertices); mesh.SetNormals(normals); mesh.SetUVs(0, uvs); mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return MillMeshKit.SaveMesh(mesh, $"{Folder}/Light shaft.asset");
    }

    private static Mesh Octahedron()
    {
        var mesh = new Mesh { name = "Star shard" };
        Vector3[] tips = { Vector3.up * .5f, Vector3.down * .5f };
        Vector3[] ring = { Vector3.right * .5f, Vector3.forward * .5f, Vector3.left * .5f, Vector3.back * .5f };
        var vertices = new List<Vector3>();
        var triangles = new List<int>();
        foreach (var tip in tips)
            for (int k = 0; k < 4; k++)
            {
                Vector3 a = ring[k], b = ring[(k + 1) % 4];
                int i = vertices.Count;
                vertices.AddRange(tip.y > 0 ? new[] { tip, b, a } : new[] { tip, a, b });
                triangles.AddRange(new[] { i, i + 1, i + 2 });
            }
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return MillMeshKit.SaveMesh(mesh, $"{Folder}/Star shard.asset");
    }

    private static Material Gold()
    {
        string path = $"{Folder}/Star shard gold.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Star shard gold" };
            AssetDatabase.CreateAsset(material, path);
        }
        material.SetColor("_BaseColor", new Color(1f, .78f, .32f));
        material.SetFloat("_Metallic", .7f);
        material.SetFloat("_Smoothness", .8f);
        material.SetColor("_EmissionColor", new Color(3.2f, 2.2f, .8f));
        material.EnableKeyword("_EMISSION");
        material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        EditorUtility.SetDirty(material);
        return material;
    }
}
