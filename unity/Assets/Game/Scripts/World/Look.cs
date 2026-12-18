using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Horango.World
{
    /// <summary>
    /// 화면 분위기: 해(그림자), 주변광, 안개, 후처리(색 보정·톤 매핑·빛 번짐·가장자리 어둡게).
    /// 값은 여기 한 곳에서만 만진다.
    /// </summary>
    public static class Look
    {
        public static readonly Color DefaultFog = TerrainView.Hex("C7DCE3");
        /// <summary>지금 지역의 안개·하늘색 (Setup 이 지역마다 바꿈).</summary>
        public static Color FogColor { get; private set; } = DefaultFog;

        public static Light Setup(Transform parent, Horango.Core.RegionDef region = null)
        {
            FogColor = !string.IsNullOrEmpty(region?.Fog) ? TerrainView.Hex(region.Fog) : DefaultFog;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            float amb = region != null && region.Light > 0 ? Mathf.Lerp(region.Light, 1f, 0.3f) : 1f;
            RenderSettings.ambientSkyColor = TerrainView.Hex("A9C3D6") * 1.05f * amb;
            RenderSettings.ambientEquatorColor = TerrainView.Hex("9DAA8C") * amb;
            RenderSettings.ambientGroundColor = TerrainView.Hex("6B6450") * amb;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogStartDistance = 34f;
            RenderSettings.fogEndDistance = 95f;
            RenderSettings.skybox = null;

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.transform.SetParent(parent, false);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(47f, -38f, 0f);
            sun.color = TerrainView.Hex("FFE9CC");
            float lit = region != null && region.Light > 0 ? region.Light : 1f;
            sun.intensity = 1.35f * lit;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.78f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.3f;
            RenderSettings.sun = sun;

            var volumeGo = new GameObject("PostFX");
            volumeGo.transform.SetParent(parent, false);
            var volume = volumeGo.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10;
            volume.sharedProfile = BuildProfile();
            return sun;
        }

        static VolumeProfile BuildProfile()
        {
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            p.name = "PrimalLook";
            var tm = p.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            var ca = p.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.35f);
            ca.contrast.Override(8f);
            ca.saturation.Override(2f);
            var wb = p.Add<WhiteBalance>(true);
            wb.temperature.Override(6f);
            var smh = p.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.93f, 0.97f, 1.08f, 0f));   // 그늘은 살짝 푸르게
            smh.highlights.Override(new Vector4(1.04f, 1.0f, 0.95f, 0f)); // 밝은 곳은 살짝 따뜻하게
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(1.0f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.65f);
            var vig = p.Add<Vignette>(true);
            vig.intensity.Override(0.22f);
            vig.smoothness.Override(0.45f);
            return p;
        }

        /// <summary>카메라에 후처리·안티에일리어싱을 켠다.</summary>
        public static void SetupCamera(Camera cam)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = FogColor;
            cam.allowHDR = true;
            cam.allowMSAA = true;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.renderShadows = true;
        }
    }
}
