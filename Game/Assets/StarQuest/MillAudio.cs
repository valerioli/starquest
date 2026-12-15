using System;
using UnityEngine;

namespace StarQuest
{
    // Procedural world ambience and action cues, with carols at the workbench and after the last impact.
    public sealed class MillAudio : MonoBehaviour
    {
        private const int Rate = 22050;
        [SerializeField] private MillInteriorStory story;
        private AudioSource effects, ambience, engine, bridgeFall;
        private AudioSource music, fadingMusic;
        private AudioClip townMusic, millMusic, threatMusic, finaleMusic;
        private MillSpokenDialogue dialogue;
        private AudioClip table, city, space, engineLoop, chime, clunk, reject, whoosh, tick, ratchet, victory, shard;
        private AudioClip impact, fracture;
        private AudioClip wanted;
        private float ambienceLevel;
        private System.Random noise;

        public void Configure(MillInteriorStory campaign) => story = campaign;

        private void Start()
        {
            noise = new System.Random(77);
            table = Loop("Workshop room tone", 4f, RoomTone(4f, .035f, true));
            city = Loop("City water and galleries", 6f, CityTone(6f));
            space = Loop("Orbit drone", 8f, Drone(8f));
            engineLoop = Loop("Mill engine", 2f, Engine(2f));
            chime = Shot("Chime", Bell(1.1f, new[] { 1318.5f, 1975.5f }, .22f));
            shard = Shot("Star shard", Bell(1.4f, new[] { 1568f, 2093f, 3136f }, .2f));
            clunk = Shot("Clunk", Thump(.35f, noise));
            reject = Shot("Reject", Buzz());
            whoosh = Shot("Lamp whoosh", Whoosh(1.3f));
            tick = Shot("Tick", Click(.03f, .25f, noise));
            ratchet = Shot("Ratchet", Click(.02f, .12f, noise));
            victory = Shot("Victory", Arpeggio());
            impact = Shot("Asteroid contact", RockImpact());
            fracture = Shot("Asteroid fracture", RockFracture());
            effects = Source(false, .9f);
            if (story != null && story.BridgeSeat != null)
            {
                bridgeFall = story.BridgeSeat.gameObject.AddComponent<AudioSource>();
                bridgeFall.playOnAwake = false;
                bridgeFall.spatialBlend = 1f;
                bridgeFall.rolloffMode = AudioRolloffMode.Linear;
                bridgeFall.minDistance = .35f;
                bridgeFall.maxDistance = 3.25f;
            }
            ambience = Source(true, 0);
            engine = Source(true, 0);
            engine.clip = engineLoop;
            engine.Play();
            dialogue = GetComponent<MillSpokenDialogue>();
            music = Source(true, 0);
            fadingMusic = Source(true, 0);
            townMusic = Resources.Load<AudioClip>("StarQuestMusic/DeckTheHalls")
                ?? Resources.Load<AudioClip>("StarQuestMusic/Q08");
            millMusic = Resources.Load<AudioClip>("StarQuestMusic/Q20");
            threatMusic = Resources.Load<AudioClip>("StarQuestMusic/Q34");
            finaleMusic = Resources.Load<AudioClip>("StarQuestMusic/JingleBells") ?? townMusic;
            if (story != null)
                story.Cue += OnCue;
        }

        private void OnDestroy()
        {
            if (story != null)
                story.Cue -= OnCue;
        }

        private AudioSource Source(bool loop, float volume)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.loop = loop;
            source.playOnAwake = false;
            source.volume = volume;
            source.spatialBlend = 0;
            return source;
        }

        private void Update()
        {
            if (story == null || ambience == null)
                return;
            int world = story.CurrentWorld;
            var target = world == 0 ? table : world == 1 ? city : space;
            if (wanted != target)
                wanted = target;
            // Fade out, swap, fade in.
            if (ambience.clip != wanted)
            {
                ambienceLevel = Mathf.MoveTowards(ambienceLevel, 0, Time.unscaledDeltaTime * 1.6f);
                if (ambienceLevel <= 0)
                {
                    ambience.clip = wanted;
                    ambience.Play();
                }
            }
            else
                ambienceLevel = Mathf.MoveTowards(ambienceLevel, story.Transitioning ? .25f : .8f, Time.unscaledDeltaTime * .8f);
            ambience.volume = ambienceLevel;
            float running = story.DriveRunning ? world == 1 ? .55f : world == 0 ? .12f : 0 : 0;
            engine.volume = Mathf.MoveTowards(engine.volume, running, Time.unscaledDeltaTime * .3f);
            UpdateMusic(world);
        }

