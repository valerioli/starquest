using UnityEngine;

namespace StarQuest
{
    public sealed class ScaleTransition : MonoBehaviour
    {
        public const float Duration = 1.30f;
        private static readonly int Travel = Shader.PropertyToID("_Travel");
        private static readonly int Energy = Shader.PropertyToID("_Energy");
        private static readonly int Direction = Shader.PropertyToID("_Direction");
        private static readonly int Reduced = Shader.PropertyToID("_Reduced");
        private Material material;
        private Transform world;
        private Vector3 pivot;
        private float elapsed;
        private float from;
        private float to;
        private bool reduced;

        public bool IsRunning => world != null;

        public void Attach(Camera view, Shader shader)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = "Scale transition overlay";
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(view.transform, false);
            quad.transform.localPosition = Vector3.forward;
            quad.transform.localScale = Vector3.one * 5f;
            var renderer = quad.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            material = new Material(shader) { enableInstancing = true };
            renderer.sharedMaterial = material;
            quad.SetActive(false);
            overlay = quad;
        }

        private GameObject overlay;

        public void Begin(Transform scaleRoot, Vector3 localPivot, float targetScale, bool reducedMotion)
        {
            world = scaleRoot;
            from = world.localScale.x;
            to = targetScale;
            pivot = localPivot;
            reduced = reducedMotion;
            elapsed = 0f;
            material.SetFloat(Direction, to > from ? 1f : -1f);
            material.SetFloat(Reduced, reduced ? 1f : 0f);
            material.SetFloat(Energy, 0f);
            material.SetFloat(Travel, 0f);
            overlay.SetActive(true);
        }

        public void Step(float deltaTime)
        {
            if (!IsRunning)
                return;

            elapsed += deltaTime;
            float time = Mathf.Clamp01(elapsed / Duration);
            float eased = time * time * time * (time * (time * 6f - 15f) + 10f);
            float travel = reduced ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.62f, time)) : eased;
            float scale = from * Mathf.Pow(to / from, travel);
            world.localScale = Vector3.one * scale;
            world.localPosition = pivot * (1f - scale);
            material.SetFloat(Travel, eased);
            material.SetFloat(Energy, 16f * time * time * (1f - time) * (1f - time));
            if (time >= 1f)
            {
                overlay.SetActive(false);
                world = null;
            }
        }

        private void OnDestroy()
        {
            if (material != null)
                Destroy(material);
        }
    }
}
