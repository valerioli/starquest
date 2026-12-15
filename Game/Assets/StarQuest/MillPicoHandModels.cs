using UnityEngine;

namespace StarQuest
{
    internal sealed class MillPicoHandModels
    {
        private Transform root;
        private GameObject left, right;

        internal void Place(Transform parent, Vector3 origin, Quaternion rotation, MillPlayerInput input)
        {
            if (root == null)
            {
                root = new GameObject("Tracked hands").transform;
                left = Create("HandLeft");
                right = Create("HandRight");
            }
            if (root.parent != parent)
                root.SetParent(parent, false);
            root.SetLocalPositionAndRotation(origin, rotation);
            SetVisible(left, input.TracksLeftHand);
            SetVisible(right, input.TracksRightHand);
        }

        internal void Hide()
        {
            SetVisible(left, false);
            SetVisible(right, false);
        }

        internal bool Visible(bool leftSide)
        {
            var model = leftSide ? left : right;
            return model != null && model.activeInHierarchy;
        }

        internal void Dispose()
        {
            if (root != null)
                Object.Destroy(root.gameObject);
        }

        private GameObject Create(string prefabName)
        {
            var prefab = Resources.Load<GameObject>($"Prefabs/{prefabName}");
            // The Windows regression replays valid/tracked joint samples without a PICO
            // loader. Instantiate the shipped hand mesh to exercise the visibility path.
            if (prefab == null && Application.platform != RuntimePlatform.Android)
                prefab = Resources.Load<GameObject>("StarQuestHands/Hand_" + (prefabName == "HandLeft" ? "L" : "R"));
            if (prefab == null)
                return null;
            var model = Object.Instantiate(prefab, root, false);
            var ray = model.transform.Find("RayPose");
            if (ray != null)
                Object.Destroy(ray.gameObject);
            return model;
        }

        private static void SetVisible(GameObject model, bool visible)
        {
            if (model != null && model.activeSelf != visible)
                model.SetActive(visible);
        }
    }
}
