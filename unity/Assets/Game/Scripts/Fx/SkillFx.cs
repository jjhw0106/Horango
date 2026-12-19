using Horango.Core;
using Horango.World;
using UnityEngine;

namespace Horango.Fx
{
    /// <summary>
    /// 장비 스킬 이펙트 (M11a). model_catalog 에 effects.&lt;Fx&gt; 모델이 있으면 그것을 크기에 맞춰 잠깐 띄우고,
    /// 없으면 임시 모양 — 빛나는 선으로 부채꼴·고리·직선을 그려 0.3초쯤 퍼지며 가늘어진다. (이펙트 모델은 모델링PC 작업 예정)
    /// </summary>
    public sealed class SkillFx : MonoBehaviour
    {
        LineRenderer line;
        SkillShape shape;
        float range, radius, angle, born, life, rise;
        Transform model;
        Vector3 modelScale;

        /// <summary>지금까지 띄운 이펙트 수 (자동 시연 확인용).</summary>
        public static int Played;

        public static Color ColorOf(GearSkillDef k) =>
            k != null && !string.IsNullOrEmpty(k.Color) && ColorUtility.TryParseHtmlString(k.Color.StartsWith("#") ? k.Color : "#" + k.Color, out var c) ? c : new Color(1f, 0.85f, 0.5f);

        /// <summary>origin = 쓰는 사람 발밑, yaw = 바라보는 방향(도), center = 폭발 중심(Blast).</summary>
        public static void Play(GearSkillDef k, Vector3 origin, float yaw, Vector3 center)
        {
            if (k == null || !Application.isPlaying || k.Shape == SkillShape.Volley) return;
            Played++;
            var go = new GameObject("SkillFx_" + k.Id);
            bool blast = k.Shape == SkillShape.Blast;
            go.transform.SetPositionAndRotation((blast ? center : origin) + Vector3.up * 0.18f, Quaternion.Euler(0, yaw, 0));
            var fx = go.AddComponent<SkillFx>();
            fx.shape = k.Shape;
            fx.range = k.Range;
            fx.radius = k.Shape == SkillShape.Buff ? 1.3f : k.Radius;
            fx.angle = k.Angle;
            fx.born = Time.time;
            fx.life = k.Shape == SkillShape.Buff ? 0.7f : 0.42f;
            fx.rise = k.Shape == SkillShape.Buff ? 1.6f : 0f;
            var color = ColorOf(k);

            var made = string.IsNullOrEmpty(k.Fx) ? null : Models.Spawn("effects." + k.Fx, go.transform);
            if (made != null)
            {
                // 이펙트 모델: 반지름 1m·앞 +Z 로 만들어짐 → 스킬 크기로 키움
                float size = k.Shape == SkillShape.Arc || k.Shape == SkillShape.Line ? k.Range : fx.radius;
                fx.model = made.transform;
                fx.modelScale = Vector3.one * size;
                made.transform.localPosition = Vector3.zero;
                made.transform.localRotation = Quaternion.identity;
                return;
            }
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.alignment = LineAlignment.View;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 3;
            var baseMat = Resources.Load<Material>("Materials/Flame");
            var mat = baseMat != null ? new Material(baseMat) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_EmissionColor")) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", color * 2.2f); }
            lr.sharedMaterial = mat;
            fx.line = lr;
            fx.Draw(0);
        }

        void Draw(float t)
        {
            // t: 0→1. 크기는 빨리 커지고(ease-out) 굵기는 끝에서 0으로
            float grow = 1 - (1 - t) * (1 - t);
            float thick = Mathf.Lerp(1f, 0f, t * t);
            float lift = rise * t;
            switch (shape)
            {
                case SkillShape.Arc:
                {
                    int n = 20;
                    float r = Mathf.Lerp(range * 0.45f, range, grow), half = angle * 0.5f * Mathf.Deg2Rad;
                    line.loop = false;
                    line.positionCount = n + 1;
                    for (int i = 0; i <= n; i++)
                    {
                        float a = Mathf.Lerp(-half, half, i / (float)n);
                        line.SetPosition(i, new Vector3(Mathf.Sin(a) * r, lift, Mathf.Cos(a) * r));
                    }
                    line.widthCurve = new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.5f, 1), new Keyframe(1, 0));
                    line.widthMultiplier = 0.55f * thick;
                    break;
                }
                case SkillShape.Line:
                {
                    line.loop = false;
                    line.positionCount = 2;
                    line.SetPosition(0, new Vector3(0, 0.9f, 0.4f));
                    line.SetPosition(1, new Vector3(0, 0.9f, Mathf.Lerp(range * 0.3f, range, grow)));
                    line.widthCurve = new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(1, 1f));
                    line.widthMultiplier = Mathf.Max(0.25f, radius * 0.8f) * thick;
                    break;
                }
                default:
                {
                    int n = 40;
                    float r = shape == SkillShape.Buff ? radius * Mathf.Lerp(1f, 0.6f, t) : Mathf.Lerp(radius * 0.25f, radius, grow);
                    line.loop = true;
                    line.positionCount = n;
                    for (int i = 0; i < n; i++)
                    {
                        float a = i * Mathf.PI * 2 / n;
                        line.SetPosition(i, new Vector3(Mathf.Sin(a) * r, lift, Mathf.Cos(a) * r));
                    }
                    line.widthMultiplier = (shape == SkillShape.Buff ? 0.18f : 0.42f) * thick;
                    break;
                }
            }
        }

        void Update()
        {
            float t = Mathf.Clamp01((Time.time - born) / life);
            if (line != null) Draw(t);
            else if (model != null)
            {
                float grow = 1 - (1 - t) * (1 - t);
                model.localScale = modelScale * Mathf.Lerp(0.5f, 1f, grow) * (t > 0.7f ? Mathf.Lerp(1f, 0f, (t - 0.7f) / 0.3f) + 0.001f : 1f);
            }
            if (t >= 1) Destroy(gameObject);
        }
    }
}
