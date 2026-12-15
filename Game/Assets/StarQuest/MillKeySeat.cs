using System.Collections.Generic;
using UnityEngine;

namespace StarQuest
{
    // The square-shouldered key enters from above. Slot alignment and insertion depth are independent of input.
    internal sealed class MillKeySeat
    {
        private static readonly Vector3[] Rests = { new(-.14f, .026f, -.025f), new(-.045f, .026f, -.025f) };
        private static readonly Vector3 Socket = new(.09f, .016f, -.025f);
        private const float MouthHeight = .064f;
        private const float FitRadius = .024f;
        private int selected, held = -1;
        private bool entered, usedHands;
        private Vector3 pose, grabOffset;
        private Transform bench, selection;
        private readonly Transform[] keys = new Transform[2];
        private readonly List<Mesh> meshes = new();
        private Material iron, brass, steel, signal;

        internal bool Installed { get; private set; }
        internal bool Held => held >= 0;
        internal Transform Bench => bench;
        private bool AtSocket => Flat(pose - Socket) <= FitRadius;
        internal bool Ready => held == 0 && entered && AtSocket && pose.y <= Socket.y + .008f;

        internal void Begin(int index, Vector3 grip)
        {
            if (Installed || held >= 0 || index < 0 || index >= Rests.Length)
                return;
            selected = held = index;
            pose = Rests[index];
            grabOffset = pose - grip;
            entered = false;
        }

        internal void Move(Vector3 grip)
        {
            if (held < 0)
                return;
            pose = grip + grabOffset;
            pose.y = Mathf.Max(Socket.y, pose.y);
            if (!AtSocket)
                entered = false;
            else if (held == 0 && pose.y >= MouthHeight)
                entered = true;
            else if (!entered)
                pose.y = Mathf.Max(pose.y, MouthHeight - .012f);
        }

        internal bool Release(bool intentional)
        {
            bool fits = intentional && Ready;
            held = -1;
            entered = false;
            return fits;
        }

        internal void Cancel()
        {
            Release(false);
            Paint();
        }

        internal void Reset()
        {
            Installed = false;
            selected = 0;
            Cancel();
            Show(false);
        }

        internal void Show(bool visible)
        {
            if (bench != null)
                bench.gameObject.SetActive(visible);
        }

        internal void Ensure(Transform bearingBench)
        {
            if (bench != null)
                return;
            bench = new GameObject("Positioning key bench").transform;
            bench.SetPositionAndRotation(bearingBench.position + bearingBench.right * .16f, bearingBench.rotation);
            bench.SetParent(bearingBench.parent, true);

            var shader = Shader.Find("Universal Render Pipeline/Lit");
            iron = Surface(shader, new Color(.12f, .145f, .16f), .55f);
            brass = Surface(shader, new Color(.68f, .42f, .15f), .68f);
            steel = Surface(shader, new Color(.22f, .50f, .64f), .55f);
            signal = Surface(shader, new Color(.92f, .58f, .16f), .1f);
            signal.EnableKeyword("_EMISSION");

            Block(bench, "Workbench foot", new Vector3(0, -.89f, 0), new Vector3(.26f, .023f, .20f), iron);
            Block(bench, "Workbench column", new Vector3(0, -.47f, 0), new Vector3(.052f, .84f, .052f), iron);
            Block(bench, "Machined fixture bed", new Vector3(-.013f, -.027f, -.025f), new Vector3(.34f, .04f, .17f), iron);
            Block(bench, "Front brass trim", new Vector3(-.013f, -.021f, -.108f), new Vector3(.31f, .012f, .006f), brass);
            Block(bench, "Recessed key rest", new Vector3(-.097f, -.005f, -.025f), new Vector3(.164f, .006f, .097f), iron);
            for (int side = -1; side <= 1; side += 2)
            {
                Block(bench, "Socket stop", Socket + new Vector3(side * .029f, -.006f, 0),
                    new Vector3(.014f, .037f, .063f), brass);
                Block(bench, "Socket shoulder", Socket + new Vector3(0, -.013f, side * .031f),
                    new Vector3(.069f, .022f, .012f), brass);
                Piece(PrimitiveType.Cylinder, bench, "Socket bolt", Socket + new Vector3(side * .031f, .015f, 0),
                    new Vector3(.011f, .003f, .011f), steel);
            }
            Block(bench, "Square keywell", Socket - Vector3.up * .016f, new Vector3(.046f, .006f, .048f), iron);
            Block(bench, "Insertion indicator", Socket + new Vector3(0, -.007f, -.053f), new Vector3(.036f, .007f, .009f), signal);
            selection = Block(bench, "Selected key rest mark", Vector3.zero, new Vector3(.046f, .004f, .007f), signal);

            for (int i = 0; i < keys.Length; i++)
            {
                keys[i] = new GameObject(i == 0 ? "Square brass positioning key" : "Round steel pin").transform;
                keys[i].SetParent(bench, false);
            }
            Block(keys[0], "Square stem", Vector3.zero, new Vector3(.031f, .038f, .031f), brass);
            Block(keys[0], "Crossbar", Vector3.up * .022f, new Vector3(.057f, .016f, .035f), brass);
            Block(keys[0], "Crossbar grip inset", Vector3.up * .030f, new Vector3(.036f, .004f, .006f), iron);
            Piece(PrimitiveType.Cylinder, keys[1], "Round stem", Vector3.zero, new Vector3(.037f, .018f, .037f), steel);
            Piece(PrimitiveType.Cylinder, keys[1], "Round cap", Vector3.up * .022f, new Vector3(.049f, .007f, .049f), steel);
            Paint();
        }

