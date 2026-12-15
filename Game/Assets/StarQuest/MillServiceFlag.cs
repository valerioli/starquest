using System.Collections.Generic;
using UnityEngine;

namespace StarQuest
{
    internal sealed class MillServiceFlag
    {
        private const float LockTravel = .135f, MaximumTravel = .15f;
        private const float GripRadius = .065f, GuideWidth = .10f;
        private float gripOrigin;
        private enum InputSource { Keyboard, Gamepad, XrController, Hands }
        private InputSource source;
        private Transform grip, mast;
        private Material iron, brass, signal;
        private readonly List<Mesh> meshes = new();

        internal Transform Bench { get; private set; }
        internal bool Held { get; private set; }
        internal bool Locked { get; private set; }
        internal float Travel { get; private set; }
        internal bool Ready => Travel >= LockTravel;

        internal void Ensure(Transform station, Vector3 alongWalkway, GameObject flagModel)
        {
            if (Bench != null)
                return;
            Vector3 forward = Vector3.ProjectOnPlane(alongWalkway, Vector3.up).normalized;
            if (forward.sqrMagnitude < .1f)
                forward = Vector3.ProjectOnPlane(station.forward, Vector3.up).normalized;
            Bench = new GameObject("Service flag draw stand").transform;
            Bench.SetPositionAndRotation(station.position + forward * .39f + Vector3.up * .91f,
                Quaternion.LookRotation(forward.sqrMagnitude > .1f ? forward : Vector3.forward));
            Bench.SetParent(station, true);

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            iron = Surface(shader, new Color(.12f, .15f, .17f), .52f);
            brass = Surface(shader, new Color(.63f, .37f, .14f), .62f);
            signal = Surface(shader, new Color(.95f, .55f, .16f), .1f);
            signal.EnableKeyword("_EMISSION");
            Block(Bench, "Draw stand foot", new Vector3(0, -.90f, 0), new Vector3(.26f, .022f, .19f), iron);
            Block(Bench, "Draw stand column", new Vector3(0, -.49f, 0), new Vector3(.06f, .81f, .06f), iron);
            Block(Bench, "Brass headstock", new Vector3(0, -.078f, 0), new Vector3(.24f, .040f, .125f), brass);
            for (int side = -1; side <= 1; side += 2)
            {
                Block(Bench, "Hoist guide", new Vector3(side * .063f, .043f, .013f), new Vector3(.015f, .23f, .026f), iron);
                Block(Bench, "Guide cap", new Vector3(side * .063f, .164f, .013f), new Vector3(.03f, .019f, .037f), brass);
            }
            Block(Bench, "Lock notch and lamp", new Vector3(.09f, LockTravel, -.009f), new Vector3(.025f, .018f, .023f), signal);
            grip = Block(Bench, "Guided brass flag grip", Vector3.zero, new Vector3(.137f, .03f, .037f), brass);
            Block(grip, "Mast retaining collar", new Vector3(-.052f, .019f, .012f), new Vector3(.032f, .018f, .029f), iron);
            mast = new GameObject("Flag mast travel").transform;
            mast.SetParent(Bench, false);
            var flag = Object.Instantiate(flagModel, mast, false);
            flag.name = "City service flag";
            flag.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.Euler(0, 90f, 0));
            flag.transform.localScale = Vector3.one * .43f;
            flag.SetActive(true);
            Paint();
        }

        internal void Begin(float height)
        {
            if (Locked || Held)
                return;
            Held = true;
            gripOrigin = height - Travel;
        }

        internal void Move(float height)
        {
            if (Held)
                Travel = Mathf.Clamp(height - gripOrigin, 0f, MaximumTravel);
        }

        internal bool Release(bool intentional)
        {
            bool locks = Held && intentional && Ready;
            Held = false;
            return locks;
        }

        internal void Cancel()
        {
            Held = false;
            if (!Locked)
                Travel = 0f;
            Paint();
        }

