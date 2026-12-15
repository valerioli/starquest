using UnityEngine;
using UnityEngine.InputSystem;

namespace StarQuest
{
    // Hands-on tabletop assembly and desktop asteroid interaction.
    // * At the table, press on the loose bridge span, the jammed wedge or the short lens and drag it. Drop the span
    //   onto the gap and it seats; pull the wedge well clear of the mechanism and it comes free; set the lens on the
    //   lamp and it clips on (then focus it). A drop anywhere else springs the part back.
    // * Above the Earth the giant hand follows the mouse. Swing it through the asteroid fast to slap it apart.
    public sealed class MillHandsOn : MonoBehaviour
    {
        [SerializeField] private MillInteriorStory story;
        [SerializeField] private Camera view;
        [SerializeField] private Transform span, wedge, lens, lamp, hand, asteroid;

        private Transform held;
        private Vector3 heldRestLocal, grabOffset;
        private float heldHeight;
        private Transform returning;
        private Vector3 returnLocal;
        private Vector3 handRestLocal;
        private Vector2 lastCursor;
        private float swing;
        private bool lensMounted;
        private Vector3 lensRestLocal, wedgeRestLocal;
        private Vector2 padCursor = new(.5f, .5f);
        private Vector3 spanRestLocal;
        private Quaternion spanRestRotation, returnRotation;
        private float gripLastTracked;
        private readonly MillBridgeFit bridgeFit = new();
        private Renderer[] spanRenderers;
        private int fitClicks;
        private readonly MillBearingSlide bearing = new();
        private readonly MillKeySeat positioningKey = new();
        private readonly MillServiceFlag flag = new();
        internal Transform BearingBench => bearing.Bench;
        internal Transform RepairBench
        {
            get
            {
                if (story == null)
                    return null;
                if (story.Current == MillInteriorStory.Beat.RaiseFlag)
                {
                    flag.Ensure(story.Target, story.Target.position - story.BearingStation.position, story.FlagModel);
                    return flag.Bench;
                }
                if (story.Current is not (MillInteriorStory.Beat.AlignBearing or MillInteriorStory.Beat.InsertKey))
                    return null;
                bearing.Ensure(story.BearingStation);
                if (story.Current == MillInteriorStory.Beat.AlignBearing)
                    return bearing.Bench;
                bearing.Show(false);
                positioningKey.Ensure(bearing.Bench);
                return positioningKey.Bench;
            }
        }
        internal static bool WithinRepairReach(Vector3 head, Transform bench)
        {
            if (bench == null) return false;
            Vector3 delta = head - bench.position;
            return Mathf.Abs(delta.y) <= 1.5f && new Vector2(delta.x, delta.z).sqrMagnitude <= .85f * .85f;
        }
        internal Transform BearingLanding => bearing.Landing;
        internal bool HoldingRepairPart => bearing.Held || positioningKey.Held || flag.Held;
        internal bool RepairReady => story.Current switch
        {
            MillInteriorStory.Beat.AlignBearing => bearing.Ready,
            MillInteriorStory.Beat.InsertKey => positioningKey.Ready,
            MillInteriorStory.Beat.RaiseFlag => flag.Ready,
            _ => false
        };
        internal void RememberWedgeRest() => wedgeRestLocal = wedge.localPosition;

        public bool Holding => held != null;
        internal bool HasPartToGrab => Grabbable() != null;
        public string Hint { get; private set; }
        public Vector3 HintAt { get; private set; }

        public void Configure(MillInteriorStory campaign, Camera camera, Transform bridgeSpan, Transform jammedWedge,
            Transform shortLens, Transform scaleLamp, Transform giantHand, Transform rock)
        {
            story = campaign; view = camera; span = bridgeSpan; wedge = jammedWedge; lens = shortLens; lamp = scaleLamp;
            hand = giantHand; asteroid = rock;
        }

