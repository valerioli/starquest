using UnityEngine;
using UnityEngine.InputSystem;
namespace StarQuest
{
    // Isolated seated geometry study. The campaign does not use this component.
    public sealed class SeatedScalePrototype : MonoBehaviour
    {
        public Transform cityRoot, grip;
        public Renderer seatVisual;
        public const float OverviewScale = .22f;
        public Vector3 PivotLocal { get; private set; }
        MaterialPropertyBlock feedback;
        public Camera view;
        [SerializeField] bool useTrackedHead;
        [SerializeField] float tabletopScale = OverviewScale;
        [SerializeField] float intermediateScale = .4f;
        public Vector3 anchor = new Vector3(0, 1, .44f);
        public bool Moving { get; private set; }
        public bool Held { get; private set; }
        public bool Seated { get; private set; }
        public float Slide { get; private set; }
        public bool Calibrated { get; private set; }
        float from, target, elapsed, duration, grabStart, slideStart;
        const float StopTolerance = .00001f;
        float TabletopStop => Mathf.Clamp(FiniteOr(tabletopScale, OverviewScale), .001f, .98f);
        float IntermediateStop => Mathf.Clamp(FiniteOr(intermediateScale, .4f), TabletopStop + .01f, .99f);
        void Awake()
        {
#if UNITY_ANDROID && ENABLE_PICO_XR_SDK && !UNITY_EDITOR
            useTrackedHead = true;
#endif
            FocusWorkstation();
            ResetTask();
            if (!useTrackedHead) CalibrateFromView();
#if UNITY_ANDROID && ENABLE_PICO_XR_SDK && !UNITY_EDITOR
            if (GetComponent<SeatedScaleXrAdapter>() == null) gameObject.AddComponent<SeatedScaleXrAdapter>();
#endif
        }

        public void RequireTrackedCalibration()
        {
            useTrackedHead = true;
            Calibrated = false;
            CancelGrip();
            Moving = false;
        }

        public bool CalibrateFromView() => view != null && CalibrateSeat(view.transform.position, view.transform.forward);
        public bool CalibrateSeat(Vector3 eye, Vector3 forward) => !useTrackedHead && ApplyCalibration(eye, forward);

        // The adapter calls this on first tracked pose and again after recenter settles.
        public bool CalibrateTrackedSeat(bool isTracked, Vector3 eye, Vector3 forward) =>
            useTrackedHead && isTracked && ApplyCalibration(eye, forward);

