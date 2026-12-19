using System;
using System.Collections.Generic;
using UnityEngine;

namespace Horango.World
{
    /// <summary>툰 화면 단계. Off = 지금 화면 그대로.</summary>
    public enum ToonMode
    {
        /// <summary>끔 — 원래 재질(glTF·URP Lit)</summary>
        Off = 0,
        /// <summary>캐릭터·공룡·손에 든 무기만 툰 + 외곽선 (F3로 실행 중 켜고 끔)</summary>
        Actors = 1,
        /// <summary>배경 모델(나무·바위·건물·풀)까지 툰 — 비교 실험용, 시작할 때만(-toon all)</summary>
        All = 2,
    }

    /// <summary>
    /// 툰 셰이더(<c>Resources/Shaders/HorangoToon.shader</c>)로 재질을 바꿔 끼운다. 모델 파일은 그대로 두고 불러온 뒤 바꾼다.
    /// 원래 재질의 색·텍스처·투명 잘라내기·발광을 옮기고, 속성 이름은 glTF와 같게 해서 HitFlash 등이 그대로 동작한다.
    /// 처음 단계: <c>-toon off|actors|all</c> 인자 → 화면 방식이 "그림 세상"이면 끔 → 저장된 선택(F3) → 캐릭터·공룡·무기만.
    /// </summary>
    public static class Toon
    {
        public const string ShaderName = "Horango/Toon";
        const string PrefKey = "toon_mode";
        static readonly string[] ColorProps = { "baseColorFactor", "_BaseColor", "_Color" };
        static readonly string[] TextureProps = { "baseColorTexture", "_BaseMap", "_MainTex" };

        static ToonMode? mode;
        static Shader shader;
        static bool missingWarned;
        static readonly Dictionary<Material, Material> toonOf = new Dictionary<Material, Material>();

        sealed class Swap
        {
            public Renderer Renderer;
            public Material[] Original, Toon;
        }

        /// <summary>실행 중 켜고 끌 수 있는 것(캐릭터·공룡·무기)의 원래/툰 재질.</summary>
        static readonly List<Swap> actors = new List<Swap>();

        public static ToonMode Mode => mode ??= Initial();

        static ToonMode Initial()
        {
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-toon" && TryParse(args[i + 1], out var m)) return m;
            // 화면 방식 "그림 세상"은 외곽선 없이 시작한다 (12-19 사용자 결정 — F3로 켜면 그 실행 동안만)
            if (Look.Painted) return ToonMode.Off;
            // F3로 고른 적이 없으면 기본 = 캐릭터·공룡·무기만 툰 (12-15 사용자 결정)
            int saved = PlayerPrefs.GetInt(PrefKey, (int)ToonMode.Actors);
            return saved == (int)ToonMode.Actors ? ToonMode.Actors : ToonMode.Off;
        }

        public static bool TryParse(string s, out ToonMode m)
        {
            switch ((s ?? "").ToLowerInvariant())
            {
                case "off": m = ToonMode.Off; return true;
                case "actors": case "on": m = ToonMode.Actors; return true;
                case "all": m = ToonMode.All; return true;
                default: m = ToonMode.Off; return false;
            }
        }

        /// <summary>캐릭터·공룡·장비 묶음인지 (모델 목록의 category).</summary>
        public static bool IsActorCategory(string category) =>
            category == "characters" || category == "creatures" || category == "equipment";

        /// <summary>
        /// 방금 세운 모델의 재질을 지금 단계에 맞춘다. actor 면 기억해 두었다가 <see cref="SetMode"/>로 바꿔 끼운다.
        /// 배경(actor 아님)은 All 단계일 때만, 세울 때 한 번 바꾼다(나무 가림 처리가 그 재질을 기억하기 때문).
        /// </summary>
        public static void Apply(GameObject go, bool actor)
        {
            if (go == null) return;
            if (!actor && Mode != ToonMode.All) return;
            if (!EnsureShader()) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
                var original = r.sharedMaterials;
                var toon = new Material[original.Length];
                bool any = false;
                for (int i = 0; i < original.Length; i++)
                {
                    toon[i] = ToToon(original[i]);
                    any |= toon[i] != original[i];
                }
                if (!any) continue;
                if (actor) actors.Add(new Swap { Renderer = r, Original = original, Toon = toon });
                if (Mode != ToonMode.Off) r.sharedMaterials = toon;
            }
        }