        internal void Reset()
        {
            Locked = false;
            Cancel();
            Show(false);
        }

        internal void Show(bool visible)
        {
            if (Bench != null)
                Bench.gameObject.SetActive(visible);
        }

        internal void Step(MillInteriorStory story, Camera view, MillPlayerInput input)
        {
            var nextSource = input.UsesHands ? InputSource.Hands : input.IsXr ? InputSource.XrController
                : input.HasController ? InputSource.Gamepad : InputSource.Keyboard;
            if (!story.InInterior || story.Current != MillInteriorStory.Beat.RaiseFlag
                || !MillHandsOn.WithinRepairReach(view.transform.position, Bench) || source != nextSource)
            {
                source = nextSource;
                Cancel();
                return;
            }
            bool release = input.UsesHands ? Track(story, input) : Adjust(input);
            if (release)
                Finish(story);
            else
            {
                if (!Held)
                    Travel = Mathf.MoveTowards(Travel, 0f, Time.unscaledDeltaTime * .66f);
                Paint();
            }
        }

        private bool Track(MillInteriorStory story, MillPlayerInput input)
        {
            if (!story.TryRightGripPoint(input, out Vector3 point))
            {
                Cancel();
                return false;
            }
            Vector3 local = Bench.InverseTransformPoint(point);
            if (!Held && input.FlickDown && Vector3.Distance(grip.position, point) <= GripRadius)
                Begin(local.y);
            if (Mathf.Abs(local.x) > GuideWidth || Mathf.Abs(local.z) > GuideWidth)
            {
                Cancel();
                return false;
            }
            Move(local.y);
            return Held && !input.InteractHeld;
        }

        private bool Adjust(MillPlayerInput input)
        {
            if (!Held)
            {
                if (input.Interact)
                    Begin(Travel);
                return false;
            }
            Move(Travel + input.Adjust.y * Time.unscaledDeltaTime * .19f);
            return input.Interact;
        }

        private void Finish(MillInteriorStory story)
        {
            if (Release(true) && story.CompleteFlagRaise())
            {
                Locked = true;
                Travel = MaximumTravel;
            }
            else
                story.Announce("旗杆还没拉到卡位。灯变绿后再松手。", "reject");
            Paint();
        }

        private void Paint()
        {
            if (Bench == null)
                return;
            grip.localPosition = Vector3.up * Travel;
            mast.localPosition = new Vector3(.037f, .163f + Travel, .012f);
            Color tint = Locked || Held && Ready ? new Color(.14f, .86f, .48f) : new Color(.95f, .55f, .16f);
            signal.color = tint;
            signal.SetColor("_EmissionColor", tint * .7f);
        }

        private static Material Surface(Shader shader, Color color, float metal)
        {
            var result = new Material(shader) { color = color };
            result.SetFloat("_Metallic", metal);
            result.SetFloat("_Smoothness", .41f);
            return result;
        }

        private Transform Block(Transform parent, string name, Vector3 at, Vector3 size, Material material)
        {
            var bevel = new MillBridgeLook.BevelMesh();
            bevel.Block(Vector3.zero, Quaternion.identity, size, .004f);
            var mesh = bevel.Create(name);
            meshes.Add(mesh);
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(parent, false);
            item.transform.localPosition = at;
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            item.GetComponent<MeshRenderer>().sharedMaterial = material;
            return item.transform;
        }

        internal void Dispose()
        {
            if (Bench != null)
                DestroyPart(Bench.gameObject);
            foreach (var mesh in meshes)
                DestroyPart(mesh);
            meshes.Clear();
            foreach (var material in new[] { iron, brass, signal })
                if (material != null)
                    DestroyPart(material);
        }

        private static void DestroyPart(Object item)
        {
            if (Application.isPlaying)
                Object.Destroy(item);
            else
                Object.DestroyImmediate(item);
        }
    }
}
