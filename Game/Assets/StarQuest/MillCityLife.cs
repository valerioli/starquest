using UnityEngine;

namespace StarQuest
{
    // Everything that makes the worlds feel alive around the main beats: star shards to find in the city, the
    // tabletop town waking window by window as the mill is repaired, smoke and steam once the engine runs, a
    // moving canal surface, and a picture-quality setup.
    public sealed class MillCityLife : MonoBehaviour
    {
        [SerializeField] private MillInteriorStory story;
        [SerializeField] private MillInteriorWalkthrough walker;
        [SerializeField] private Transform[] shards;
        [SerializeField] private ParticleSystem sparkle;
        [SerializeField] private Renderer[] windowGroups;
        [SerializeField] private ParticleSystem[] driveSmoke;
        [SerializeField] private Renderer water;
        [SerializeField] private Camera view;
        [SerializeField] private GameObject festival;               // festival lights strung across the hall (off)
        [SerializeField] private Renderer[] festivalBulbs;
        [SerializeField] private Light[] festivalLights;
        [SerializeField] private Transform flyFrom, flyTo, flyLook;   // the celebration camera's path
        [SerializeField] private Renderer[] cityGlow;               // city windows and lamps that brighten

        private Material bulbs;
        private Color bulbGlow;
        private float[] lightPower;
        private Material[] glowMaterials;
        private Color[] glowBase;
        private float lit, celebrationStart = -1f;
        private Camera flyCamera;
        private const float FlyTime = 5.5f;

        private Vector3[] shardHome;
        private Material[] windows;
        private Color[] windowGlow;
        private float[] windowLevel;
        private Material waterSurface;
        private Vector2 ripple;
        private int found;
        private float shownUntil;
        private GUIStyle style;

        public int Found => found;
        public int Total => shards != null ? shards.Length : 0;
        public string Status => Total == 0 || found == 0 && story.CurrentWorld != 1 && story.Current != MillInteriorStory.Beat.Victory
            ? null : $"Star shards  {found} / {Total}";

        public void ConfigureFestival(GameObject lights, Renderer[] bulbRenderers, Light[] pools, Transform from, Transform to,
            Transform look, Renderer[] glow)
        {
            festival = lights; festivalBulbs = bulbRenderers; festivalLights = pools; flyFrom = from; flyTo = to; flyLook = look; cityGlow = glow;
        }

        public void Configure(MillInteriorStory campaign, MillInteriorWalkthrough walkthrough, Camera camera,
            Transform[] stars, ParticleSystem burst, Renderer[] windowRenderers, ParticleSystem[] smoke, Renderer canal)
        {
            story = campaign; walker = walkthrough; view = camera; shards = stars; sparkle = burst;
            windowGroups = windowRenderers; driveSmoke = smoke; water = canal;
        }

        private void Start()
        {
            MillRenderQuality.Apply(view);
            shardHome = new Vector3[Total];
            for (int i = 0; i < Total; i++)
                shardHome[i] = shards[i].localPosition;
            if (Application.isPlaying && windowGroups != null)
            {
                windows = new Material[windowGroups.Length];
                windowGlow = new Color[windowGroups.Length];
                windowLevel = new float[windowGroups.Length];
                for (int i = 0; i < windowGroups.Length; i++)
                {
                    if (windowGroups[i] == null) continue;
                    windows[i] = windowGroups[i].material;
                    windowGlow[i] = windows[i].GetColor("_EmissionColor");
                    windowLevel[i] = Target(i);
                }
            }
            if (Application.isPlaying && water != null)
                waterSurface = water.material;
            if (Application.isPlaying && festival != null)
            {
                // Runtime copies so brightening never edits the project's materials.
                bulbs = new Material(festivalBulbs[0].sharedMaterial);
                bulbGlow = bulbs.GetColor("_EmissionColor");
                foreach (var r in festivalBulbs) r.sharedMaterial = bulbs;
                lightPower = new float[festivalLights.Length];
                for (int i = 0; i < festivalLights.Length; i++) lightPower[i] = festivalLights[i].intensity;
                var copies = new System.Collections.Generic.Dictionary<Material, Material>();
                foreach (var r in cityGlow)
                {
                    var mats = r.sharedMaterials;
                    for (int m = 0; m < mats.Length; m++)
                    {
                        if (mats[m] == null || !mats[m].IsKeywordEnabled("_EMISSION")) continue;
                        if (!copies.TryGetValue(mats[m], out var copy)) copies[mats[m]] = copy = new Material(mats[m]);
                        mats[m] = copy;
                    }
                    r.sharedMaterials = mats;
                }
                glowMaterials = new Material[copies.Count];
                glowBase = new Color[copies.Count];
                int k = 0;
                foreach (var copy in copies.Values) { glowMaterials[k] = copy; glowBase[k++] = copy.GetColor("_EmissionColor"); }
            }
            story.Cue += OnCue;
            Reset();
        }

