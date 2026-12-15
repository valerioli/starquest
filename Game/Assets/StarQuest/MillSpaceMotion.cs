using UnityEngine;

namespace StarQuest
{
    // Slow rotation (the Earth and its faster cloud shell) and camera-facing sprites (the sun's glare).
    public sealed class MillSpaceMotion : MonoBehaviour
    {
        [SerializeField] private Vector3 axis = Vector3.up;
        [SerializeField] private float degreesPerSecond;
        [SerializeField] private bool faceCamera;

        public void Configure(Vector3 spinAxis, float speed, bool billboard)
        {
            axis = spinAxis; degreesPerSecond = speed; faceCamera = billboard;
        }

        private void Update()
        {
            if (degreesPerSecond != 0f)
                transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
        }

        private void LateUpdate()
        {
            var view = Camera.main;
            if (faceCamera && view != null)
                transform.rotation = Quaternion.LookRotation(transform.position - view.transform.position, view.transform.up);
        }
    }
}