        public void VerifyBridgeFit()
        {
            var seat = story.BridgeSeat;
            var fit = new MillBridgeFit();
            var grip = seat.position + Vector3.up * .06f;
            var approach = new Pose(grip, seat.rotation);
            var left = fit.Follow(seat, grip, approach);
            if (fit.Current != MillBridgeFit.Phase.LeftEnd || Quaternion.Angle(left.rotation, seat.rotation) < 1f)
                throw new System.InvalidOperationException("The bridge does not establish a raised, left-end latch.");
            var right = fit.Follow(seat, grip - Vector3.up * .055f, approach);
            if (fit.Current != MillBridgeFit.Phase.Ready || (right.position - seat.position).sqrMagnitude > .00001f)
                throw new System.InvalidOperationException("Lowering the right end did not seat the bridge.");
            var away = new Pose(approach.position + Vector3.right * .3f, approach.rotation);
            fit.Follow(seat, grip + Vector3.right * .3f, away);
            if (fit.Current != MillBridgeFit.Phase.Carrying)
                throw new System.InvalidOperationException("Moving away did not release the bridge latch.");
            var low = new Pose(seat.position + Vector3.up * .017f, seat.rotation);
            fit.Follow(seat, low.position, low);
            var seated = new Pose(seat.position + Vector3.up * .008f, seat.rotation);
            fit.Follow(seat, seated.position, seated);
            if (fit.Current != MillBridgeFit.Phase.Ready || fit.Progress != 1f)
                throw new System.InvalidOperationException("A low grip cannot finish seating the bridge.");

            var rest = new Pose(span.localPosition, span.localRotation);
            spanRestLocal = rest.position;
            spanRestRotation = rest.rotation;
            if (lens != null)
                lensRestLocal = lens.localPosition;
            span.SetPositionAndRotation(seat.position, seat.rotation);
            held = returning = span;
            ResetOnCue("reset");
            if (held != null || returning != null || (span.localPosition - rest.position).sqrMagnitude > .00001f
                || Quaternion.Angle(span.localRotation, rest.rotation) > .01f)
                throw new System.InvalidOperationException("Replay did not clear the current grab and restore the loose span.");
        }

        private void RememberParts()
        {
            handRestLocal = hand != null ? hand.localPosition : Vector3.zero;
            lensRestLocal = lens != null ? lens.localPosition : Vector3.zero;
            wedgeRestLocal = wedge != null ? wedge.localPosition : Vector3.zero;
            if (story != null && span != null)
            {
                Pose looseSpan = story.LooseSpanPose;
                spanRestLocal = looseSpan.position;
                spanRestRotation = looseSpan.rotation;
            }
        }

        private void Awake()
        {
            RememberParts();
            spanRenderers = span != null ? span.GetComponentsInChildren<Renderer>(true) : null;
            if (story != null)
                story.Cue += ResetOnCue;
        }

        private void OnDestroy()
        {
            bearing.Dispose();
            positioningKey.Dispose();
            flag.Dispose();
            if (story != null)
                story.Cue -= ResetOnCue;
        }

        private void ResetOnCue(string cue)
        {
            if (cue != "reset")
                return;
            held = returning = null;
            bearing.Cancel();
            bearing.Show(false);
            positioningKey.Reset();
            flag.Reset();
            bridgeFit.Reset();
            fitClicks = 0;
            lensMounted = false;
            if (lens != null)
                lens.localPosition = lensRestLocal;
            if (wedge != null)
                wedge.localPosition = wedgeRestLocal;
            if (span != null)
                span.SetLocalPositionAndRotation(spanRestLocal, spanRestRotation);
            story.SetBridgeFit(false);
            story.SetBridgePickupHint(default, false);
        }

        private Transform Grabbable()
        {
            return story.Current switch
            {
                MillInteriorStory.Beat.Alert => span,
                MillInteriorStory.Beat.RefitBridge => span,
                MillInteriorStory.Beat.ServiceHatch when wedge != null && wedge.gameObject.activeInHierarchy => wedge,
                MillInteriorStory.Beat.FocusLens when !lensMounted => lens,
                _ => null
            };
        }

        private static float TableScale(Transform t) => t.lossyScale.y;
        private bool OpeningSpan => story.Current == MillInteriorStory.Beat.Alert;

        private Vector3 RestPosition(Transform part) => part == span ? OpeningSpan ? story.SpanSeatLocal : spanRestLocal
            : part == wedge ? wedgeRestLocal : lensRestLocal;

        internal bool TryReachFocus(out Vector3 focus)
        {
            var part = Grabbable();
            focus = default;
            if (part == null)
                return false;
            focus = part == span ? Vector3.Lerp(Bounds(part).center, story.BridgeSeat.position, .55f)
                : part == lens && lamp != null ? Vector3.Lerp(Bounds(part).center, Bounds(lamp).center, .5f)
                : Bounds(part).center;
            return true;
        }

