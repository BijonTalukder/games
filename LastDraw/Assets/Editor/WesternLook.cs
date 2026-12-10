using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LastDraw.Editor
{
    /// <summary>
    /// One place for the scene look (sun, ambient, fog, colour grade) shared by the duel and exploration scenes.
    /// Step 1 Part B: golden-hour sun with cool sky ambient and neutral dusty fog, so shadows and distance are not all orange/brown.
    /// </summary>
    public static class WesternLook
    {
        public static void ApplyLighting(Light sun)
        {
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(36f, 250f, 0f);
                sun.color = new Color(1f, 0.82f, 0.62f);
                sun.intensity = 2.5f;
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 0.85f;
                sun.shadowBias = 0.05f; sun.shadowNormalBias = 0.4f;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.72f, 0.84f);      // cool sky light fills the shadows
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.59f, 0.55f);
            RenderSettings.ambientGroundColor = new Color(0.40f, 0.34f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.76f, 0.78f, 0.80f);              // pale blue-grey haze
            RenderSettings.fogDensity = 0.0045f;
        }

        public static void AddGrade(VolumeProfile profile)
        {
            var bloom = profile.Add<Bloom>(true); bloom.threshold.Override(1.0f); bloom.intensity.Override(0.3f); bloom.scatter.Override(0.6f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(0.28f); vig.smoothness.Override(0.45f);
            var wb = profile.Add<WhiteBalance>(true); wb.temperature.Override(-2f); wb.tint.Override(0f);
            var grade = profile.Add<ColorAdjustments>(true); grade.postExposure.Override(0.35f); grade.saturation.Override(10f); grade.contrast.Override(12f); grade.colorFilter.Override(new Color(1f, 0.98f, 0.95f));
            var smh = profile.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.94f, 0.97f, 1.03f, 0f));           // cool shadows
            smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            smh.highlights.Override(new Vector4(1.05f, 0.98f, 0.88f, 0f));         // warm highlights
            var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.Neutral);
        }
    }
}
