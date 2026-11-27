using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace MosslightFrontier
{
    /// <summary>
    /// Adds a global post-processing volume (soft bloom for lanterns, runes and spell effects, gentle colour
    /// grading, a light vignette) and turns on anti-aliasing for the main camera.
    ///
    /// This file is fully self-contained: nothing else references it, so deleting it simply removes the
    /// effect. The numbers below are the tuning knobs.
    /// </summary>
    public sealed class GraphicsPolish : MonoBehaviour
    {
        // ---- Tuning ----
        private const float BloomThreshold = 0.95f;
        private const float BloomIntensity = 0.55f;
        private const float BloomScatter = 0.65f;
        private const float VignetteIntensity = 0.2f;
        private const float Contrast = 8f;
        private const float Saturation = 10f;
        private const float WarmTemperature = 6f;

        private bool cameraConfigured;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (FindAnyObjectByType<GraphicsPolish>() != null) return;
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)) return;
            GameObject host = new GameObject("Mosslight Graphics Polish");
            DontDestroyOnLoad(host);
            host.AddComponent<GraphicsPolish>();
        }

        private void Start()
        {
            VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();

            Bloom bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(BloomThreshold);
            bloom.intensity.Override(BloomIntensity);
            bloom.scatter.Override(BloomScatter);

            Vignette vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(VignetteIntensity);
            vignette.smoothness.Override(0.5f);

            ColorAdjustments color = profile.Add<ColorAdjustments>(true);
            color.contrast.Override(Contrast);
            color.saturation.Override(Saturation);

            WhiteBalance balance = profile.Add<WhiteBalance>(true);
            balance.temperature.Override(WarmTemperature);

            Tonemapping tonemapping = profile.Add<Tonemapping>(true);
            tonemapping.mode.Override(TonemappingMode.Neutral);

            Volume volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 50f;
            volume.sharedProfile = profile;
        }

        private void Update()
        {
            if (cameraConfigured) { enabled = false; return; }
            Camera camera = Camera.main;
            if (camera == null) return;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            cameraConfigured = true;
        }
    }
}
