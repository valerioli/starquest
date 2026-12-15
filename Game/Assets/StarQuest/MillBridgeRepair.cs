using UnityEngine;

namespace StarQuest
{
    public sealed class MillBridgeRepair : MonoBehaviour
    {
        [SerializeField] private GameObject spanVisual;
        [SerializeField] private GameObject spanCollision;
        [SerializeField] private GameObject westGuard;
        [SerializeField] private GameObject eastGuard;

        public bool IsInstalled { get; private set; }
        private GameObject fallenSpan;
        internal Vector3 FallenSpanPoint { get; private set; }
        internal bool HasFallenSpan => fallenSpan != null && fallenSpan.activeInHierarchy;

        public void Configure(GameObject spanVisual, GameObject spanCollision,
            GameObject westGuard, GameObject eastGuard)
        {
            this.spanVisual = spanVisual;
            this.spanCollision = spanCollision;
            this.westGuard = westGuard;
            this.eastGuard = eastGuard;
            SetInstalled(IsInstalled);
        }

        private void Awake()
        {
            SetInstalled(false);
        }

        public void SetInstalled(bool installed)
        {
            IsInstalled = installed;
            SetActive(spanVisual, installed);
            SetActive(spanCollision, installed);
            SetActive(westGuard, !installed);
            SetActive(eastGuard, !installed);
            SetActive(fallenSpan, !installed);
        }

        internal void RevealFallenSpan()
        {
            if (spanVisual == null || fallenSpan != null)
                return;
            var renderers = spanVisual.GetComponentsInChildren<MeshRenderer>(true);
            if (!TryGetFallenPlacement(renderers, out var offset, out var destination))
                return;
            // Same mesh as the missing segment, resting below its original place in the walkable city.
            fallenSpan = new GameObject("Fallen transmission-bridge span");
            fallenSpan.transform.SetParent(spanVisual.transform.parent, false);
            FallenSpanPoint = destination;
            foreach (var renderer in renderers)
            {
                if (!renderer.TryGetComponent<MeshFilter>(out var source) || source.sharedMesh == null)
                    continue;
                var piece = new GameObject(renderer.name, typeof(MeshFilter), typeof(MeshRenderer));
                piece.transform.SetParent(fallenSpan.transform, false);
                var local = renderer.transform;
                piece.transform.SetPositionAndRotation(local.position + offset, local.rotation);
                Vector3 inherited = fallenSpan.transform.lossyScale;
                Vector3 scale = local.lossyScale;
                piece.transform.localScale = new Vector3(scale.x / inherited.x, scale.y / inherited.y, scale.z / inherited.z);
                piece.GetComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                piece.GetComponent<MeshRenderer>().sharedMaterials = renderer.sharedMaterials;
            }
            SetActive(fallenSpan, !IsInstalled);
        }

        internal bool VerifyFallenPlacement() => spanVisual != null &&
            TryGetFallenPlacement(spanVisual.GetComponentsInChildren<MeshRenderer>(true), out _, out _);

        private static bool TryGetFallenPlacement(MeshRenderer[] renderers, out Vector3 offset, out Vector3 point)
        {
            offset = point = default;
            Bounds bounds = default;
            bool found = false;
            foreach (var renderer in renderers)
            {
                if (!renderer.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null)
                    continue;
                var mesh = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 vertex = mesh.center + Vector3.Scale(mesh.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 world = renderer.transform.TransformPoint(vertex);
                    if (found) bounds.Encapsulate(world);
                    else { bounds = new Bounds(world, Vector3.zero); found = true; }
                }
            }
            if (!found)
                return false;

            Vector3 start = new(bounds.center.x, bounds.min.y - .42f, bounds.center.z);
            Vector3[] directions = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };
            for (int step = 0; step <= 12; step++)
                foreach (var direction in directions)
                {
                    Vector3 trial = start + direction * (step * .38f);
                    if (!FindWalkFloor(trial, out var floor))
                        continue;
                    Vector3 x = Vector3.right * (bounds.extents.x * .77f);
                    Vector3 z = Vector3.forward * (bounds.extents.z * .77f);
                    if (!Supported(trial - x, floor.y) || !Supported(trial + x, floor.y)
                        || !Supported(trial - z, floor.y) || !Supported(trial + z, floor.y))
                        continue;
                    offset = new Vector3(floor.x - bounds.center.x, floor.y - bounds.min.y + .012f, floor.z - bounds.center.z);
                    point = bounds.center + offset;
                    return true;
                }
            return false;

            static bool Supported(Vector3 sample, float height) =>
                FindWalkFloor(sample, out var local) && Mathf.Abs(local.y - height) <= .10f;
        }

        private static bool FindWalkFloor(Vector3 point, out Vector3 floor)
        {
            floor = default;
            if (!Physics.Raycast(point, Vector3.down, out var hit, 12f, 1 << 2, QueryTriggerInteraction.Ignore)
                || !hit.collider.name.StartsWith("SQ_Walk_", System.StringComparison.Ordinal) || hit.normal.y < .86f)
                return false;
            floor = hit.point;
            return true;
        }

        private static void SetActive(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
                target.SetActive(active);
        }
    }
}
