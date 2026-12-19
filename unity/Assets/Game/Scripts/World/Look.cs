using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Horango.World
{
    /// <summary>
    /// 화면 분위기: 해(그림자), 주변광, 안개, 후처리(색 보정·톤 매핑·빛 번짐·가장자리 어둡게).
    /// 값은 여기 한 곳에서만 만진다.
    /// </summary>
    /// <summary>화면 방식. Painted = "그림 세상"(기본, 12-19 사용자 결정 — 질감 바닥·어두운 분위기·외곽선 없음·원근 약한 카메라), Classic = 예전 화면.</summary>
    public enum LookStyle { Classic = 0, Painted = 1 }

    public static class Look
    {
        const string StylePref = "look_style";
        static LookStyle? style;

        /// <summary>처음 방식: <c>-look painted|classic</c> 인자 → 저장된 선택(F6) → Painted.</summary>
        public static LookStyle Style => style ??= InitialStyle();
        public static bool Painted => Style == LookStyle.Painted;
        /// <summary>원근 약한 카메라를 쓸지 — 야외 지역에서만. 던전은 안개·벽 높이를 예전 카메라 거리에 맞춰 놓아서 그대로 둔다.</summary>
        public static bool FlatCamera => Painted && current != null;
        /// <summary>"그림 세상"에서 나무·풀·바위 모델에 곱하는 색 — 어두워진 바닥에 맞춰 가라앉힌다(캐릭터·몬스터·건물은 그대로 밝게).</summary>
        public static Color EnvTint => Painted ? new Color(0.84f, 0.87f, 0.84f, 1f) : Color.white;

        static LookStyle InitialStyle()
        {
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-look")
                {
                    if (string.Equals(args[i + 1], "painted", System.StringComparison.OrdinalIgnoreCase)) return LookStyle.Painted;
                    if (string.Equals(args[i + 1], "classic", System.StringComparison.OrdinalIgnoreCase)) return LookStyle.Classic;
                }
            return PlayerPrefs.GetInt(StylePref, 1) == 0 ? LookStyle.Classic : LookStyle.Painted;
        }

        /// <summary>방식을 바꾼다. 바닥·조명은 세상을 세울 때 정해지므로 다음에 지역을 세울 때부터 보인다.</summary>
        public static void SetStyle(LookStyle s, bool remember)
        {
            style = s;
            if (remember) PlayerPrefs.SetInt(StylePref, (int)s);
        }

        public static readonly Color DefaultFog = TerrainView.Hex("C7DCE3");
        /// <summary>지금 지역의 안개·하늘색 (Setup 이 지역마다 바꿈).</summary>
        public static Color FogColor { get; private set; } = DefaultFog;

        // 지금 지역의 화면 값(RegionLook 표)과 떠다니는 입자. 던전·표에 없는 지역은 null → 아래 기본값 그대로.
        static RegionLook current;
        static RegionAmbience ambience;

        public static Light Setup(Transform parent, Horango.Core.RegionDef region = null)
        {
            current = RegionLook.For(region);
            FogColor = current != null ? current.Fog : !string.IsNullOrEmpty(region?.Fog) ? TerrainView.Hex(region.Fog) : DefaultFog;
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

            // 야외 지역: 해·주변광·안개색·색 보정을 지역 표 값으로 덮어쓰고, 입자를 띄운다
            current?.Apply(sun, volume.sharedProfile);
            if (Painted && region != null && !region.Dungeon) ApplyPainted(sun, volume.sharedProfile);
            ambience = RegionAmbience.Create(parent, current);
            return sun;
        }

        /// <summary>
        /// "그림 세상" 분위기: 지역 값 위에 덧씌운다 — 전체를 어둡고 차분하게, 그늘은 짙고 푸르게, 가장자리는 더 어둡게.
        /// 지역마다의 색 차이(늪·잿불 산)는 그대로 남는다.
        /// </summary>
        static void ApplyPainted(Light sun, VolumeProfile profile)
        {
            RenderSettings.ambientSkyColor *= new Color(0.90f, 0.94f, 1.02f);
            RenderSettings.ambientEquatorColor *= new Color(0.88f, 0.90f, 0.92f);
            RenderSettings.ambientGroundColor *= new Color(0.8f, 0.8f, 0.8f);
            FogColor = Color.Lerp(FogColor, new Color(0.10f, 0.13f, 0.15f), 0.72f);
            RenderSettings.fogColor = FogColor;
            if (sun != null)
            {
                sun.color = Color.Lerp(sun.color, new Color(1f, 0.90f, 0.74f), 0.5f);
                sun.intensity *= 0.92f;
                sun.shadowStrength = Mathf.Max(sun.shadowStrength, 0.84f);
            }
            if (profile == null) return;
            if (profile.TryGet<ColorAdjustments>(out var ca))
            {
                ca.postExposure.Override(ca.postExposure.value - 0.04f);
                ca.contrast.Override(13f);
                ca.saturation.Override(ca.saturation.value - 12f);
            }
            if (profile.TryGet<ShadowsMidtonesHighlights>(out var smh))
                smh.shadows.Override(new Vector4(0.9f, 0.96f, 1.1f, 0f));
            if (profile.TryGet<Vignette>(out var vig))
            {
                vig.intensity.Override(0.3f);
                vig.smoothness.Override(0.5f);
            }
        }

        /// <summary>
        /// 카메라가 매 프레임 부른다: 안개를 주인공(초점) 뒤쪽부터 끼게 맞추고(카메라 각도·거리를 바꿔도 같은 느낌), 입자 상자를 주인공에게 옮긴다.
        /// 던전·표에 없는 지역에선 아무것도 하지 않는다.
        /// </summary>
        public static void Follow(Vector3 focus, float distance)
        {
            if (current == null) return;
            RenderSettings.fogStartDistance = distance + current.FogNear;
            RenderSettings.fogEndDistance = distance + current.FogFar;
            if (ambience != null) ambience.Follow(focus);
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