        private void UpdateMusic(int world)
        {
            AudioClip next = story.Current == MillInteriorStory.Beat.Victory && !story.ImpactPlaying ? finaleMusic
                : story.RooftopReached || world == 2 ? threatMusic
                : world == 1 ? millMusic : townMusic;
            if (music.clip != next)
            {
                (music, fadingMusic) = (fadingMusic, music);
                if (music.clip != next)
                {
                    music.Stop();
                    music.volume = 0f;
                    music.clip = next;
                }
                if (next != null && !music.isPlaying)
                    music.Play();
            }

            bool speaking = dialogue != null && dialogue.IsSpeaking;
            bool quiet = story.Transitioning || speaking;
            float level = story.ImpactPlaying ? .015f : story.IsPaused ? .025f : quiet ? .06f : .23f;
            float delta = Time.unscaledDeltaTime;
            music.volume = Mathf.MoveTowards(music.volume, level, delta * (level < music.volume ? .72f : .13f));
            fadingMusic.volume = Mathf.MoveTowards(fadingMusic.volume, 0f, delta * (quiet ? .72f : .13f));
            if (fadingMusic.volume == 0f && fadingMusic.isPlaying)
                fadingMusic.Stop();
        }

        private void OnCue(string cue)
        {
            switch (cue)
            {
                case "advance": effects.PlayOneShot(clunk, .8f); effects.PlayOneShot(chime, .35f); break;
                case "bridge-fall":
                    if (bridgeFall != null) bridgeFall.PlayOneShot(clunk, .75f);
                    else effects.PlayOneShot(clunk, .55f);
                    break;
                case "lamp": effects.PlayOneShot(whoosh, .9f); break;
                case "reject": effects.PlayOneShot(reject, .5f); break;
                case "shard": effects.PlayOneShot(shard, .8f); break;
                case "hold": effects.PlayOneShot(ratchet, .45f); break;
                case "notice": effects.PlayOneShot(tick, .4f); break;
                case "impact": effects.PlayOneShot(impact, 1f); break;
                case "fracture": effects.PlayOneShot(fracture, .8f); break;
                case "victory": effects.PlayOneShot(victory, .6f); break;
            }
        }

        private static AudioClip Loop(string name, float seconds, float[] data) => Make(name, data);
        private static AudioClip Shot(string name, float[] data) => Make(name, data);

        private static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private float White() => (float)(noise.NextDouble() * 2 - 1);

        // Brown noise room tone; optionally a clock ticking once a second.
        private float[] RoomTone(float seconds, float level, bool clock)
        {
            var data = new float[(int)(seconds * Rate)];
            float brown = 0;
            for (int i = 0; i < data.Length; i++)
            {
                brown = Mathf.Clamp(brown + White() * .02f, -1, 1) * .998f;
                float t = i / (float)Rate;
                float sample = brown * level * 6;
                if (clock)
                {
                    float phase = t % 1f;
                    float tock = (int)t % 2 == 0 ? 2900 : 2300;
                    sample += Mathf.Sin(phase * tock * Mathf.PI * 2) * Mathf.Exp(-phase * 260) * .09f;
                }
                data[i] = sample;
            }
            Seam(data);
            return data;
        }