        private void Update()
        {
            var mouse = Mouse.current;
            var input = MillPlayerInput.Read();
            Hint = null;
            if (story == null || view == null || story.IsPaused || story.Transitioning)
            {
                bearing.Cancel();
                positioningKey.Cancel();
                flag.Cancel();
                Drop(false);
                if (story != null)
                    story.SetBridgePickupHint(default, false);
                return;
            }
            bool aligning = story.Current == MillInteriorStory.Beat.AlignBearing;
            bool inserting = story.Current == MillInteriorStory.Beat.InsertKey;
            bool raising = story.Current == MillInteriorStory.Beat.RaiseFlag;
            positioningKey.Show(inserting || positioningKey.Installed && story.Current == MillInteriorStory.Beat.RaiseFlag);
            flag.Show(raising || flag.Locked && story.Current == MillInteriorStory.Beat.ReturnSecond);
            if (!raising && flag.Held) flag.Cancel();
            bearing.Show(aligning);
            if (aligning) { bearing.Step(story, view, input); return; }
            if (bearing.Held) bearing.Cancel();
            if (inserting) { _ = RepairBench; positioningKey.Step(story, view, input, bearing.Bench); return; }
            if (raising) { _ = RepairBench; flag.Step(story, view, input); return; }
            bool desktop = !input.IsXr && !input.HasController && mouse != null;
            Vector2 cursor = desktop ? mouse.position.ReadValue() : Vector2.zero;
            if (story.CurrentWorld == 0)
            {
                if (input.UsesHands)
                    DirectHand(input);
                else if (input.IsXr && story.TryTablePointer(input, out var pointer))
                    Table(pointer, input.FlickDown, input.FlickUp, "扳机");
                else if (!input.IsXr && input.HasController)
                {
                    padCursor += input.Look * (Time.unscaledDeltaTime * .65f);
                    padCursor = Vector2.Max(Vector2.zero, Vector2.Min(Vector2.one, padCursor));
                    Table(view.ViewportPointToRay(padCursor), input.FlickDown, input.FlickUp, "RT");
                }
                else if (desktop)
                    Table(view.ScreenPointToRay(cursor), mouse.leftButton.wasPressedThisFrame,
                        !mouse.leftButton.isPressed, "left mouse");
                else
                    Drop(false);
            }
            else if (desktop && story.Current == MillInteriorStory.Beat.Asteroid)
                Slap(mouse, cursor);
            if (returning != null)
            {
                float blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 10f);
                returning.localPosition = Vector3.Lerp(returning.localPosition, returnLocal, blend);
                returning.localRotation = Quaternion.Slerp(returning.localRotation, returnRotation, blend);
                if ((returning.localPosition - returnLocal).sqrMagnitude < 1e-6f)
                {
                    returning.localPosition = returnLocal;
                    returning.localRotation = returnRotation;
                    returning = null;
                }
            }
            lastCursor = cursor;
        }

        private void DirectHand(MillPlayerInput input)
        {
            var part = Grabbable();
            if (part == null || !part.gameObject.activeInHierarchy || held != null && held != part)
            {
                Drop(false);
                return;
            }
            if (!story.TryRightGripPoint(input, out var grip))
            {
                story.SetBridgePickupHint(default, false);
                if (held != null && Time.unscaledTime - gripLastTracked > .42f)
                {
                    if (held == span)
                        story.Announce("桥件已回到原位。把右手移回视野内，再拿一次。", "reject");
                    Drop(false);
                }
                return;
            }
            gripLastTracked = Time.unscaledTime;
            if (held == null)
            {
                if (part != span && !input.FlickDown)
                    return;
                var bounds = part == span ? Bounds(spanRenderers, part) : Bounds(part);
                float reach = part == span ? .075f : .055f;
                bool reachable = (bounds.ClosestPoint(grip) - grip).sqrMagnitude <= reach * reach;
                if (part == span)
                    story.SetBridgePickupHint(bounds, reachable);
                if (!reachable || !input.FlickDown)
                    return;
                returning = null;
                held = part;
                heldRestLocal = RestPosition(part);
                grabOffset = part.position - grip;
                if (part == span)
                {
                    bridgeFit.Reset();
                    fitClicks = 0;
                    story.SetBridgePickupHint(default, false);
                }
                return;
            }

            // Sample the rendered pinch point directly, in three dimensions, including while releasing.
            if (held == span && !OpeningSpan)
            {
                var from = bridgeFit.Current;
                var pose = bridgeFit.Follow(story.BridgeSeat, grip, new Pose(grip + grabOffset, held.parent.rotation * spanRestRotation));
                held.SetPositionAndRotation(pose.position, pose.rotation);
                story.SetBridgeFitPhase(bridgeFit.Current, bridgeFit.Progress);
                int notch = Mathf.FloorToInt(bridgeFit.Progress * 3f);
                if (notch > fitClicks && notch < 3)
                    story.PulseBridgeFit();
                fitClicks = notch;
                if (from == MillBridgeFit.Phase.Carrying && bridgeFit.Current == MillBridgeFit.Phase.LeftEnd)
                    story.Announce("左端已卡入。继续捏住，往下压右端。", "hold");
            }
            else
                held.position = grip + grabOffset;
            if (!input.InteractHeld)
                Drop(true, true);
        }

