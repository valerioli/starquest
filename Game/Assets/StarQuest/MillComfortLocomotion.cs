using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace StarQuest
{
    internal sealed class MillComfortLocomotion
    {
        // These are the same checkpoints walked by the scene builder. The span is linked only after repair.
        internal static readonly string[][] Routes =
        {
            new[] { "SQ_Spawn", "SQ_Probe_Street", "SQ_Probe_Stair", "SQ_Probe_Landing", "SQ_Probe_Turn",
                "SQ_PathBridgeTurn", "SQ_Path_RepairEast", "SQ_Probe_Bridge", "SQ_Path_RepairWest", "SQ_Probe_Inspection" },
            new[] { "SQ_Probe_Stone1East", "SQ_Probe_Stone1Crown", "SQ_Probe_Stone1WestCrest", "SQ_Probe_Stone1West",
                "SQ_Path_WestAisle", "SQ_Path_WestAisleEnd", "SQ_Path_WestStairFoot", "SQ_Path_WestStairTurnEast",
                "SQ_Path_WestStairTurnWest", "SQ_Path_WestStairTop", "SQ_Probe_Inspection" },
            new[] { "SQ_Probe_Stone1West", "SQ_Path_WestQuay1", "SQ_Path_WestQuay2", "SQ_Probe_Stone2West",
                "SQ_Probe_Stone2WestCrest", "SQ_Probe_Stone2Crown", "SQ_Probe_Stone2East", "SQ_Probe_Street" },
            new[] { "SQ_Probe_Turn", "SQ_Probe_Clockroom" },
            new[] { "SQ_Probe_Stone1East", "SQ_Spawn" },
        };

        private const int CityCollision = 1 << 2;
        private const string BridgeSpan = "SQ_Probe_Bridge";
        private static readonly Color Idle = new(.10f, .19f, .22f, .96f);
        private static readonly Color Selected = new(.62f, .35f, .09f, 1f);

        private sealed class Landing
        {
            public string Name;
            public Transform Marker;
            public readonly List<Landing> Neighbors = new();
        }

        private sealed class Option
        {
            public Image Panel;
            public Text Label;
            public Landing Landing;
            public float Turn;
        }

        private readonly Dictionary<string, Landing> landings = new(StringComparer.Ordinal);
        private readonly List<Option> options = new();
        private readonly Collider[] obstructions = new Collider[16];
        private readonly CharacterController controller;
        private readonly Camera view;
        private readonly MillInteriorStory story;
        private readonly MillBridgeRepair bridge;
        private readonly Transform rig;
        private Transform menu;
        private Image fade;
        private Material fadeMaterial;
        private Option selected, pending;
        private bool arriving;
        private float opacity;

        internal MillComfortLocomotion(CharacterController controller, Camera view, MillInteriorStory story,
            MillBridgeRepair bridge, Transform city)
        {
            this.controller = controller;
            this.view = view;
            this.story = story;
            this.bridge = bridge;
            rig = controller.transform;

            foreach (string[] route in Routes)
                foreach (string name in route)
                    if (!landings.ContainsKey(name))
                        landings.Add(name, new Landing { Name = name });
            foreach (Transform marker in city.GetComponentsInChildren<Transform>(true))
                if (landings.TryGetValue(marker.name, out var landing))
                    landing.Marker = marker;
            foreach (string[] route in Routes)
                for (int i = 1; i < route.Length; i++)
                {
                    var from = landings[route[i - 1]];
                    var to = landings[route[i]];
                    from.Neighbors.Add(to);
                    to.Neighbors.Add(from);
                }
        }

        internal void Verify()
        {
            foreach (var landing in landings.Values)
            {
                if (landing.Marker == null)
                    throw new InvalidOperationException($"Missing comfort landing {landing.Name}.");
                if (landing.Name != BridgeSpan && !TryLand(landing, out _))
                    throw new InvalidOperationException($"No safe floor at comfort landing {landing.Name}.");
            }
            bool installed = bridge.IsInstalled;
            try
            {
                bridge.SetInstalled(false);
                Physics.SyncTransforms();
                if (TryLand(landings[BridgeSpan], out _))
                    throw new InvalidOperationException("The missing bridge span accepts a comfort landing.");
                bridge.SetInstalled(true);
                Physics.SyncTransforms();
                if (!TryLand(landings[BridgeSpan], out _))
                    throw new InvalidOperationException("The repaired bridge span has no safe comfort landing.");
            }
            finally
            {
                bridge.SetInstalled(installed);
                Physics.SyncTransforms();
            }
        }

        internal void Step(MillPlayerInput input)
        {
            if (pending != null || arriving)
            {
                AdvanceFade();
                return;
            }
            if (input.Pause)
            {
                Cancel();
                return;
            }
            if (menu == null || !menu.gameObject.activeSelf)
                OpenMenu();

            Ray head = new(view.transform.position, view.transform.forward);
            var next = Select(head);
            if (next == null && story != null && story.TryLeftHandRay(input, out var hand))
                next = Select(hand);

            // Confirm the choice that was visibly highlighted before the pinch changes the hand ray.
            var choice = selected ?? next;
            if (input.LeftPinchPressed && !input.InteractHeld && choice != null)
            {
                pending = choice;
                menu.gameObject.SetActive(false);
                selected = null;
                EnsureFade();
                fade.color = Color.clear;
                fade.gameObject.SetActive(true);
                return;
            }
            selected = next;
            foreach (var option in options)
                option.Panel.color = option == selected ? Selected : Idle;
        }

        internal void Cancel()
        {
            if (menu != null && menu.gameObject.activeSelf)
                menu.gameObject.SetActive(false);
            if (fade != null && fade.gameObject.activeSelf)
                fade.gameObject.SetActive(false);
            selected = pending = null;
            arriving = false;
            opacity = 0;
        }

        internal void Dispose()
        {
            if (fade != null)
                UnityEngine.Object.Destroy(fade.gameObject);
            if (fadeMaterial != null)
                UnityEngine.Object.Destroy(fadeMaterial);
        }

        private void OpenMenu()
        {
            if (menu == null)
            {
                menu = new GameObject("Comfort movement choices").transform;
                menu.SetParent(rig, false);
            }
            menu.gameObject.SetActive(true);
            Vector3 eye = view.transform.position;
            Vector3 ahead = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized;
            if (ahead.sqrMagnitude < .1f)
                ahead = rig.forward;

            int index = 0;
            ShowTurn(-30, "左转 30°", ref index);
            ShowTurn(30, "右转 30°", ref index);

            Landing nearest = null;
            float best = 2.5f * 2.5f;
            foreach (var landing in landings.Values)
            {
                if (landing.Marker == null)
                    continue;
                float distance = (landing.Marker.position - rig.position).sqrMagnitude;
                if (distance >= best)
                    continue;
                nearest = landing;
                best = distance;
            }
            if (nearest != null)
                foreach (var neighbor in nearest.Neighbors)
                {
                    if (!TryLand(neighbor, out var feet))
                        continue;
                    Vector3 point = feet + Vector3.up * .32f;
                    Vector3 delta = point - eye;
                    if (!Physics.Raycast(eye, delta.normalized, Mathf.Max(0, delta.magnitude - .15f),
                        CityCollision, QueryTriggerInteraction.Ignore))
                        ShowOption(ref index, point, .0041f, LandingLabel(neighbor.Name), neighbor, 0);
                }
            for (int i = index; i < options.Count; i++)
                options[i].Panel.gameObject.SetActive(false);

            void ShowTurn(float angle, string text, ref int slot)
            {
                Vector3 direction = Quaternion.AngleAxis(Mathf.Sign(angle) * 25f, Vector3.up) * ahead;
                ShowOption(ref slot, eye + direction * 1.12f - Vector3.up * .17f, .00175f, text, null, angle);
            }
        }

        private static string LandingLabel(string name) => name switch
        {
            "SQ_Probe_Street" => "东侧楼梯",
            "SQ_Probe_Stair" => "楼梯",
            "SQ_Probe_Landing" => "楼梯平台",
            "SQ_PathBridgeTurn" or "SQ_Path_RepairEast" or "SQ_Path_RepairWest" => "桥头控制器",
            "SQ_Probe_Bridge" => "桥面",
            "SQ_Probe_Clockroom" => "钟表室",
            "SQ_Probe_Inspection" => "蒸汽机廊",
            "SQ_Probe_Turn" => "上层回廊",
            _ => "前往这里",
        };

        private void ShowOption(ref int index, Vector3 point, float scale, string text, Landing landing, float turn)
        {
            if (index == options.Count)
            {
                Image panel = CreatePanel("Comfort choice", menu, new Vector2(192, 58), 20);
                var label = new GameObject("Choice name", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                label.transform.SetParent(panel.transform, false);
                label.rectTransform.sizeDelta = panel.rectTransform.sizeDelta;
                label.font = MillChineseFont.Face;
                label.fontSize = 21;
                label.alignment = TextAnchor.MiddleCenter;
                label.color = new Color(1f, .94f, .76f);
                label.raycastTarget = false;
                options.Add(new Option { Panel = panel, Label = label });
            }
            Option option = options[index++];
            var rect = option.Panel.rectTransform;
            rect.position = point;
            rect.rotation = Quaternion.LookRotation((point - view.transform.position).normalized, Vector3.up);
            rect.localScale = Vector3.one * scale;
            option.Panel.color = Idle;
            option.Label.text = text;
            option.Landing = landing;
            option.Turn = turn;
            rect.gameObject.SetActive(true);
        }

        private Option Select(Ray ray)
        {
            Option best = null;
            float highest = .9925f;
            foreach (var option in options)
            {
                if (!option.Panel.gameObject.activeSelf)
                    continue;
                float score = Vector3.Dot((option.Panel.transform.position - ray.origin).normalized, ray.direction);
                if (score <= highest)
                    continue;
                best = option;
                highest = score;
            }
            return best;
        }

        private bool TryLand(Landing landing, out Vector3 feet)
        {
            feet = default;
            if (landing.Marker == null || landing.Name == BridgeSpan && (bridge == null || !bridge.IsInstalled))
                return false;
            Vector3 marker = landing.Marker.position;
            if (!Physics.Raycast(marker + Vector3.up * .38f, Vector3.down, out var floor, .68f,
                CityCollision, QueryTriggerInteraction.Ignore)
                || !floor.collider.name.StartsWith("SQ_Walk_", StringComparison.Ordinal))
                return false;

            float radius = Mathf.Max(.05f, controller.radius - controller.skinWidth);
            Vector3 up = Vector3.up;
            int count = Physics.OverlapCapsuleNonAlloc(floor.point + up * (radius + .06f),
                floor.point + up * (controller.height - radius), radius, obstructions, CityCollision, QueryTriggerInteraction.Ignore);
            if (count == obstructions.Length)
                return false;
            for (int i = 0; i < count; i++)
                if (obstructions[i] != floor.collider)
                    return false;
            feet = floor.point + up * .025f;
            return true;
        }

        private void EnsureFade()
        {
            if (fade != null)
                return;
            fade = CreatePanel("Comfort move fade", view.transform, new Vector2(1200, 1200), 120);
            fade.rectTransform.localPosition = Vector3.forward * .24f;
            fade.rectTransform.localScale = Vector3.one * .002f;
            var shader = Resources.Load<Shader>("StarQuestCinematicScreen");
            if (shader != null)
            {
                fadeMaterial = new Material(shader);
                fade.material = fadeMaterial;
            }
            fade.color = Color.clear;
        }

        private void AdvanceFade()
        {
            opacity = Mathf.MoveTowards(opacity, arriving ? 0f : 1f, Time.unscaledDeltaTime / (arriving ? .14f : .085f));
            fade.color = new Color(0, 0, 0, opacity);
            if (!arriving && opacity >= 1f)
            {
                if (pending.Landing == null)
                {
                    rig.Rotate(Vector3.up, pending.Turn, Space.World);
                    Debug.Log($"STARQUEST COMFORT: snap turn {pending.Turn:0} degrees.");
                }
                else if (TryLand(pending.Landing, out var feet))
                {
                    controller.enabled = false;
                    rig.position = feet;
                    controller.enabled = true;
                    story?.CenterHorizontalTracking();
                    Debug.Log($"STARQUEST COMFORT: arrived at {pending.Landing.Name}.");
                }
                pending = null;
                arriving = true;
            }
            else if (arriving && opacity <= 0f)
            {
                arriving = false;
                fade.gameObject.SetActive(false);
            }
        }

        private static Image CreatePanel(string name, Transform parent, Vector2 size, int sorting)
        {
            var panel = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(Image)).GetComponent<Image>();
            panel.transform.SetParent(parent, false);
            panel.rectTransform.sizeDelta = size;
            panel.canvas.renderMode = RenderMode.WorldSpace;
            panel.canvas.sortingOrder = sorting;
            panel.raycastTarget = false;
            return panel;
        }
    }
}