        bool ApplyCalibration(Vector3 eye, Vector3 forward)
        {
            if (cityRoot == null || cityRoot.parent != null || grip == null || grip.parent != cityRoot
                || !Finite(eye) || !Finite(forward)) return false;
            forward.y = 0;
            if (forward.sqrMagnitude < .0001f) return false;
            forward.Normalize();
            CancelGrip();
            // Freeze at current scale, cancel partial gestures, preserve completed work.
            Moving = false; elapsed = 0;
            anchor = eye + forward * .44f - Vector3.up * .25f;
            cityRoot.rotation = Quaternion.LookRotation(forward, Vector3.up);
            SetScale(cityRoot.localScale.x);
            Calibrated = true;
            return true;
        }
        static bool Finite(Vector3 value) =>
            !float.IsNaN(value.x) && !float.IsInfinity(value.x)
            && !float.IsNaN(value.y) && !float.IsInfinity(value.y)
            && !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        static float FiniteOr(float value, float fallback) =>
            float.IsNaN(value) || float.IsInfinity(value) ? fallback : value;
        float BoundScale(float value) => Mathf.Clamp(FiniteOr(value, TabletopStop), TabletopStop, 1);
        // The prototype has one active rail. Call after assigning its direct-child grip,
        // while idle; selecting additional task states is left to the campaign controller.
        public bool FocusWorkstation()
        {
            if (Moving || Held || grip == null || grip.parent != cityRoot) return false;
            PivotLocal = grip.localPosition - Vector3.right * Slide;
            if (seatVisual == null) seatVisual = cityRoot.Find("Seat")?.GetComponent<Renderer>();
            SetScale(cityRoot.localScale.x);
            return true;
        }
        public void SetScale(float scale)
        {
            scale = BoundScale(scale);
            cityRoot.localScale = Vector3.one * scale;
            cityRoot.position = anchor - cityRoot.rotation * (PivotLocal * scale);
            RefreshFeedback();
        }
        void Tint(Renderer renderer, Color color)
        {
            if (renderer == null) return;
            if (feedback == null) feedback = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(feedback);
            feedback.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(feedback);
        }
        public void RefreshFeedback()
        {
            bool ready = Held && Slide >= .056f;
            Tint(grip != null ? grip.GetComponent<Renderer>() : null,
                Seated ? Color.green : Held ? Color.yellow : new Color(.15f, .7f, .8f));
            Tint(seatVisual, Seated || ready ? Color.green : new Color(.72f, .42f, .12f));
        }
        public void BeginScale(float scale)
        {
            if (useTrackedHead && !Calibrated) return;
            from = BoundScale(cityRoot.localScale.x);
            target = BoundScale(scale);
            elapsed = 0;
            if (Mathf.Abs(target - from) <= StopTolerance)
            {
                Moving = false;
                SetScale(target);
                return;
            }
            CancelGrip();
            // Preserve the previous logarithmic travel rate as the overview grows.
            duration = Mathf.Max(.12f, 2.4f * Mathf.Abs(Mathf.Log(target / from)) / Mathf.Log(1f / .12f));
            Moving = true;
        }
        public void CycleScale()
        {
            // Repeated presses advance from the active target. Calibration freezes
            // the motion, so the next press advances from the visible scale.
            float scale = Moving ? target : cityRoot.localScale.x;
            if (scale < IntermediateStop - StopTolerance) BeginScale(IntermediateStop);
            else if (scale < 1 - StopTolerance) BeginScale(1);
            else BeginScale(TabletopStop);
        }
        public void Step(float dt)
        {
            if (!Moving) return;
            // Never catch up a suspended frame with a visible scale jump.
            if (float.IsNaN(dt) || float.IsInfinity(dt)) return;
            elapsed += Mathf.Clamp(dt, 0, .05f);
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * t * (t * (6 * t - 15) + 10);
            SetScale(from * Mathf.Pow(target / from, eased));
            if (t >= 1) Moving = false;
        }
        public bool BeginGrip(Vector3 point)
        {
            if ((useTrackedHead && !Calibrated) || Moving || cityRoot.localScale.x < .999f || Seated || Held
                || Vector3.Distance(point, grip.position) > .035f) return false;
            Held = true; grabStart = (cityRoot.InverseTransformPoint(point) - PivotLocal).x; slideStart = Slide; RefreshFeedback(); return true;
        }
        public void MoveGrip(Vector3 point)
        {
            if (!Held) return;
            var local = cityRoot.InverseTransformPoint(point) - PivotLocal;
            // Leaving the rail requires a fresh pinch, even if the hand returns.
            if (Mathf.Abs(local.y) > .035f || Mathf.Abs(local.z) > .035f || local.x < -.035f || local.x > .095f)
            { CancelGrip(); return; }
            Slide = Mathf.Clamp(slideStart + local.x - grabStart, 0, .06f);
            grip.localPosition = PivotLocal + Vector3.right * Slide; RefreshFeedback();
        }
        public void ReleaseGrip(bool tracked)
        {
            if (!Held) return;
            Seated = tracked && Slide >= .056f; Held = false;
            if (Seated) { Slide = .06f; grip.localPosition = PivotLocal + Vector3.right * Slide; RefreshFeedback(); }
            if (!Seated) ResetSlide();
            RefreshFeedback();
        }
        public void CancelGrip() { Held = false; if (!Seated) ResetSlide(); }
        void ResetSlide() { Slide = 0; grip.localPosition = PivotLocal; RefreshFeedback(); }
        public void ResetTask() { Seated = false; CancelGrip(); Moving = false; elapsed = 0; SetScale(TabletopStop); }
        void Update()
        {
            var keys = Keyboard.current;
            if (keys != null && !useTrackedHead)
            {
                if (keys.cKey.wasPressedThisFrame) CalibrateFromView();
                if (keys.qKey.wasPressedThisFrame) CycleScale();
                if (keys.rKey.wasPressedThisFrame) ResetTask();
                if (keys.eKey.wasPressedThisFrame) BeginGrip(grip.position);
                if (Held && keys.eKey.isPressed)
                {
                    float direction = (keys.rightArrowKey.isPressed ? 1 : 0) - (keys.leftArrowKey.isPressed ? 1 : 0);
                    MoveGrip(grip.position + cityRoot.right * (direction * .04f * Time.unscaledDeltaTime));
                }
                if (keys.eKey.wasReleasedThisFrame) ReleaseGrip(true);
            }
            if (Application.isFocused) Step(Time.unscaledDeltaTime);
        }
        void OnApplicationFocus(bool focused) { if (!focused) CancelGrip(); }
        void OnDisable() { if (grip != null) CancelGrip(); }
    }
}
