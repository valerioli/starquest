using UnityEngine;
using UnityEngine.InputSystem;

namespace StarQuest
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class MillInteriorWalkthrough : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private Transform spawn;
        [SerializeField] private Transform lookToward;
        [SerializeField] private MillBridgeRepair bridge;
        [SerializeField] private Transform repairLever;
        [SerializeField] private MillInteriorStory story;

        private CharacterController controller;
        private float pitch;
        private float verticalSpeed;
        private bool turned;
        private MillComfortLocomotion comfort;
        private float repairedAt = float.NegativeInfinity;
        private Transform arrival, arrivalFacing;

        public void Configure(Camera camera, Transform start, Transform target, MillBridgeRepair bridge, Transform lever)
        {
            view = camera;
            spawn = start;
            lookToward = target;
            this.bridge = bridge;
            repairLever = lever;
        }

        private void Start()
        {
            controller = GetComponent<CharacterController>();
            if (story == null)
            {
                ResetPosition();
                if (!Application.isBatchMode)
                    CapturePointer(true);
            }
        }

        public void BindStory(MillInteriorStory session) => story = session;

        public void EnterInterior() => EnterInterior(spawn, lookToward);

        // Each trip arrives at its own point so the player does not replay the same walk three times.
        public void EnterInterior(Transform start, Transform facing)
        {
            controller ??= GetComponent<CharacterController>();
            arrival = start;
            arrivalFacing = facing;
            view.transform.SetParent(transform, false);
            view.transform.localPosition = Vector3.up * 1.53f;
            ResetPosition();
        }

        private void Update()
        {
            if (story != null && !story.InInterior)
            {
                comfort?.Cancel();
                return;
            }
            var input = MillPlayerInput.Read();
            if (story != null && story.IsPaused || input.IsXr && !Application.isFocused)
            {
                comfort?.Cancel();
                return;
            }
            if (input.UsesHands && story != null)
            {
                if (story.AdjustingStation || story.InteriorReturnReady || story.AtBridgeInspection || story.HoldingRepairPart)
                    comfort?.Cancel();
                else
                {
                    comfort ??= new MillComfortLocomotion(controller, view, story, bridge, story.InteriorRoot);
                    comfort.Step(input);
                }
                return;
            }
            comfort?.Cancel();
            var mouse = Mouse.current;

            if (story == null && input.Pause)
                CapturePointer(false);
            if (!input.IsXr && (story == null || !story.InteriorReturnReady)
                && mouse != null && mouse.leftButton.wasPressedThisFrame)
                CapturePointer(true);
            if (story == null && input.Restart)
            {
                ResetPosition();
                if (bridge != null)
                    bridge.SetInstalled(false);
                repairedAt = float.NegativeInfinity;
            }
            // The fall check stays tied to the street level, so walking down from a raised arrival point
            // never teleports the player; only a real fall returns them to where this trip began.
            else if (transform.position.y < spawn.position.y - 4f)
                ResetPosition();

            if (story == null && input.Interact && CanRepair())
            {
                bridge.SetInstalled(true);
                repairedAt = Time.unscaledTime;
            }

            if (input.IsXr)
            {
                if (Mathf.Abs(input.Look.x) < .28f)
                    turned = false;
                if (!turned && Mathf.Abs(input.Look.x) > .74f && (story == null || !story.AdjustingStation && !story.NearRepairBench))
                {
                    transform.Rotate(Vector3.up, Mathf.Sign(input.Look.x)*30f);
                    turned = true;
                }
            }
            else
            {
                Vector2 change = input.Look * (112f*Time.unscaledDeltaTime);
                if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
                    change += mouse.delta.ReadValue()*.095f;
                transform.Rotate(Vector3.up, change.x);
                pitch = Mathf.Clamp(pitch-change.y,-74f,74f);
                view.transform.localRotation = Quaternion.Euler(pitch,0,0);
            }

            Vector3 forward = input.IsXr ? Vector3.ProjectOnPlane(view.transform.forward, Vector3.up) : transform.forward;
            forward = forward.sqrMagnitude < .01f ? transform.forward : forward.normalized;
            Vector3 right = Vector3.Cross(Vector3.up,forward);
            Vector2 movement = input.Move;
            Vector3 motion = Vector3.ClampMagnitude(right*movement.x + forward*movement.y,1f) * (input.IsXr ? (story != null && story.ReducedMotion ? 1.3f : 1.9f) : 2.65f);
            verticalSpeed = controller.isGrounded ? -2f : verticalSpeed - 12f * Time.deltaTime;
            controller.Move((motion + Vector3.up * verticalSpeed) * Time.deltaTime);
        }

        private void OnDisable() => comfort?.Cancel();

        private void OnDestroy() => comfort?.Dispose();

        public void VerifyComfortRoute()
        {
            var city = story.InteriorRoot.gameObject;
            bool active = city.activeSelf;
            try
            {
                city.SetActive(true);
                Physics.SyncTransforms();
                new MillComfortLocomotion(GetComponent<CharacterController>(), view, story, bridge, city.transform).Verify();
            }
            finally
            {
                city.SetActive(active);
            }
        }

        private bool CanRepair() => bridge != null && repairLever != null && !bridge.IsInstalled
            && (transform.position - repairLever.position).sqrMagnitude <= 1.25f * 1.25f;

        private void OnGUI()
        {
            if (story != null)
                return;
            string message = CanRepair() ? "[E] Refit bridge span" :
                Time.unscaledTime - repairedAt < 3f ? "Bridge restored. The clockmaker is waiting." : null;
            if (message != null)
                GUI.Box(new Rect(Screen.width * .5f - 155, Screen.height - 63, 310, 29), message);
        }

        private void ResetPosition()
        {
            MoveTo(arrival != null ? arrival : spawn, arrivalFacing != null ? arrivalFacing : lookToward);
        }

        public void MoveTo(Transform destination, Transform facing)
        {
            controller ??= GetComponent<CharacterController>();
            controller.enabled = false;
            transform.position = destination.position + Vector3.up * .02f;
            Vector3 direction = Vector3.ProjectOnPlane(facing.position - destination.position, Vector3.up);
            if (direction.sqrMagnitude > 1e-8f)
                transform.rotation = Quaternion.LookRotation(direction);
            controller.enabled = true;
            verticalSpeed = 0;
            pitch = 0;
            turned = false;
            view.transform.localRotation = Quaternion.identity;
        }

        private static void CapturePointer(bool capture)
        {
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
        }
    }
}
