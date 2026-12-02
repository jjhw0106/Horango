using System.Collections.Generic;
using Horango.World;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Horango.EditorTools
{
    /// <summary>
    /// 모델 한 개를 투명 배경 사진으로 찍는 작은 촬영장 (모델 점검 썸네일 — 나중에 아이콘 찍기에도 그대로 쓸 수 있게).
    /// 3/4 앞모습(정면 +Z에서 오른쪽으로 Yaw도), 살짝 위에서(Pitch도), 부드러운 빛 세 개. 모델 크기에 맞춰 화면을 꽉 채운다.
    /// 쓰는 법: using (var s = new ModelThumbnails()) { var tex = s.Render(모델); … }
    /// 빈 장면에서 쓸 것 (장면의 다른 물체·빛은 Layer 로 가려지지만 안개·주변광은 장면 설정을 바꾼다).
    /// </summary>
    public sealed class ModelThumbnails : System.IDisposable
    {
        public int Size = 256;
        /// <summary>크게 찍어 줄이는 배수 (가장자리 매끈하게).</summary>
        public int Supersample = 2;
        public float Yaw = 35f;
        public float Pitch = 22f;
        public float Fov = 20f;
        /// <summary>가장자리 여백 (화면 폭 대비).</summary>
        public float Margin = 0.06f;

        public const int Layer = 31;
        readonly GameObject studio;
        readonly Camera cam;
        readonly List<Light> lights = new List<Light>();

        public ModelThumbnails()
        {
            studio = new GameObject("ThumbnailStudio") { hideFlags = HideFlags.DontSave };
            cam = new GameObject("ThumbCamera").AddComponent<Camera>();
            cam.transform.SetParent(studio.transform, false);
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0, 0, 0, 0);
            cam.cullingMask = 1 << Layer;
            cam.allowHDR = false;
            cam.allowMSAA = true;
            cam.fieldOfView = Fov;
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.renderShadows = false;

            // 왼쪽 위 앞에서 오는 주광(따뜻하게) + 오른쪽 낮은 보조광(차갑게) + 뒤에서 테두리 빛
            AddLight("Key", Quaternion.LookRotation(new Vector3(0.55f, -0.75f, -0.45f)), new Color(1f, 0.96f, 0.9f), 1.25f);
            AddLight("Fill", Quaternion.LookRotation(new Vector3(-0.8f, -0.25f, -0.5f)), new Color(0.85f, 0.9f, 1f), 0.45f);
            AddLight("Rim", Quaternion.LookRotation(new Vector3(-0.2f, -0.45f, 0.85f)), new Color(1f, 1f, 1f), 0.55f);
        }

        void AddLight(string name, Quaternion rot, Color color, float intensity)
        {
            var l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(studio.transform, false);
            l.transform.rotation = rot;
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << Layer;
            lights.Add(l);
        }

        /// <summary>
        /// target 을 찍어 Size×Size RGBA 텍스처로 (배경 투명). 보이는 것이 없으면 null.
        /// target 의 Layer 를 바꾼다 (찍고 버릴 복사본을 넘길 것).
        /// </summary>
        public Texture2D Render(GameObject target)
        {
            if (target == null || !Models.MeasureBounds(target, out var b)) return null;
            SetLayer(target.transform, Layer);

            // 장면 분위기: 안개·하늘 없이 고른 주변광
            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.78f, 0.82f, 0.88f);
            RenderSettings.ambientEquatorColor = new Color(0.6f, 0.6f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.36f, 0.33f, 0.3f);

            var rot = Quaternion.Euler(Pitch, 180f + Yaw, 0f);
            Vector3 right = rot * Vector3.right, up = rot * Vector3.up, fwd = rot * Vector3.forward;
            var corners = new Vector3[8];
            for (int i = 0; i < 8; i++)
                corners[i] = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            float xmin = float.MaxValue, xmax = float.MinValue, ymin = float.MaxValue, ymax = float.MinValue;
            foreach (var c in corners)
            {
                var d = c - b.center;
                float x = Vector3.Dot(d, right), y = Vector3.Dot(d, up);
                xmin = Mathf.Min(xmin, x); xmax = Mathf.Max(xmax, x);
                ymin = Mathf.Min(ymin, y); ymax = Mathf.Max(ymax, y);
            }
            float xm = (xmin + xmax) * 0.5f, ym = (ymin + ymax) * 0.5f;
            var look = b.center + right * xm + up * ym;
            float t = Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * (1f - 2f * Margin);
            float dist = 0.01f;
            foreach (var c in corners)
            {
                var d = c - look;
                float x = Mathf.Abs(Vector3.Dot(d, right)), y = Mathf.Abs(Vector3.Dot(d, up)), z = Vector3.Dot(d, fwd);
                dist = Mathf.Max(dist, x / t - z, y / t - z);
            }
            float radius = b.extents.magnitude;
            cam.fieldOfView = Fov;
            cam.transform.SetPositionAndRotation(look - fwd * dist, rot);
            cam.nearClipPlane = Mathf.Max(0.01f, dist - radius * 1.5f);
            cam.farClipPlane = dist + radius * 1.5f + 1f;

            int big = Size * Mathf.Max(1, Supersample);
            var rt = new RenderTexture(big, big, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var full = new Texture2D(big, big, TextureFormat.RGBA32, false);
            full.ReadPixels(new Rect(0, 0, big, big), 0, 0);
            full.Apply();
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);

            var tex = Downsample(full, Size);
            if (tex != full) Object.DestroyImmediate(full);
            return tex;
        }

        /// <summary>알파를 고려해 평균 내서 줄인다 (투명한 가장자리가 검게 번지지 않게).</summary>
        static Texture2D Downsample(Texture2D src, int size)
        {
            int k = src.width / size;
            if (k <= 1) return src;
            var sp = src.GetPixels32();
            var outPx = new Color32[size * size];
            int w = src.width;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = 0, g = 0, bl = 0, a = 0;
                for (int dy = 0; dy < k; dy++)
                for (int dx = 0; dx < k; dx++)
                {
                    var p = sp[(y * k + dy) * w + x * k + dx];
                    float pa = p.a / 255f;
                    r += p.r * pa; g += p.g * pa; bl += p.b * pa; a += pa;
                }
                outPx[y * size + x] = a > 0
                    ? new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(r / a), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g / a), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(bl / a), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(a / (k * k) * 255f), 0, 255))
                    : new Color32(0, 0, 0, 0);
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(outPx);
            tex.Apply();
            return tex;
        }

        static void SetLayer(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            foreach (Transform c in t) SetLayer(c, layer);
        }

        public void Dispose()
        {
            if (studio != null) Object.DestroyImmediate(studio);
        }
    }
}
