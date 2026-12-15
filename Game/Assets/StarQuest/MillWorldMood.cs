using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR;

namespace StarQuest
{
    // Per-world ambient light, fog colour and shadow range, applied whenever its world becomes active.
    [ExecuteAlways]
    public sealed class MillWorldMood : MonoBehaviour
    {
        [SerializeField] private Color sky = new(.3f, .34f, .42f), equator = new(.24f, .22f, .2f), ground = new(.1f, .08f, .07f);
        [SerializeField] private Color fogColor = new(.18f, .235f, .28f);
        [SerializeField] private float fogDensity = .017f, shadowDistance = 50f;
        [SerializeField] private Material skybox;

        public Material Sky { get => skybox; set => skybox = value; }

        public void Configure(Color skyLight, Color horizon, Color floor, Color fog, float density, float shadows)
        {
            sky = skyLight; equator = horizon; ground = floor; fogColor = fog; fogDensity = density; shadowDistance = shadows;
        }

        private void OnEnable() => Apply();

        public void Apply()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
            RenderSettings.fogColor = fogColor;
            RenderSettings.fogDensity = fogDensity;
            RenderSettings.skybox = skybox;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset)
                asset.shadowDistance = shadowDistance;
        }
    }

    // Picture quality for the campaign: HDR (so lamps, windows and meteors bloom) on desktop, 4x MSAA everywhere.
    // A headset keeps an LDR target, which is cheaper on a mobile GPU; its post stack is lighter too.
    internal static class MillRenderQuality
    {
        private static bool applied;
#if UNITY_EDITOR
        private static bool previousHdr;
        private static int previousMsaa;
        private static float previousRenderScale;
        private static AnisotropicFiltering previousFiltering;
#endif

        public static void Apply(Camera camera)
        {
            bool headset = XRSettings.isDeviceActive || Application.platform == RuntimePlatform.Android;
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset asset && !applied)
            {
#if UNITY_EDITOR
                previousHdr = asset.supportsHDR;
                previousMsaa = asset.msaaSampleCount;
                previousRenderScale = asset.renderScale;
                previousFiltering = QualitySettings.anisotropicFiltering;
                Application.quitting += () =>
                {
                    asset.supportsHDR = previousHdr;
                    asset.msaaSampleCount = previousMsaa;
                    asset.renderScale = previousRenderScale;
                    QualitySettings.anisotropicFiltering = previousFiltering;
                };
#endif
                asset.supportsHDR = !headset;
                asset.msaaSampleCount = 4;
                asset.renderScale = 1f;
                QualitySettings.anisotropicFiltering = headset ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable;
                Debug.Log($"STARQUEST RENDER QUALITY: {Screen.width}x{Screen.height} framebuffer, scale {asset.renderScale:0.00}, " +
                    $"{asset.msaaSampleCount}x MSAA, HDR {!headset}, anisotropy {QualitySettings.anisotropicFiltering}.");
                applied = true;
            }
            if (camera != null)
            {
                var data = camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.None;
                camera.allowHDR = !headset;
                camera.allowMSAA = true;
                camera.allowDynamicResolution = false;
            }
        }
    }
}
