using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace StarQuest
{
    public sealed class MillSpokenDialogue : MonoBehaviour
    {
        private const string Folder = "StarQuestDialogue/";

        [Serializable] private sealed class Script { public Line[] lines; }
        [Serializable] private sealed class Line
        {
            public string beat, role, zh, resident;
            public int ordinal;
            public MouthCue[] mouth;
        }
        [Serializable] private struct MouthCue { public int ms, shape; }

        private readonly Dictionary<MillInteriorStory.Beat, Line> script = new();
        private readonly Dictionary<string, Line> byId = new();
        private readonly Dictionary<(string, int), Line> residents = new();
        private readonly Dictionary<Transform, MillDialogueMouth> actorMouths = new();
        private readonly Dictionary<string, MillDialogueMouth> mouths = new();
        [SerializeField] private MillInteriorStory story;
        private AudioSource voice;
        [SerializeField] private Camera view;
        private MillInteriorStory.Beat? previousBeat;
        private bool suspended;
        private Line line;
        private MillDialogueMouth mouth;
        private int cue;

        private GUIStyle label;
        private Text headsetCaption;

        internal bool IsSpeaking => voice != null && voice.isPlaying;

        public void Configure(MillInteriorStory campaign, Camera camera)
        {
            story = campaign;
            view = camera;
        }

        private void Start()
        {
            var source = Resources.Load<TextAsset>(Folder + "cues");
            if (story == null || source == null)
            {
                enabled = false;
                return;
            }
            foreach (var entry in JsonUtility.FromJson<Script>(source.text).lines)
            {
                byId.Add(entry.beat, entry);
                if (!string.IsNullOrEmpty(entry.resident))
                    residents.Add((entry.resident, entry.ordinal), entry);
                if (Enum.TryParse(entry.beat, out MillInteriorStory.Beat beat))
                    script.Add(beat, entry);
            }

            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            foreach (var speaker in FindObjectsByType<MillDialogNpc>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                string role = speaker.SpeakerName;
                var actorMouth = new MillDialogueMouth(speaker.transform);
                actorMouths[speaker.transform] = actorMouth;
                if (!mouths.ContainsKey(role))
                    mouths.Add(role, actorMouth);
            }
        }

        internal float TalkTo(MillDialogNpc speaker)
        {
            if (voice == null || story.Transitioning || story.IsPaused)
                return 0f;
            if (!script.TryGetValue(story.Current, out var response) || response.role != speaker.SpeakerName)
                byId.TryGetValue("Greet" + speaker.SpeakerName, out response);
            return PlayResponse(response, speaker.transform);
        }

        internal float TalkToResident(MillStreetLife.Walker walker, Vector3 player)
        {
            if (voice == null || story.Transitioning || story.IsPaused)
                return 0f;
            int ordinal = walker.nextLine % walker.lines.Length + 1;
            MillStreetLife.Talk(walker, player);
            residents.TryGetValue((walker.displayName, ordinal), out var response);
            float duration = PlayResponse(response, walker.figure != null ? walker.figure : walker.body);
            walker.talkUntil = Time.time + Mathf.Max(1f, duration);
            return duration;
        }

        private float PlayResponse(Line response, Transform actor)
        {
            if (response == null) return 0f;
            var clip = Resources.Load<AudioClip>(Folder + response.beat);
            if (clip == null) return 0f;
            StopLine();
            previousBeat = story.Current;
            line = response;
            voice.clip = clip;
            if (!actorMouths.TryGetValue(actor, out mouth))
                actorMouths.Add(actor, mouth = new MillDialogueMouth(actor));
            voice.Play();
            return clip.length;
        }
        private void Update()
        {
            if (voice == null)
                return;
            if (story.Transitioning)
            {
                StopLine();
                return;
            }
            if (story.IsPaused)
            {
                if (voice.isPlaying)
                {
                    voice.Pause();
                    suspended = true;
                }
                if (mouth != null)
                    mouth.SetShape(0);
                ShowHeadsetCaption(null);
                return;
            }
            if (suspended)
            {
                voice.UnPause();
                suspended = false;
            }
            if (story.Current != previousBeat)
            {
                StopLine();
                previousBeat = story.Current;
                if (script.TryGetValue(story.Current, out line))
                {
                    voice.clip = Resources.Load<AudioClip>(Folder + line.beat);
                    mouths.TryGetValue(line.role, out mouth);
                    if (voice.clip != null)
                        voice.Play();
                }
            }

            if (!voice.isPlaying || line == null)
            {
                StopLine();
                return;
            }
            int milliseconds = (int)(1000L * voice.timeSamples / voice.clip.frequency);
            while (cue + 1 < line.mouth.Length && line.mouth[cue + 1].ms <= milliseconds)
                cue++;
            if (mouth != null)
                mouth.SetShape(cue < 0 ? 0 : line.mouth[cue].shape);
            ShowHeadsetCaption(line.zh);
        }

        private void StopLine()
        {
            if (voice.isPlaying || suspended)
                voice.Stop();
            suspended = false;
            cue = -1;
            mouth?.SetShape(0);
            mouth = null;
            line = null;
            ShowHeadsetCaption(null);
        }

        private Font CaptionFont() => MillChineseFont.Face;

        private void OnGUI()
        {
            if (line == null || voice == null || !voice.isPlaying || XRSettings.isDeviceActive)
                return;
            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true, font = CaptionFont() };
            label.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height * .027f), 18, 42);
            // The HUD keeps everything else above this band (MillHud.CaptionTop), so captions never cover a button.
            float top = Screen.height * .845f;
            var rect = new Rect(Screen.width * .12f, top, Screen.width * .76f, Mathf.Min(label.fontSize * 2.6f, Screen.height - top - 8));
            var before = GUI.color;
            GUI.color = Color.white;
            MillHud.CaptionBackdrop(new Rect(rect.x - Screen.width * .06f, rect.y - 6, rect.width + Screen.width * .12f, rect.height + 12));
            label.normal.textColor = new Color(0, 0, 0, .9f);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 2, rect.width, rect.height), line.zh, label);
            label.normal.textColor = new Color(1f, .96f, .88f);
            GUI.Label(rect, line.zh, label);
            GUI.color = before;
        }

        private void ShowHeadsetCaption(string subtitle)
        {
            if (!XRSettings.isDeviceActive || view == null)
                return;
            if (headsetCaption == null && subtitle != null)
            {
                var card = new GameObject("Chinese dialogue caption", typeof(RectTransform), typeof(Canvas), typeof(Image));
                var canvas = card.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.WorldSpace;
                canvas.worldCamera = view;
                card.transform.SetParent(view.transform, false);
                card.transform.localPosition = new Vector3(0f, -.44f, 1.65f);
                card.transform.localScale = Vector3.one * .00135f;
                var rect = card.GetComponent<RectTransform>();
                rect.sizeDelta = new Vector2(680, 84);
                var panel = card.GetComponent<Image>();
                panel.color = new Color(0, 0, 0, .76f);
                panel.raycastTarget = false;
                var text = new GameObject("Line", typeof(RectTransform), typeof(Text));
                text.transform.SetParent(card.transform, false);
                var fill = text.GetComponent<RectTransform>();
                fill.anchorMin = Vector2.zero;
                fill.anchorMax = Vector2.one;
                fill.offsetMin = new Vector2(16, 5);
                fill.offsetMax = new Vector2(-16, -5);
                headsetCaption = text.GetComponent<Text>();
                headsetCaption.font = CaptionFont();
                headsetCaption.alignment = TextAnchor.MiddleCenter;
                headsetCaption.fontSize = 28;
                headsetCaption.raycastTarget = false;
            }
            if (headsetCaption != null)
            {
                headsetCaption.transform.parent.gameObject.SetActive(subtitle != null);
                headsetCaption.text = subtitle;
            }
        }
    }
}