        private void OnDestroy()
        {
            if (story != null)
                story.Cue -= OnCue;
        }

        private void OnCue(string cue)
        {
            if (cue == "reset")
                Reset();
        }

        private void Reset()
        {
            found = 0;
            lit = 0;
            celebrationStart = -1f;
            if (flyCamera != null) Destroy(flyCamera.gameObject);
            if (festival != null) festival.SetActive(false);
            for (int i = 0; i < Total; i++)
            {
                shards[i].gameObject.SetActive(true);
                shards[i].localPosition = shardHome[i];
            }
        }

        // The town starts with a third of its windows lit; each repair wakes another part of it.
        private float Target(int group)
        {
            var beat = story.Current;
            if (beat == MillInteriorStory.Beat.Victory) return 1.25f;
            return group switch
            {
                0 => 1f,
                1 => beat >= MillInteriorStory.Beat.RefitBridge ? 1f : .04f,
                _ => beat >= MillInteriorStory.Beat.ServiceHatch ? 1f : .04f,
            };
        }

        private void Update()
        {
            float time = Time.time;
            for (int i = 0; i < Total; i++)
            {
                var shard = shards[i];
                if (!shard.gameObject.activeSelf) continue;
                shard.localPosition = shardHome[i] + Vector3.up * (Mathf.Sin(time * 2.1f + i) * .07f);
                shard.Rotate(Vector3.up, Time.deltaTime * 70f, Space.World);
                if (story.InInterior && walker != null
                    && (shard.position - (walker.transform.position + Vector3.up * .9f)).sqrMagnitude < .85f * .85f)
                    Collect(shard);
            }
            if (windows != null)
                for (int i = 0; i < windows.Length; i++)
                {
                    if (windows[i] == null) continue;
                    float target = Target(i);
                    bool waking = Mathf.Abs(windowLevel[i] - target) > .01f;
                    windowLevel[i] = Mathf.MoveTowards(windowLevel[i], target, Time.deltaTime * .45f);
                    float flicker = waking ? .75f + .25f * Mathf.PerlinNoise(time * 9f, i * 3.1f) : 1f;
                    windows[i].SetColor("_EmissionColor", windowGlow[i] * (windowLevel[i] * flicker));
                }
            if (driveSmoke != null)
                foreach (var smoke in driveSmoke)
                {
                    if (smoke == null) continue;
                    var emission = smoke.emission;
                    emission.enabled = story.DriveRunning && !story.ReducedMotion;
                }
            StepCelebration();
            if (waterSurface != null)
            {
                ripple += new Vector2(.011f, .006f) * Time.deltaTime;
                waterSurface.SetTextureOffset("_BumpMap", ripple);
            }
        }

