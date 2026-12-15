using System;
using UnityEngine;

namespace StarQuest
{
    // Ambient traffic in the tabletop boroughs: townsfolk on the pavements and period vehicles on the carriageways,
    // following fixed street paths (no navigation work anywhere near the player's route). Vehicles keep their
    // distance, yield at the zebra by the square and turn at the street ends; townsfolk walk alone or in pairs,
    // stop at shops and market stalls, carry parcels, and some stop to look up at the mill when the alarm sounds.
    // Actors near the camera update every frame, distant ones every third frame.
    public sealed class MillStreetLife : MonoBehaviour
    {
        [Serializable]
        public sealed class Route
        {
            public Vector3[] points;
            public bool loop;
            [NonSerialized] public float[] lengths;
            [NonSerialized] public float total;
        }

        [Serializable]
        public sealed class Walker
        {
            public Transform body, figure;
            public MillRigWalker rig;          // skeletal walk; when absent the figure falls back to a step bob
            public int route;
            public float distance, speed, side, pauseChance, phase;
            public bool reverse, curious;
            public string displayName;         // residents you can talk to (E): a name and a few lines of their own
            public string[] lines;
            [NonSerialized] public float waiting, nextStopAt, talkUntil;
            [NonSerialized] public int nextLine;
            [NonSerialized] public Vector3 talkTo;
            [NonSerialized] public Vector3 pathPosition;
        }

        [Serializable]
        public sealed class Vehicle
        {
            public Transform body;
            public Transform[] wheels;
            public MillRigWalker pusher;       // the costermonger walking behind a barrow
            public float wheelRadius, length, cruise, distance;
            public int route;
            [NonSerialized] public float speed;
        }

        [SerializeField] private MillInteriorStory story;
        [SerializeField] private Route[] routes;
        [SerializeField] private Walker[] walkers;
        [SerializeField] private Vehicle[] vehicles;
        [SerializeField] private Rect crossing;            // tray-space x/z rectangle of the zebra by the square
        [SerializeField] private Vector3 millFront;
        private int frame;
        private float farTime;

        public int Walkers => walkers?.Length ?? 0;
        private static readonly System.Collections.Generic.List<MillStreetLife> active = new();
        private void OnEnable() { if (!active.Contains(this)) active.Add(this); }
        private void OnDisable() => active.Remove(this);

        // The nearest resident who can talk, within reach of a player standing at a world position.
        public static Walker Nearest(Vector3 feet, float reach, out MillStreetLife owner)
        {
            owner = null;
            Walker best = null;
            float bestDistance = reach * reach;
            foreach (var life in active)
            {
                if (life == null || life.walkers == null || !life.isActiveAndEnabled) continue;
                foreach (var walker in life.walkers)
                {
                    if (walker.lines == null || walker.lines.Length == 0 || walker.body == null) continue;
                    Vector3 offset = walker.body.position - feet;
                    if (Mathf.Abs(offset.y) > .9f || offset.sqrMagnitude >= bestDistance) continue;
                    bestDistance = offset.sqrMagnitude;
                    best = walker;
                    owner = life;
                }
            }
            return best;
        }

        // The resident stops, turns to the player, gestures, and says their next line (returned for the caption).
        public static string Talk(Walker walker, Vector3 player)
        {
            string line = walker.lines[walker.nextLine % walker.lines.Length];
            walker.nextLine++;
            walker.talkUntil = Time.time + 5f;
            walker.talkTo = player;
            return line;
        }
        public int Vehicles => vehicles?.Length ?? 0;

        public void Configure(MillInteriorStory campaign, Route[] streetRoutes, Walker[] people, Vehicle[] traffic, Rect zebra, Vector3 mill)
        {
            story = campaign; routes = streetRoutes; walkers = people; vehicles = traffic; crossing = zebra; millFront = mill;
        }

        [SerializeField] private Vector3 reviewEye, reviewLook, reviewEye2, reviewLook2;
        private bool reviewing, measured;
        private string recordTo;
        private int recorded;

        public void SetReviewView(Vector3 eye, Vector3 look) { reviewEye = eye; reviewLook = look; }
        public void SetSecondReviewView(Vector3 eye, Vector3 look) { reviewEye2 = eye; reviewLook2 = look; }

        // Places every actor at its starting pose (used by the scene builder so review captures show the crowd).
        public void Settle()
        {
            Awake();
            Step(0f, true);
        }