        // Lapping water (noise with slow swells) under a low gallery hum.
        private float[] CityTone(float seconds)
        {
            var data = new float[(int)(seconds * Rate)];
            float low = 0, band = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float white = White();
                low += (white - low) * .02f;
                band += (white - band) * .18f;
                float swell = .55f + .45f * Mathf.Sin(t * Mathf.PI * 2 / seconds * 3) * Mathf.Sin(t * Mathf.PI * 2 / seconds * 2 + 1);
                float lap = (band - low) * swell * .16f;
                float hum = Mathf.Sin(t * 55 * Mathf.PI * 2) * .018f + Mathf.Sin(t * 110.3f * Mathf.PI * 2) * .008f;
                data[i] = lap + low * .35f + hum;
            }
            Seam(data);
            return data;
        }

        private float[] Drone(float seconds)
        {
            var data = new float[(int)(seconds * Rate)];
            float[] tones = { 55, 82.5f, 110.25f, 164.8f };
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, sample = 0;
                for (int k = 0; k < tones.Length; k++)
                {
                    float swell = .6f + .4f * Mathf.Sin(t * Mathf.PI * 2 * (k + 1) / seconds);
                    sample += Mathf.Sin(t * tones[k] * Mathf.PI * 2) * swell * .045f;
                }
                data[i] = sample;
            }
            return data;
        }

        // A two-cylinder beam engine: a chuff on every stroke plus a heavy thump.
        private float[] Engine(float seconds)
        {
            var data = new float[(int)(seconds * Rate)];
            float band = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float stroke = t % .5f;
                band += (White() - band) * .3f;
                float chuff = band * Mathf.Exp(-stroke * 14) * .35f;
                float thump = Mathf.Sin(stroke * 46 * Mathf.PI * 2) * Mathf.Exp(-stroke * 22) * .4f;
                float clank = (int)(t * 2) % 2 == 0 ? Mathf.Sin(stroke * 880 * Mathf.PI * 2) * Mathf.Exp(-stroke * 90) * .05f : 0;
                data[i] = chuff + thump + clank;
            }
            return data;
        }

        private static float[] Bell(float seconds, float[] partials, float level)
        {
            var data = new float[(int)(seconds * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, sample = 0;
                for (int k = 0; k < partials.Length; k++)
                    sample += Mathf.Sin(t * partials[k] * Mathf.PI * 2) * Mathf.Exp(-t * (3.2f + k * 1.7f)) / (k + 1);
                data[i] = sample * level * Mathf.Clamp01(t * 400);
            }
            return data;
        }

        private static float[] Thump(float seconds, System.Random noise)
        {
            var data = new float[(int)(seconds * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float white = (float)(noise.NextDouble()*2-1);
                data[i] = Mathf.Sin(t * 95 * Mathf.PI * 2) * Mathf.Exp(-t * 18) * .5f + white * Mathf.Exp(-t * 120) * .25f;
            }
            return data;
        }

        private static float[] Buzz()
        {
            var data = new float[(int)(.32f * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                bool on = t < .1f || t > .16f && t < .26f;
                data[i] = on ? Mathf.Sign(Mathf.Sin(t * 196 * Mathf.PI * 2)) * .08f * Mathf.Exp(-(t % .16f) * 9) : 0;
            }
            return data;
        }

        private float[] Whoosh(float seconds)
        {
            var data = new float[(int)(seconds * Rate)];
            float low = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / seconds / Rate;
                float cutoff = Mathf.Lerp(.02f, .35f, Mathf.Sin(t * Mathf.PI));
                low += (White() - low) * cutoff;
                float envelope = Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * Mathf.PI);
                float shimmer = Mathf.Sin(i / (float)Rate * Mathf.Lerp(600, 1800, t) * Mathf.PI * 2) * .05f;
                data[i] = (low * .9f + shimmer) * envelope;
            }
            return data;
        }

        internal static AudioClip MakeLatchClick() => Shot("Brass latch", Click(.075f, .6f, new System.Random(77)));
        internal static AudioClip MakeBridgeSteps()
        {
            var noise = new System.Random(404);
            var samples = new float[Rate];
            for (int step=0; step<4; step++)
            {
                int at = (int)(step*.215f*Rate);
                for (int i=0;i<Rate/9;i++)
                {
                    float t = i/(float)Rate;
                    samples[at+i] = (.49f-step*.05f) * Mathf.Exp(-t*41f) *
                        (Mathf.Sin(2*Mathf.PI*(step%2==0 ? 305 : 270)*t) + .24f*((float)noise.NextDouble()-.5f));
                }
            }
            return Shot("Footsteps on the restored bridge",samples);
        }
        internal static AudioClip MakeSeatingClunk() => Shot("Clunk", Thump(.35f, new System.Random(77)));

        private static float[] Click(float seconds, float level, System.Random source)
        {
            var data = new float[(int)(seconds * Rate)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float white = (float)(source.NextDouble() * 2 - 1);
                data[i] = (white * .5f + Mathf.Sin(t * 3200 * Mathf.PI * 2)) * Mathf.Exp(-t * 300) * level;
            }
            return data;
        }

        private static float[] Arpeggio()
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f, 1318.5f };
            var data = new float[(int)(3.2f * Rate)];
            for (int n = 0; n < notes.Length; n++)
            {
                int start = (int)(n * .14f * Rate);
                for (int i = start; i < data.Length; i++)
                {
                    float t = (i - start) / (float)Rate;
                    data[i] += (Mathf.Sin(t * notes[n] * Mathf.PI * 2) + .3f * Mathf.Sin(t * notes[n] * 2 * Mathf.PI * 2))
                        * Mathf.Exp(-t * 1.6f) * .11f * Mathf.Clamp01(t * 300);
                }
            }
            return data;
        }

        private float[] RockImpact()
        {
            var data = new float[(int)(Rate * .42f)];
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float white = White();
                low += (white - low) * .09f;
                float body = Mathf.Sin(2 * Mathf.PI * (92f * t - 80f * t * t)) * Mathf.Exp(-t * 14f) * .47f;
                float snap = (white - low) * Mathf.Exp(-t * 105f) * .25f;
                data[i] = (body + snap + low * Mathf.Exp(-t * 35f) * .26f) * Mathf.Clamp01(t * 600f);
            }
            return data;
        }

        private float[] RockFracture()
        {
            var data = new float[(int)(Rate * .8f)];
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float white = White();
                low += (white - low) * .18f;
                float crack = Mathf.Exp(-t * 26f);
                float debris = (.6f + .4f * Mathf.Sin(t * 280f)) * Mathf.Exp(-t * 8f);
                data[i] = ((white - low) * .23f * crack + low * .26f * debris) * Mathf.Clamp01(t * 480f);
            }
            return data;
        }

        // Crossfade the first and last 50 ms so a loop has no click at its seam.
        private static void Seam(float[] data)
        {
            int fade = Math.Min(data.Length / 4, Rate / 20);
            for (int i = 0; i < fade; i++)
            {
                float w = i / (float)fade;
                int end = data.Length - fade + i;
                float mixed = data[end] * (1 - w) + data[i] * w;
                data[end] = mixed;
            }
        }
    }
}