        internal void Step(MillInteriorStory story, Camera view, MillPlayerInput input, Transform bearingBench)
        {
            if (bearingBench == null)
                return;
            Ensure(bearingBench);
            Show(true);
            if (!story.InInterior || story.Current != MillInteriorStory.Beat.InsertKey
                || !MillHandsOn.WithinRepairReach(view.transform.position, bench) || usedHands != input.UsesHands)
            {
                usedHands = input.UsesHands;
                Cancel();
                return;
            }

            bool release = input.UsesHands ? Track(story, input) : Adjust(input);
            if (release)
                Finish(story);
            else
                Paint();
        }

        private void Finish(MillInteriorStory story)
        {
            bool wrongKey = held == 1;
            if (Release(true) && story.CompleteKeyInsertion())
                Installed = true;
            else
                story.Announce(wrongKey ? "圆形销对不上方孔。试试有横肩的定位键。"
                    : "从槽口正上方压到底，指示灯变绿后再松手。", "reject");
            Paint();
        }

        private bool Track(MillInteriorStory story, MillPlayerInput input)
        {
            if (!story.TryRightGripPoint(input, out var point))
            {
                Cancel();
                return false;
            }
            Vector3 local = bench.InverseTransformPoint(point);
            if (held < 0 && input.FlickDown)
            {
                float square = Vector3.Distance(local, Rests[0] + Vector3.up * .022f);
                float round = Vector3.Distance(local, Rests[1] + Vector3.up * .022f);
                if (Mathf.Min(square, round) <= .055f)
                    Begin(square <= round ? 0 : 1, local);
            }
            Move(local);
            return held >= 0 && !input.InteractHeld;
        }

        private bool Adjust(MillPlayerInput input)
        {
            if (held < 0)
            {
                if (Mathf.Abs(input.Adjust.x) > .45f)
                    selected = input.Adjust.x > 0 ? 1 : 0;
                if (input.Interact)
                    Begin(selected, Rests[selected]);
                return false;
            }
            Vector3 next = pose + (Vector3)input.Adjust * (.16f * Time.unscaledDeltaTime);
            next.x = Mathf.Clamp(next.x, Rests[0].x, Socket.x);
            next.y = Mathf.Clamp(next.y, Socket.y, .14f);
            Move(next);
            return input.Interact;
        }

        private void Paint()
        {
            if (bench == null)
                return;
            for (int i = 0; i < keys.Length; i++)
                keys[i].localPosition = Installed && i == 0 ? Socket : held == i ? pose : Rests[i];
            selection.localPosition = new Vector3(Rests[selected].x, -.001f, -.08f);
            selection.gameObject.SetActive(!usedHands && !Installed && held < 0);
            Color tint = Ready || Installed ? new Color(.21f, .92f, .54f)
                : held == 1 && AtSocket ? new Color(.92f, .23f, .10f) : new Color(.92f, .58f, .16f);
            signal.color = tint;
            signal.SetColor("_EmissionColor", tint * .65f);
        }

        private static float Flat(Vector3 point) => new Vector2(point.x, point.z).magnitude;

        private static Material Surface(Shader shader, Color color, float metal)
        {
            var mat = new Material(shader) { color = color };
            mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_Smoothness", .43f);
            return mat;
        }

        private Transform Block(Transform parent, string name, Vector3 at, Vector3 size, Material mat)
        {
            var shape = new MillBridgeLook.BevelMesh();
            shape.Block(Vector3.zero, Quaternion.identity, size, .005f);
            var mesh = shape.Create(name);
            meshes.Add(mesh);
            var item = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            item.transform.SetParent(parent, false);
            item.transform.localPosition = at;
            item.GetComponent<MeshFilter>().sharedMesh = mesh;
            item.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return item.transform;
        }

        private static Transform Piece(PrimitiveType shape, Transform parent, string name, Vector3 at, Vector3 size, Material mat)
        {
            var item = GameObject.CreatePrimitive(shape);
            item.name = name;
            item.transform.SetParent(parent, false);
            item.transform.localPosition = at;
            item.transform.localScale = size;
            item.GetComponent<Collider>().enabled = false;
            item.GetComponent<Renderer>().sharedMaterial = mat;
            return item.transform;
        }

        internal void Dispose()
        {
            if (bench != null)
                Object.Destroy(bench.gameObject);
            foreach (var mesh in meshes)
                Object.Destroy(mesh);
            foreach (var material in new[] { iron, brass, steel, signal })
                if (material != null)
                    Object.Destroy(material);
        }
    }
}