        private void Awake()
        {
            if (measured)
                return;
            measured = true;
            var args = Environment.GetCommandLineArgs();
            int view = Array.IndexOf(args, "-starquestStreetView");
            reviewing = view >= 0;
            // "-starquestStreetView 2" reviews the terrace street (barrow and van) instead of the main approach.
            if (reviewing && view + 1 < args.Length && args[view + 1] == "2" && reviewEye2 != Vector3.zero)
            {
                reviewEye = reviewEye2;
                reviewLook = reviewLook2;
            }
            // Review only: -starquestRecordFrames <folder> saves 14 s of the street view at 24 fps, then quits.
            int record = Array.IndexOf(args, "-starquestRecordFrames");
            if (reviewing && record >= 0 && record + 1 < args.Length && Application.isPlaying)
            {
                recordTo = args[record + 1];
                System.IO.Directory.CreateDirectory(recordTo);
                Time.captureFramerate = 24;
                Application.runInBackground = true;
            }
            foreach (var route in routes)
                Measure(route);
            var random = new System.Random(18);
            foreach (var walker in walkers)
            {
                walker.pathPosition = Sample(routes[walker.route], walker.distance, walker.reverse).position;
                walker.nextStopAt = walker.distance + 1.5f + (float)random.NextDouble() * 3f;
            }
            foreach (var vehicle in vehicles)
                vehicle.speed = vehicle.cruise;
        }

        private static void Measure(Route route)
        {
            int segments = route.loop ? route.points.Length : route.points.Length - 1;
            route.lengths = new float[segments];
            route.total = 0;
            for (int i = 0; i < segments; i++)
            {
                route.lengths[i] = Vector3.Distance(route.points[i], route.points[(i + 1) % route.points.Length]);
                route.total += route.lengths[i];
            }
        }

        // Position and heading at a distance along a route (ping-pong for open routes).
        private (Vector3 position, Vector3 forward) Sample(Route route, float distance, bool reverse)
        {
            float span = route.loop ? route.total : route.total * 2;
            float d = Mathf.Repeat(reverse ? -distance : distance, span);
            bool back = false;
            if (!route.loop && d > route.total) { d = span - d; back = true; }
            for (int i = 0; i < route.lengths.Length; i++)
            {
                if (d <= route.lengths[i] || i == route.lengths.Length - 1)
                {
                    Vector3 a = route.points[i], b = route.points[(i + 1) % route.points.Length];
                    Vector3 forward = (b - a).normalized;
                    if (back ^ reverse) forward = -forward;
                    return (Vector3.Lerp(a, b, Mathf.Clamp01(d / Mathf.Max(route.lengths[i], 1e-4f))), forward);
                }
                d -= route.lengths[i];
            }
            return (route.points[0], Vector3.forward);
        }

        private bool InCrossing(Vector3 local) => crossing.Contains(new Vector2(local.x, local.z));

        private void Update() => Step(Time.deltaTime, false);

        // Review only (-starquestStreetView): hold the camera at pavement height on the main approach.
        private void LateUpdate()
        {
            if (!reviewing || Camera.main == null || story == null || story.CurrentWorld != 0)
                return;
            var camera = Camera.main.transform;
            camera.position = transform.TransformPoint(reviewEye);
            camera.rotation = Quaternion.LookRotation(transform.TransformPoint(reviewLook) - camera.position, Vector3.up);
            if (recordTo != null && Time.frameCount > 48)
            {
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(recordTo, $"{recorded++:0000}.png"));
                if (recorded >= 14 * 24)
                    Application.Quit();
            }
        }

