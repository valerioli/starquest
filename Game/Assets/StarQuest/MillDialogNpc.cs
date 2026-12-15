using UnityEngine;

namespace StarQuest
{
    // A named speaker (Inés, Rafael, Sebastián, the clockmaker, the photographer). When one of their prompts is on
    // screen they first turn toward what they are talking about and indicate it, then settle into a restrained
    // listening pose, facing the player with the head following them. Outside their beats, or when they are not in
    // the current world or not on screen, they idle at rest and only the prompt shows.
    public sealed class MillDialogNpc : MonoBehaviour
    {
        [SerializeField] private MillInteriorStory story;
        [SerializeField] private MillRigWalker rig;
        [SerializeField] private Transform player, indicate;
        [SerializeField] private MillInteriorStory.Beat[] beats;
        [SerializeField] private int world;
        private Quaternion rest;
        private float spoken = -1f;
        private float respondingUntil;
        private Renderer[] bodies;

        internal string SpeakerName => name.StartsWith("ShadowPhotographer") || name.StartsWith("Photographer")
            ? "Photographer" : name.Replace(" (speaker)", "");
        internal string Greeting => SpeakerName switch
        {
            "Ines" => "带好你的缩放灯。我们运河边见。",
            "Rafael" => "找传动桥？从东边的楼梯上去就到了。",
            "Sebastian" => "传动轴稍微歪一点，整座磨坊都得停。",
            "Clockmaker" => "等飞轮转起来，把灯拿到我这儿来。",
            "Photographer" => "留意天上那个黑点。我拍的底片能看出它往哪儿走。",
            _ => "当心脚下的台阶。"
        };
        internal void Respond(float seconds) => respondingUntil = Time.unscaledTime + seconds;

        public void Configure(MillInteriorStory campaign, MillRigWalker character, Transform listener, Transform subject,
            int storyWorld, params MillInteriorStory.Beat[] talkBeats)
        {
            story = campaign; rig = character; player = listener; indicate = subject; world = storyWorld; beats = talkBeats;
        }

        private void Start()
        {
            rest = transform.rotation;
            bodies = GetComponentsInChildren<Renderer>();
        }

        private bool Speaking()
        {
            if (story == null || story.CurrentWorld != world || story.Transitioning)
                return false;
            if (Time.unscaledTime < respondingUntil)
                return true;
            foreach (var beat in beats)
                if (story.Current == beat)
                    return true;
            return false;
        }

        private bool Visible()
        {
            foreach (var body in bodies)
                if (body != null && body.isVisible)
                    return true;
            return false;
        }

        private void Update()
        {
            if (rig == null || player == null)
                return;
            bool speaking = Speaking() && Visible();
            spoken = speaking ? (spoken < 0 ? 0 : spoken + Time.deltaTime) : -1f;
            bool indicating = speaking && spoken < 3f && indicate != null;
            Vector3 toPlayer = Vector3.ProjectOnPlane(player.position - transform.position, Vector3.up);
            Vector3 toSubject = indicate != null ? Vector3.ProjectOnPlane(indicate.position - transform.position, Vector3.up) : toPlayer;
            Vector3 face = indicating ? toSubject : toPlayer;
            Quaternion target = !speaking || face.sqrMagnitude < 1e-4f ? rest : Quaternion.LookRotation(face, Vector3.up);
            rig.Turning = Quaternion.Angle(transform.rotation, target) > 8f;
            transform.rotation = Quaternion.Slerp(transform.rotation, target, Mathf.Clamp01(Time.deltaTime * 2.5f));
            rig.Speed = 0f;
            rig.Gesture = indicating && !rig.Turning;
            rig.PointAt = indicate;
            rig.Follow = speaking && !indicating ? player : null;
        }
    }
}