        private void Collect(Transform shard)
        {
            shard.gameObject.SetActive(false);
            found++;
            shownUntil = Time.unscaledTime + 3f;
            if (sparkle != null && !story.ReducedMotion)
            {
                sparkle.transform.position = shard.position;
                sparkle.Emit(36);
            }
            story.Announce(found == Total ? "Every star shard found. The whole city lights up for you!" : $"Star shard {found} of {Total}", "shard");
            if (found == Total && festival != null)
            {
                // The reward: festival lights strung across the hall switch on one after another, every window and
                // lamp brightens, and a short camera flight over the canal shows it before play resumes.
                festival.SetActive(true);
                celebrationStart = Time.unscaledTime;
                story.Celebrate(FlyTime);
                story.Announce("Every star shard found! The whole city lights up for you.", "victory");
                if (view != null && flyFrom != null && !story.ReducedMotion && !MillPlayerInput.Read().IsXr)
                {
                    flyCamera = new GameObject("Celebration camera", typeof(Camera)).GetComponent<Camera>();
                    flyCamera.CopyFrom(view);
                    flyCamera.depth = view.depth + 5;
                    var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(flyCamera);
                    data.renderPostProcessing = true;
                }
            }
        }

        private void StepCelebration()
        {
            if (festival == null || !festival.activeSelf)
                return;
            float since = celebrationStart < 0 ? 99f : Time.unscaledTime - celebrationStart;
            lit = Mathf.Clamp01(since / 2.5f);
            // Bulbs come on string by string (each renderer is one string), lamps and windows swell.
            for (int i = 0; i < festivalBulbs.Length; i++)
                festivalBulbs[i].enabled = since > .35f * i;
            bulbs.SetColor("_EmissionColor", bulbGlow * (lit * (.92f + .08f * Mathf.Sin(Time.time * 5f))));
            for (int i = 0; i < festivalLights.Length; i++)
                festivalLights[i].intensity = lightPower[i] * Mathf.Clamp01((since - .3f * i) / 1.2f);
            if (glowMaterials != null)
                for (int i = 0; i < glowMaterials.Length; i++)
                    glowMaterials[i].SetColor("_EmissionColor", glowBase[i] * (1f + lit * .9f));
            if (flyCamera != null)
            {
                float t = Mathf.SmoothStep(0, 1, since / FlyTime);
                flyCamera.transform.position = Vector3.Lerp(flyFrom.position, flyTo.position, t);
                flyCamera.transform.rotation = Quaternion.LookRotation(flyLook.position - flyCamera.transform.position, Vector3.up);
                if (since >= FlyTime)
                {
                    Destroy(flyCamera.gameObject);
                    flyCamera = null;
                }
            }
        }

        public bool AllFound => Total > 0 && found == Total;
        internal Transform[] Shards => shards;

        private void OnGUI()
        {
            if (MillPlayerInput.Read().IsXr || story == null || story.Transitioning)
                return;
            string status = Status;
            if (status == null)
                return;
            MillHud.Begin();
            try
            {
                // A brass medallion with the count; it swells and glows for a moment when a shard is picked up.
                float age = 3f - (shownUntil - Time.unscaledTime);
                bool fresh = Time.unscaledTime < shownUntil;
                float pop = fresh ? Mathf.Exp(-age * 5f) : 0f;
                string count = $"{found}<color=#8f7a58> / {Total}</color>";
                float cw = MillHud.Numeral.CalcSize(new GUIContent($"{found} / {Total}")).x;
                var rect = new Rect(MillHud.Width - cw - 136, 24, cw + 112, 64);
                MillHud.Plate(rect);
                var icon = new Vector2(rect.x + 34, rect.center.y);
                if (fresh) MillHud.Glow(icon, 80 + pop * 60, new Color(1f, .8f, .4f, .35f * Mathf.Clamp01(shownUntil - Time.unscaledTime)));
                MillHud.Diamond(icon, 24 + pop * 10, MillHud.Gold);
                MillHud.Diamond(icon, 10 + pop * 4, new Color(1, .98f, .9f));
                GUI.Label(new Rect(rect.x + 60, rect.y + 12, 120, 14), found == Total ? "ALL SHARDS" : "STAR SHARDS", MillHud.Eyebrow);
                GUI.Label(new Rect(rect.x + 60, rect.y + 26, cw + 40, 28), count, MillHud.Numeral);
            }
            finally { MillHud.End(); }
        }
    }
}