        private void Step(float dt, bool all)
        {
            if (routes == null || routes.Length == 0 || routes[0].lengths == null)
                return;
            frame++;
            farTime += dt;
            bool farFrame = all || frame % 3 == 0;
            var view = Camera.main;
            Vector3 eye = view != null ? transform.InverseTransformPoint(view.transform.position) : Vector3.zero;
            bool alarm = story != null && story.Current == MillInteriorStory.Beat.Alert;
            bool pedestrianOnZebra = false;

            foreach (var walker in walkers)
            {
                bool near = (walker.pathPosition - eye).sqrMagnitude < 36f;
                if (!near && !farFrame)
                {
                    // Vehicles still need the crossing occupancy when a pedestrian skips a pose update.
                    pedestrianOnZebra |= InCrossing(walker.pathPosition);
                    continue;
                }
                float step = near ? dt : farTime;
                if (alarm && walker.curious)
                    walker.waiting = Mathf.Max(walker.waiting, .5f);
                bool talking = Time.time < walker.talkUntil;
                if (talking)
                    walker.waiting = Mathf.Max(walker.waiting, .2f);
                if (walker.waiting > 0)
                    walker.waiting -= step;
                else
                {
                    walker.distance += walker.speed * step;
                    walker.phase += walker.speed * step * 95f;
                    if (walker.distance >= walker.nextStopAt)
                    {
                        // Pause at a shop window or stall now and then, otherwise keep walking.
                        if (UnityEngine.Random.value < walker.pauseChance)
                            walker.waiting = 1.5f + UnityEngine.Random.value * 2.5f;
                        walker.nextStopAt = walker.distance + 2f + UnityEngine.Random.value * 3f;
                    }
                }
                var (at, forward) = Sample(routes[walker.route], walker.distance, walker.reverse);
                walker.pathPosition = at;
                Vector3 across = Vector3.Cross(Vector3.up, forward);
                walker.body.localPosition = at + across * walker.side;
                bool lookingUp = alarm && walker.curious;
                // During the alarm the curious stop, turn to the mill and look up; otherwise face the way they walk.
                Vector3 toMill = Vector3.ProjectOnPlane(millFront - at, Vector3.up);
                Vector3 heading = lookingUp && toMill.sqrMagnitude > 1e-4f ? toMill.normalized : forward;
                if (talking)
                {
                    Vector3 toPlayer = Vector3.ProjectOnPlane(transform.InverseTransformPoint(walker.talkTo) - walker.body.localPosition, Vector3.up);
                    if (toPlayer.sqrMagnitude > 1e-4f) heading = toPlayer.normalized;
                    step = Mathf.Max(step, dt);
                }
                if (heading.sqrMagnitude > 1e-4f)
                {
                    var facing = Quaternion.LookRotation(heading, Vector3.up);
                    if (walker.rig != null)
                        walker.rig.Turning = Quaternion.Angle(walker.body.localRotation, facing) > 25f;
                    walker.body.localRotation = Quaternion.Slerp(walker.body.localRotation, facing, (all ? 1f : Mathf.Clamp01(step * 8f)));
                }
                pedestrianOnZebra |= InCrossing(at);
                bool walking = walker.waiting <= 0;
                if (walker.rig != null)
                {
                    walker.rig.Speed = walking ? walker.speed : 0f;
                    walker.rig.LookUp = lookingUp;
                    walker.rig.Gesture = lookingUp && walker.phase % 2f < 1f    // about half of them point
                        || talking && walker.talkUntil - Time.time > 3.2f;           // and a resident gestures as they start talking
                    continue;
                }
                // Fallback (no rig): step bob and sway, lean back during the alarm.
                float bob = walking ? Mathf.Abs(Mathf.Sin(walker.phase)) * .006f : 0f;
                float sway = walking ? Mathf.Sin(walker.phase) * 3f : 0f;
                float look = alarm && walker.curious ? -14f : 0f;
                walker.figure.localPosition = Vector3.up * bob;
                walker.figure.localRotation = Quaternion.Euler(look, 0, sway);
            }

            foreach (var vehicle in vehicles)
            {
                var route = routes[vehicle.route];
                float target = vehicle.cruise;
                var (position, forward) = Sample(route, vehicle.distance, false);
                // Yield at the zebra if anyone is on it and the vehicle is approaching it (not already on it).
                Vector3 ahead = position + forward * (vehicle.length * .5f + .28f);
                if (pedestrianOnZebra && InCrossing(ahead) && !InCrossing(position))
                    target = 0;
                // Keep a gap to the vehicle in front on the same route.
                foreach (var other in vehicles)
                {
                    if (other == vehicle || other.route != vehicle.route) continue;
                    float gap = Mathf.Repeat(other.distance - vehicle.distance, route.total);
                    if (gap < vehicle.length + .35f)
                        target = Mathf.Min(target, Mathf.Max(0, (gap - vehicle.length - .12f) * 2f));
                }
                vehicle.speed = Mathf.MoveTowards(vehicle.speed, target, dt * .35f);
                if (vehicle.pusher != null)
                    vehicle.pusher.Speed = vehicle.speed;
                vehicle.distance += vehicle.speed * dt;
                var (at, heading) = Sample(route, vehicle.distance, false);
                vehicle.body.localPosition = at;
                if (heading.sqrMagnitude > 1e-4f)
                    vehicle.body.localRotation = Quaternion.Slerp(vehicle.body.localRotation, Quaternion.LookRotation(heading, Vector3.up), (all ? 1f : Mathf.Clamp01(dt * 6f)));
                float spin = vehicle.speed * dt / Mathf.Max(vehicle.wheelRadius, .001f) * Mathf.Rad2Deg;
                foreach (var wheel in vehicle.wheels)
                    wheel.Rotate(Vector3.right, spin, Space.Self);
            }
            if (farFrame)
                farTime = 0;
        }
    }
}
