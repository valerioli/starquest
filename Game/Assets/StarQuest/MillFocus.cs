using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace StarQuest
{
    // Tabletop depth of field: the focus follows the lamp and service items, so the model reads as a precious
    // miniature (soft brick wall and far terraces). Off in a headset, where depth of field is uncomfortable.
    [RequireComponent(typeof(Volume))]
    public sealed class MillFocus : MonoBehaviour
    {
        [SerializeField] private Transform subject;
        [SerializeField] private GameObject bridgeFitting;
        private DepthOfField focus;
        private MillInteriorStory story;

        public void Configure(Transform focusSubject, GameObject bridgeGuide)
        {
            subject = focusSubject;
            bridgeFitting = bridgeGuide;
        }

        private void Start()
        {
            var volume = GetComponent<Volume>();
            story = FindFirstObjectByType<MillInteriorStory>();
            if (volume.profile != null)
                volume.profile.TryGet(out focus);   // runtime copy of the profile, never the asset
        }

        private void LateUpdate()
        {
            var view = Camera.main;
            if (focus == null || view == null || subject == null)
                return;
            focus.active = !XRSettings.isDeviceActive && (bridgeFitting == null || !bridgeFitting.activeInHierarchy)
                && (story == null || !story.ServiceHatchCloseup);
            if (!focus.active)
                return;
            float distance = Vector3.Distance(view.transform.position, subject.position);
            focus.focusDistance.value = Mathf.Lerp(focus.focusDistance.value, distance, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f));
        }
    }
}
