using UnityEngine;

namespace StarQuest
{
    // One constrained, metre-scale action; time held never contributes to completion.
    internal sealed class MillBearingSlide
    {
        internal float Travel { get; private set; }
        internal bool Held { get; private set; }
        internal bool Ready => Mathf.Abs(Travel - .12f) <= .012f;
        internal Transform Bench => rail;
        internal Transform Landing { get; private set; }
        private float grabX;
        private bool usedHands;
        private Transform rail, grip;
        private Material brass, indicator;

        internal void Begin(float x) { Held = true; grabX = x - Travel; }
        internal void Move(float x) { if (Held) Travel = Mathf.Clamp(x - grabX, 0f, .18f); }
        internal bool Release(bool valid)
        {
            bool result = Held && valid && Ready;
            Held = false;
            if (!result) Travel = 0f;
            Paint();
            return result;
        }
        internal void Cancel() { Held = false; Travel = 0; Paint(); }
        internal void Show(bool active) { if (rail != null) rail.gameObject.SetActive(active); }

        internal void Ensure(Transform station)
        {
            if (rail != null) return;
            rail = new GameObject("Bearing alignment slide").transform;
            rail.SetParent(station, false);
            rail.localScale = new Vector3(1f / station.lossyScale.x, 1f / station.lossyScale.y, 1f / station.lossyScale.z);
            Transform landing = null;
            float nearest = float.MaxValue;
            foreach (var marker in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (marker.name is "SQ_Path_RepairWest" or "SQ_Probe_Inspection")
                {
                    float distance = (marker.position - station.position).sqrMagnitude;
                    if (distance < nearest) { nearest = distance; landing = marker; }
                }
            Landing = landing;
            Vector3 forward = landing != null ? Vector3.ProjectOnPlane(station.position - landing.position, Vector3.up).normalized : station.forward;
            rail.rotation = Quaternion.LookRotation(forward.sqrMagnitude > .1f ? forward : Vector3.forward);
            rail.position = landing != null ? landing.position + forward * .4f + Vector3.up * .9f
                : station.position + Vector3.up * .9f;
            brass = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            brass.color = new Color(.55f, .32f, .10f);
            indicator = new Material(brass);
            Transform Piece(string name, Vector3 at, Vector3 size, Material mat)
            {
                var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
                obj.name = name;
                obj.transform.SetParent(rail, false);
                obj.transform.localPosition = at;
                obj.transform.localScale = size;
                obj.GetComponent<Collider>().enabled = false;
                obj.GetComponent<Renderer>().sharedMaterial = mat;
                return obj.transform;
            }
            Piece("Bearing pedestal", new Vector3(.08f, -.47f, 0), new Vector3(.055f, .86f, .055f), brass);
            Piece("Pedestal foot", new Vector3(.08f, -.89f, 0), new Vector3(.20f, .025f, .18f), brass);
            Piece("Slide bed", new Vector3(.08f, -.035f, 0), new Vector3(.25f, .025f, .08f), brass);
            Piece("Alignment mark", new Vector3(.12f, -.018f, 0), new Vector3(.012f, .012f, .09f), indicator);
            grip = Piece("Bearing grip", Vector3.zero, new Vector3(.045f, .05f, .065f), brass);
            Paint();
        }
        private void Paint()
        {
            if (grip == null) return;
            grip.localPosition = Vector3.right * Travel;
            indicator.color = Ready ? new Color(.15f, .85f, .4f) : new Color(1f, .65f, .15f);
        }
        internal void Step(MillInteriorStory story, Camera view, MillPlayerInput input)
        {
            Ensure(story.Target);
            Show(true);
            if (!story.InInterior || story.Current != MillInteriorStory.Beat.AlignBearing
                || !MillHandsOn.WithinRepairReach(view.transform.position, rail))
            { Cancel(); return; }
            if (usedHands != input.UsesHands) { usedHands = input.UsesHands; Cancel(); return; }
            bool release = false;
            if (input.UsesHands)
            {
                // Never interpret tracking loss or reacquisition as an intentional release.
                if (!story.TryRightGripPoint(input, out var point)) { Cancel(); return; }
                var local = rail.InverseTransformPoint(point);
                if (!Held)
                {
                    if (!input.FlickDown || Vector3.Distance(point, grip.position) > .065f) return;
                    Begin(local.x);
                }
                if (Mathf.Abs(local.y) > .12f || Mathf.Abs(local.z) > .12f) { Cancel(); return; }
                Move(local.x);
                release = !input.InteractHeld;
            }
            else
            {
                if (!Held) Begin(Travel);
                Move(Travel + input.Adjust.x * Time.unscaledDeltaTime * .09f);
                release = input.Interact;
            }
            Paint();
            if (release)
            {
                if (Release(true)) story.CompleteBearingSlide();
                else story.Announce("滑块还没对齐。重新拉到刻线变绿，再松开确认。", "reject");
            }
        }
        internal void Dispose()
        {
            if (rail != null) Object.Destroy(rail.gameObject);
            if (brass != null) Object.Destroy(brass);
            if (indicator != null) Object.Destroy(indicator);
        }
    }
}
