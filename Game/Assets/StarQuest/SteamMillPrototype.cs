using UnityEngine;
using UnityEngine.InputSystem;

namespace StarQuest
{
    public sealed partial class SteamMillPrototype : MonoBehaviour
    {
        [SerializeField] private Shader litShader;
        [SerializeField] private Shader transitionShader;
        [SerializeField] private GameObject engineModel;
        [SerializeField] private Camera view;

        private enum Beat { Note, Span, Cylinder, Beam, Wheel, Sky, Shower }
        private Beat beat;
        private Transform world;
        private ScaleTransition transition;
        private Transform note, bridge, cylinderMarker, beamMarker, wheelMarker, asteroid, flywheel;
        private Vector3 bridgeDock = new(-2.1f, 0.27f, -2.42f);
        private Vector3 bridgeLoose = new(-2.95f, 0.26f, -2.95f);
        private Vector3 scalePivot = new(-2.1f, 0.36f, -2.42f);
        private bool reducedMotion;
        private bool bridgeMoving;
        private float beatTime;
        private float cameraTime;
        private Vector3 cameraFrom, lookFrom, cameraTo, lookTo, lookAt;
        private Vector2 pointerDown;
        private bool aimedAtAsteroid;

        private void Start()
        {
            world = new GameObject("Tabletop world").transform;
            world.SetParent(transform, false);
            transition = gameObject.AddComponent<ScaleTransition>();
            transition.Attach(view, transitionShader);
            BuildTabletop();
            ResetStory();
        }

        private void ResetStory()
        {
            if (transition.IsRunning)
                return;

            world.localScale = Vector3.one;
            world.localPosition = Vector3.zero;
            bridgeMoving = false;
            note.gameObject.SetActive(true);
            bridge.gameObject.SetActive(false);
            bridge.localPosition = bridgeLoose;
            bridge.localRotation = Quaternion.Euler(0f, -23f, 0f);
            asteroid.gameObject.SetActive(false);
            aimedAtAsteroid = false;
            if (flywheel != null)
                flywheel.localRotation = flywheelAtRest;
            foreach (var (head, rest, _) in residents)
                head.localRotation = rest;
            SetBeat(Beat.Note);
            SetCamera(new Vector3(7.0f, 4.75f, -11.2f), new Vector3(0.0f, 0.85f, -0.2f));
            cameraTime = ScaleTransition.Duration;
            UpdateCamera(0f);
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            beatTime += dt;
            transition.Step(dt);
            UpdateCamera(dt);
            AnimateStage(dt);

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.mKey.wasPressedThisFrame && !transition.IsRunning)
                reducedMotion = !reducedMotion;
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                ResetStory();
            if (transition.IsRunning || bridgeMoving)
                return;