        private void Table(Ray ray, bool pressed, bool released, string control)
        {
            var part = Grabbable();
            if (part == null || !part.gameObject.activeInHierarchy)
            {
                Drop(false);
                return;
            }
            if (held == null)
            {
                Hint = OpeningSpan ? $"按住 {control}，拖开黄铜构件" : part == span ? $"Hold {control} · drag the span onto the gap"
                    : part == wedge ? "Drag the wedge out" : "Drag the lens onto the lamp";
                HintAt = part.position;
                var bounds = Bounds(part);
                bounds.Expand(.09f * TableScale(part));
                if (pressed && bounds.IntersectRay(ray))
                {
                    returning = null;
                    held = part;
                    heldRestLocal = RestPosition(part);
                    heldHeight = OpeningSpan || part == wedge ? part.position.y : part == span ? story.BridgeSeat.position.y + .09f * TableScale(part)
                        : part.position.y + .45f * TableScale(part);
                    grabOffset = part.position - Plane(ray, heldHeight);
                    grabOffset.y = 0;
                }
                return;
            }
            Vector3 target = Plane(ray, heldHeight) + grabOffset;
            if (released)
            {
                held.position = target;
                Drop(true);
                return;
            }
            held.position = Vector3.Lerp(held.position, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 22f));
            bool fits = Goal(held, out var goal);
            Hint = OpeningSpan ? (fits ? "松手取下构件" : "继续向外拖动") : fits ? "Release to fit" : held == span ? "Bridge mounts" : null;
            HintAt = goal;
        }

        // Where the held part wants to go, and whether it is close enough to let go there.
        private bool Goal(Transform part, out Vector3 goal)
        {
            float scale = TableScale(part);
            if (part == span)
            {
                goal = story.BridgeSeat.position;
                return OpeningSpan ? story.IsOpeningSpanClear(part.position, false) : story.IsAtBridgeSeat(part.position);
            }
            if (part == wedge)
            {
                goal = part.parent.TransformPoint(heldRestLocal);
                return Flat(part.position - goal) > .7f * scale;
            }
            var lampBounds = Bounds(lamp);
            goal = lampBounds.ClosestPoint(part.position);
            return Flat(part.position - lampBounds.center) < Mathf.Max(lampBounds.extents.x, lampBounds.extents.z) + .25f * scale;
        }

        private void Drop(bool release, bool directHand = false)
        {
            if (held == null)
                return;
            var part = held;
            held = null;
            if (part == span)
            {
                if (OpeningSpan)
                {
                    if (release && story.TryRemoveOpeningSpan(part.position, directHand))
                        return;
                    returning = part;
                    returnLocal = heldRestLocal;
                    returnRotation = story.BridgeSeat.localRotation;
                    return;
                }
                bool ready = !directHand || bridgeFit.Current == MillBridgeFit.Phase.Ready;
                if (release && ready && story.TrySeatBridge(part.position, directHand))
                    return;
                if (release && directHand)
                {
                    string hint = bridgeFit.Current == MillBridgeFit.Phase.LeftEnd
                        ? "左端已对准。压下右端，等两边都变绿再松手。"
                        : "先把桥件移到左侧发光桥座，再压下右端。";
                    story.Announce(hint, "reject");
                }
                bridgeFit.Reset();
                story.SetBridgeFit(false);
            }
            if (part != span && release && Goal(part, out var goal))
            {
                if (part == wedge)
                {
                    part.localPosition = heldRestLocal;
                    story.CompleteWedgePull();
                }
                else
                {
                    lensMounted = true;
                    part.position = goal;
                    story.Announce("镜片已卡上放大灯。调到清晰位置，再确认。", "advance");
                }
                return;
            }
            returning = part;
            returnLocal = heldRestLocal;
            returnRotation = part == span ? spanRestRotation : part.localRotation;
            if (part == span && release && !directHand)
                story.Announce("把桥件移到两道亮起的桥座之间，再松手。", "reject");
        }

        private void Slap(Mouse mouse, Vector2 cursor)
        {
            if (hand == null || asteroid == null)
                return;
            // The hand follows the cursor at its own depth.
            float depth = Vector3.Dot(hand.parent.TransformPoint(handRestLocal) - view.transform.position, view.transform.forward);
            var ray = view.ScreenPointToRay(cursor);
            Vector3 target = ray.GetPoint(depth / Mathf.Max(.2f, Vector3.Dot(ray.direction, view.transform.forward)));
            hand.position = Vector3.Lerp(hand.position, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 22f));
            Vector2 velocity = (cursor - lastCursor) / Mathf.Max(Time.unscaledDeltaTime, 1e-4f);
            swing = Mathf.Lerp(swing, velocity.magnitude, .5f);
            Vector3 rock = view.WorldToScreenPoint(asteroid.position);
            bool over = rock.z > 0 && ((Vector2)rock - cursor).magnitude < Screen.height * .12f;
            Hint = "Swing your hand through the asteroid";
            HintAt = asteroid.position;
            // A fast swing through the rock slaps it apart (no click needed).
            if (over && swing > Screen.height * 1.1f)
                story.Flick(velocity.normalized * 120f, true);
        }

        private static Vector3 Plane(Ray ray, float height)
        {
            float t = Mathf.Abs(ray.direction.y) < 1e-4f ? 0 : (height - ray.origin.y) / ray.direction.y;
            return ray.GetPoint(Mathf.Max(0, t));
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        private static Bounds Bounds(Transform t) => Bounds(t.GetComponentsInChildren<Renderer>(), t);

        private static Bounds Bounds(Renderer[] renderers, Transform t)
        {
            if (renderers == null || renderers.Length == 0) return new Bounds(t.position, Vector3.one * .1f);
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            return b;
        }

        private void OnGUI()
        {
            var input = MillPlayerInput.Read();
            if (Hint == null || view == null || input.IsXr)
                return;
            Vector3 at = view.WorldToScreenPoint(HintAt);
            if (at.z <= 0)
                return;
            MillHud.Begin();
            try
            {
                float s = MillHud.Scale;
                if (input.HasController && story.CurrentWorld == 0)
                {
                    var aim = new Vector2(padCursor.x * Screen.width, (1f - padCursor.y) * Screen.height) / s;
                    MillHud.Ring(aim, 22, new Color(1f, .82f, .48f, .85f));
                    MillHud.Dot(aim, 4, Color.white);
                }
                var anchor = new Vector2(at.x / s, (Screen.height - at.y) / s);
                float pulse = .5f + .5f * Mathf.Sin(Time.unscaledTime * 3.4f);
                MillHud.Glow(anchor, 46 + pulse * 12, new Color(1f, .78f, .36f, .25f + .15f * pulse));
                MillHud.Diamond(anchor, 12, MillHud.Gold);
                float w = MillHud.PromptText.CalcSize(new GUIContent(Hint)).x + 34;
                var rect = new Rect(anchor.x - w * .5f, anchor.y - 66, w, 36);
                MillHud.Accent(new Rect(anchor.x - .75f, rect.yMax + 2, 1.5f, anchor.y - rect.yMax - 10), new Color(1f, .8f, .45f, .6f));
                GUI.Box(rect, GUIContent.none, MillHud.ChipBox);
                GUI.Label(rect, Hint, MillHud.PromptCentred);
            }
            finally { MillHud.End(); }
        }
    }
}