        /// <summary>
        /// 모델 색에 tint를 곱한다 (변종 몬스터 — 같은 모델을 다른 색으로). 원래 재질·툰 재질 둘 다 바꿔서 F3로 바꿔도 유지.
        /// </summary>
        public static void Tint(GameObject go, Color tint)
        {
            if (go == null) return;
            var made = new Dictionary<Material, Material>();
            Material One(Material m)
            {
                if (m == null) return null;
                if (made.TryGetValue(m, out var t)) return t;
                t = new Material(m) { name = m.name + "_tint" };
                foreach (var p in ColorProps)
                    if (t.HasProperty(p)) t.SetColor(p, t.GetColor(p) * tint);
                made[m] = t;
                return t;
            }
            Material[] All(Material[] a)
            {
                var r = new Material[a.Length];
                for (int i = 0; i < a.Length; i++) r[i] = One(a[i]);
                return r;
            }
            var rends = go.GetComponentsInChildren<Renderer>(true);
            var mine = new HashSet<Renderer>(rends);
            var done = new HashSet<Renderer>();
            foreach (var sw in actors)
            {
                if (sw.Renderer == null || !mine.Contains(sw.Renderer)) continue;
                sw.Original = All(sw.Original);
                sw.Toon = All(sw.Toon);
                sw.Renderer.sharedMaterials = Mode == ToonMode.Off ? sw.Original : sw.Toon;
                done.Add(sw.Renderer);
            }
            foreach (var r in rends)
                if (!done.Contains(r) && !(r is ParticleSystemRenderer)) r.sharedMaterials = All(r.sharedMaterials);
        }

        /// <summary>단계를 바꾼다. 캐릭터·공룡·무기는 바로 바뀌고, 배경은 다음 시작부터. remember 면 다음 실행에도(Off/Actors만).</summary>
        public static void SetMode(ToonMode m, bool remember)
        {
            mode = m;
            if (remember && m != ToonMode.All) PlayerPrefs.SetInt(PrefKey, (int)m);
            actors.RemoveAll(s => s.Renderer == null);
            foreach (var s in actors) s.Renderer.sharedMaterials = m == ToonMode.Off ? s.Original : s.Toon;
        }

        /// <summary>F3: 끔 ↔ 캐릭터 툰.</summary>
        public static ToonMode Toggle()
        {
            SetMode(Mode == ToonMode.Off ? ToonMode.Actors : ToonMode.Off, true);
            return Mode;
        }

        /// <summary>기억한 것들을 비운다 (에디터 도구가 세상을 다시 세울 때).</summary>
        public static void Reset(ToonMode? next = null)
        {
            actors.Clear();
            toonOf.Clear();
            mode = next;
        }

        static bool EnsureShader()
        {
            if (shader != null) return true;
            shader = Shader.Find(ShaderName);
            if (shader == null && !missingWarned)
            {
                missingWarned = true;
                Debug.LogWarning("[horango] 툰 셰이더 없음: " + ShaderName);
            }
            return shader != null;
        }

        static bool Convertible(Material src)
        {
            if (src == null || src.shader == null) return false;
            string n = src.shader.name;
            if (n == ShaderName) return false;
            bool known = n.Contains("glTF-pbr") || n == "Universal Render Pipeline/Lit" || n == "Universal Render Pipeline/Simple Lit";
            if (!known) return false;
            // 반투명은 그대로 (잎 가림용 LeafFade·유령 미리보기 등)
            if (src.renderQueue >= 2500 || src.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")) return false;
            return true;
        }

        static Material ToToon(Material src)
        {
            if (!Convertible(src)) return src;
            if (toonOf.TryGetValue(src, out var m) && m != null) return m;

            m = new Material(shader) { name = src.name, enableInstancing = true };
            foreach (var p in ColorProps)
                if (src.HasProperty(p)) { m.SetColor("baseColorFactor", src.GetColor(p)); break; }
            foreach (var p in TextureProps)
            {
                if (!src.HasProperty(p)) continue;
                var tex = src.GetTexture(p);
                if (tex == null) continue;
                m.SetTexture("baseColorTexture", tex);
                m.SetTextureScale("baseColorTexture", src.GetTextureScale(p));
                m.SetTextureOffset("baseColorTexture", src.GetTextureOffset(p));
                break;
            }

            bool cutout = src.IsKeywordEnabled("_ALPHATEST_ON");
            if (cutout)
            {
                m.EnableKeyword("_ALPHATEST_ON");
                float cut = src.HasProperty("alphaCutoff") ? src.GetFloat("alphaCutoff") : src.HasProperty("_Cutoff") ? src.GetFloat("_Cutoff") : 0.5f;
                m.SetFloat("alphaCutoff", cut);
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                // 잎·풀 같은 잘라낸 판에는 외곽선을 그리지 않는다(판 모양대로 검은 띠가 생김)
                m.SetShaderPassEnabled("SRPDefaultUnlit", false);
            }
            foreach (var p in new[] { "_CullMode", "_Cull", "_BUILTIN_CullMode" })
                if (src.HasProperty(p)) { m.SetFloat("_Cull", src.GetFloat(p)); break; }

            Color emissive = Color.black;
            if (src.HasProperty("emissiveFactor")) emissive = src.GetColor("emissiveFactor");
            else if (src.HasProperty("_EmissionColor") && src.IsKeywordEnabled("_EMISSION")) emissive = src.GetColor("_EmissionColor");
            if (emissive.maxColorComponent > 0.001f)
            {
                m.SetColor("emissiveFactor", emissive);
                foreach (var p in new[] { "emissiveTexture", "_EmissionMap" })
                    if (src.HasProperty(p) && src.GetTexture(p) != null) { m.SetTexture("emissiveTexture", src.GetTexture(p)); break; }
            }
            else m.SetColor("emissiveFactor", Color.black);

            toonOf[src] = m;
            return m;
        }
    }
}