            var touch = Touchscreen.current?.primaryTouch;
            if (touch != null && touch.press.wasPressedThisFrame)
                Press(touch.position.ReadValue());
            if (touch != null && touch.press.wasReleasedThisFrame)
                Release(touch.position.ReadValue());
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame)
                Press(mouse.position.ReadValue());
            if (mouse != null && mouse.leftButton.wasReleasedThisFrame)
                Release(mouse.position.ReadValue());
        }

        private void Press(Vector2 position)
        {
            pointerDown = position;
            if (beat == Beat.Sky)
                aimedAtAsteroid = Hit(position, asteroid);
        }

        private void Release(Vector2 position)
        {
            if (transition.IsRunning || bridgeMoving)
                return;

            Transform target = Target();
            if (beat == Beat.Sky)
            {
                if (aimedAtAsteroid && (position - pointerDown).magnitude >= Screen.height * 0.035f)
                    Advance();
                aimedAtAsteroid = false;
                return;
            }

            if (target != null && Hit(position, target))
                Advance();
        }

        private bool Hit(Vector2 position, Transform target)
        {
            Vector3 screen = view.WorldToScreenPoint(target.position);
            float radius = Mathf.Max(28f, Screen.height * (beat == Beat.Sky ? 0.13f : 0.074f));
            return screen.z > 0f && Vector2.Distance(position, new Vector2(screen.x, screen.y)) <= radius;
        }

        private Transform Target() => beat switch
        {
            Beat.Note => note,
            Beat.Span => bridge,
            Beat.Cylinder => cylinderMarker,
            Beat.Beam => beamMarker,
            Beat.Wheel => wheelMarker,
            Beat.Sky => asteroid,
            _ => null
        };

        private void Advance()
        {
            switch (beat)
            {
                case Beat.Note:
                    note.gameObject.SetActive(false);
                    bridge.gameObject.SetActive(true);
                    SetBeat(Beat.Span);
                    transition.Begin(world, scalePivot, 2.45f, reducedMotion);
                    SetCamera(new Vector3(-3.7f, 1.72f, -7.65f), new Vector3(-1.9f, 1.20f, -2.13f));
                    break;
                case Beat.Span:
                    SetBeat(Beat.Cylinder);
                    bridgeMoving = true;
                    SetCamera(new Vector3(-4.75f, 4.05f, -9.6f), new Vector3(-1.65f, 2.0f, -0.25f));
                    break;
                case Beat.Cylinder:
                    SetBeat(Beat.Beam);
                    SetCamera(new Vector3(2.3f, 8.25f, -10.5f), new Vector3(2.2f, 6.25f, 0.85f));
                    break;
                case Beat.Beam:
                    SetBeat(Beat.Wheel);
                    SetCamera(new Vector3(12.2f, 4.35f, -8.35f), new Vector3(7.4f, 2.55f, 1.9f));
                    break;
                case Beat.Wheel:
                    SetBeat(Beat.Sky);
                    transition.Begin(world, scalePivot, 0.72f, reducedMotion);
                    SetCamera(new Vector3(4.5f, 3.05f, -9.1f), new Vector3(0.35f, 2.9f, 0f));
                    asteroid.gameObject.SetActive(true);
                    break;
                case Beat.Sky:
                    asteroid.gameObject.SetActive(false);
                    BeginShower();
                    SetBeat(Beat.Shower);
                    break;
            }
        }

        private void SetBeat(Beat next)
        {
            beat = next;
            beatTime = 0f;
            cylinderMarker.gameObject.SetActive(next == Beat.Cylinder);
            beamMarker.gameObject.SetActive(next == Beat.Beam);
            wheelMarker.gameObject.SetActive(next == Beat.Wheel);
            if (next == Beat.Note)
                ClearShower();
        }

        private void SetCamera(Vector3 position, Vector3 target)
        {
            cameraFrom = view.transform.position;
            lookFrom = lookAt;
            cameraTo = position;
            lookTo = target;
            cameraTime = 0f;
        }

        private void UpdateCamera(float dt)
        {
            cameraTime = Mathf.Min(ScaleTransition.Duration, cameraTime + dt);
            float amount = cameraTime / ScaleTransition.Duration;
            if (reducedMotion && transition.IsRunning)
                amount = Mathf.InverseLerp(0.38f, 0.62f, amount);
            amount = Mathf.SmoothStep(0f, 1f, amount);
            view.transform.position = Vector3.Lerp(cameraFrom, cameraTo, amount);
            lookAt = Vector3.Lerp(lookFrom, lookTo, amount);
            view.transform.LookAt(lookAt);
        }

        private void AnimateStage(float dt)
        {
            if (bridgeMoving)
            {
                float move = Mathf.Clamp01(beatTime / 0.64f);
                float eased = Mathf.SmoothStep(0f, 1f, move);
                bridge.localPosition = Vector3.Lerp(bridgeLoose, bridgeDock, eased) + Vector3.up * (0.36f * Mathf.Sin(move * Mathf.PI));
                bridge.localRotation = Quaternion.Euler(0f, Mathf.Lerp(-23f, 0f, eased), 0f);
                bridgeMoving = move < 1f;
            }

            if (beat == Beat.Wheel && flywheel != null)
                flywheel.Rotate(Vector3.forward, 120f * dt, Space.World);
            if (beat is Beat.Sky or Beat.Shower)
            {
                float rise = beat == Beat.Shower ? 1f : Mathf.Clamp01((beatTime - 0.35f) * 1.2f);
                foreach (var (head, rest, forward) in residents)
                {
                    Vector3 direction = head.parent.InverseTransformDirection(asteroid.position - head.position);
                    Vector3 aim = Vector3.RotateTowards(forward, direction.normalized, 1.30f, 0f);
                    head.localRotation = Quaternion.Slerp(rest, Quaternion.FromToRotation(forward, aim) * rest, rise);
                }
            }
            if (beat == Beat.Sky)
            {
                float arrival = Mathf.Clamp01(beatTime / 9f);
                asteroid.localPosition = Vector3.Lerp(new Vector3(1.9f, 7.0f, 3.9f), new Vector3(1.0f, 5.55f, 1.15f), arrival);
                asteroid.Rotate(30f * dt, 45f * dt, 13f * dt);
            }
            if (beat == Beat.Shower)
                UpdateShower();
        }

        private void OnGUI()
        {
            if (world == null || transition.IsRunning)
                return;

            float scale = Mathf.Clamp(Screen.height / 720f, 0.8f, 1.7f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            var heading = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold, fontSize = 24, normal = { textColor = Parchment }
            };
            var detail = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15, wordWrap = true, normal = { textColor = Cream }
            };
            var small = new GUIStyle(detail) { fontSize = 12, normal = { textColor = Gold } };
            float panelWidth = Mathf.Min(Screen.width / scale - 44f, 365f);
            GUI.color = new Color(0.042f, 0.080f, 0.095f, 0.94f);
            GUI.DrawTexture(new Rect(22, 22, panelWidth, 126), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(37, 29, panelWidth - 25, 23), Caption(), small);
            var (title, prompt) = Instructions();
            GUI.Label(new Rect(37, 50, panelWidth - 25, 34), title, heading);
            GUI.Label(new Rect(37, 86, panelWidth - 29, 55), prompt, detail);
            float footer = Screen.height / scale - 33f;
            GUI.Label(new Rect(24, footer, 410, 26), reducedMotion ? "M   Full motion     R   Restart" : "M   Reduce motion     R   Restart", small);
            if (beat == Beat.Shower && GUI.Button(new Rect(23, 156, 105, 30), "Play again"))
                ResetStory();
        }

        private string Caption() => beat switch
        {
            Beat.Cylinder or Beat.Beam or Beat.Wheel => "LA ESPERANZA  /  WEST POINT FOUNDRY, 1861",
            Beat.Sky or Beat.Shower => "STARQUEST  /  THE SKY",
            _ => "STARQUEST  /  THE STEAM MILL"
        };

        private (string, string) Instructions() => beat switch
        {
            Beat.Note => ("The note on the mill", "Lift the gold note to take a closer look."),
            Beat.Span => ("A bridge is missing", "Select the fallen span to reconnect the walkway."),
            Beat.Cylinder => ("Steam moves the piston", "Find the cylinder. Its piston travels vertically through a 40-inch stroke."),
            Beat.Beam => ("The beam rocks", "Find the top pivot. Parallel links let the straight piston rod drive the swinging beam."),
            Beat.Wheel => ("The flywheel spins", "Find the wheel. A side crank converts the beam's rocking into rotation."),
            Beat.Sky => ("Everyone looks up", "Press on the asteroid and swipe away to flick it."),
            _ => ("A sky full of wishes", "The asteroid breaks into a meteor shower.")
        };
    }
}
