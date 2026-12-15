using System;
using UnityEngine;

namespace StarQuest
{
    public sealed class GearTownConversation : MonoBehaviour
    {
        [SerializeField] GearTownCampaign campaign;
        [SerializeField] Camera view;
        [SerializeField] AudioSource first, second;
        [SerializeField] AudioClip firstLine, secondLine;
        [SerializeField] string firstCaption, secondCaption;
        internal AudioClip OriginalFirst => firstLine;
        internal void SeatPair(AudioSource a,AudioSource b){first=a;second=b;}
        internal void ReplaceSecond(AudioClip clip,string caption){ if(clip!=null && !string.IsNullOrWhiteSpace(caption)){secondLine=clip; secondCaption=caption;} }
        internal void ReplaceFirst(AudioClip clip,string caption)
        {
            if(clip==null || string.IsNullOrWhiteSpace(caption))return;
            firstLine=clip;
            firstCaption=caption;
        }

        float nextLine;
        int linesStarted;
        internal int LinesStarted => linesStarted;
        internal string Caption => !Attended || campaign.PromptSpeaking ? null
            : first.isPlaying ? firstCaption : second.isPlaying ? secondCaption : null;
        internal bool Speaking => first.isPlaying || second.isPlaying;
        internal int Station { get; private set; }
        internal Vector3 SpeakerPoint => (first.isPlaying || linesStarted == 0 ? first : second).transform.position + Vector3.up * 1.35f;
        internal bool Attended => campaign.ResidentSiteActive(Station) &&
            (view.transform.position - transform.position).sqrMagnitude < 18f &&
            (InAttentionCone(SpeakerPoint) || InAttentionCone(campaign.ResidentWorkPoint(Station)));

        bool InAttentionCone(Vector3 point) =>
            Vector3.Dot(view.transform.forward, (point-view.transform.position).normalized) > .65f;

        void Start() => Station = campaign.NearestResidentStation(transform.position);

        internal void ResetExchange()
        {
            first.Stop();
            second.Stop();
            linesStarted = 0;
            nextLine = Time.unscaledTime + 2.2f;
        }

        public void Configure(GearTownCampaign game, Camera eye, Transform a, Transform b, string aCue, string bCue)
        {
            campaign = game;
            view = eye;
            first = SpatialSource(a);
            second = SpatialSource(b);
            firstLine = Resources.Load<AudioClip>("StarQuestDialogue/" + aCue);
            secondLine = Resources.Load<AudioClip>("StarQuestDialogue/" + bCue);
            firstCaption = ReadCaption(aCue);
            secondCaption = ReadCaption(bCue);
        }

        static AudioSource SpatialSource(Transform actor)
        {
            var source = actor.gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1;
            source.minDistance = .8f;
            source.maxDistance = 5;
            source.volume = .7f;
            return source;
        }

        [Serializable] sealed class CueSheet { public CaptionLine[] lines; }
        [Serializable] internal sealed class CaptionLine { public string beat, zh; public MouthCue[] mouth; }
        [Serializable] internal struct MouthCue { public int ms, shape; }
        static CueSheet sheet;

        internal static string ReadCaption(string cue) => ReadLine(cue)?.zh;

        internal static CaptionLine ReadLine(string cue)
        {
            if (string.IsNullOrEmpty(cue)) return null;
            if (sheet == null)
            {
                var source = Resources.Load<TextAsset>("StarQuestDialogue/cues");
                if (source != null) sheet = JsonUtility.FromJson<CueSheet>(source.text);
            }
            return sheet?.lines == null ? null : Array.Find(sheet.lines, x => x.beat == cue);
        }

        void Update() => StepSpeech(Time.unscaledTime);

        internal void StepSpeech(float now)
        {
            if (!Attended || campaign.PromptSpeaking)
            {
                if (Speaking) { first.Stop(); second.Stop(); }
                nextLine = now + 2.2f;
                return;
            }
            if (linesStarted >= 2 || firstLine == null || secondLine == null || Speaking || now < nextLine) return;
            AudioSource speaker = linesStarted == 0 ? first : second;
            speaker.clip = linesStarted == 0 ? firstLine : secondLine;
            linesStarted++;
            speaker.Play();
            nextLine = now + speaker.clip.length + .55f;
        }
    }
}
