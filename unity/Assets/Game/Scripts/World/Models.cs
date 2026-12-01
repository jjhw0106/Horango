using System.Collections.Generic;
using UnityEngine;

namespace Primal.World
{
    /// <summary>
    /// Resources/Models 아래의 3D 모델(외부 CC0 에셋)을 세운다.
    /// 에셋마다 크기 단위·원점이 달라서, 세울 때 실제 크기를 재서 원하는 크기에 맞추고 바닥에 붙인다.
    /// </summary>
    public static class Models
    {
        static readonly Dictionary<string, GameObject> cache = new Dictionary<string, GameObject>();
        static readonly Dictionary<string, (Vector3 center, Vector3 size, float minY)> boundsCache = new Dictionary<string, (Vector3, Vector3, float)>();

        public static GameObject Load(string path)
        {
            if (cache.TryGetValue(path, out var prefab)) return prefab;
            prefab = Resources.Load<GameObject>("Models/" + path);
            if (prefab == null) Debug.LogWarning($"[primal] 모델 없음: Models/{path}");
            cache[path] = prefab;
            return prefab;
        }

        /// <summary>
        /// 모델을 pos(바닥 가운데)에 세운다. width &gt; 0 이면 가로(가장 긴 수평 변)를, height &gt; 0 이면 키를 맞춘다.
        /// 둘 다 0이면 원래 크기 × scale. 모델이 없으면 null.
        /// </summary>
        public static GameObject Place(string path, Transform parent, Vector3 pos, float yaw, float width = 0, float height = 0,
            string pose = null, float scale = 1f)
        {
            var prefab = Load(path);
            if (prefab == null) return null;

            var holder = new GameObject(prefab.name);
            holder.transform.SetParent(parent, false);
            var model = Object.Instantiate(prefab, holder.transform);
            model.name = prefab.name;
            model.transform.localPosition = Vector3.zero;

            FixMaterials(model, path);
            if (pose != null) Pose(model, pose);

            // 뼈대 없는 모델은 크기를 한 번만 재서 기억 (수천 개를 흩뿌릴 때 빠르게)
            bool skinned = model.GetComponentInChildren<SkinnedMeshRenderer>() != null;
            Vector3 center, size; float minY;
            if (!skinned && boundsCache.TryGetValue(path, out var cached)) (center, size, minY) = cached;
            else
            {
                if (!TryBounds(model, out var b)) { holder.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0)); return holder; }
                center = b.center - holder.transform.position;
                size = b.size;
                minY = b.min.y - holder.transform.position.y;
                if (!skinned) boundsCache[path] = (center, size, minY);
            }
            float k = scale;
            if (width > 0) k = width / Mathf.Max(1e-5f, Mathf.Max(size.x, size.z));
            else if (height > 0) k = height / Mathf.Max(1e-5f, size.y);
            model.transform.localScale *= k;
            model.transform.localPosition = new Vector3(-center.x * k, -minY * k, -center.z * k);

            holder.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            return holder;
        }

        static bool TryBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) continue;
                var rb = r.bounds;
                // 뼈대 있는 모델은 렌더러 범위가 넉넉하게 잡혀 있어서, 지금 자세의 실제 꼭짓점으로 잰다
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null)
                {
                    var baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    var m = smr.transform.localToWorldMatrix;
                    var verts = baked.vertices;
                    if (verts.Length > 0)
                    {
                        rb = new Bounds(m.MultiplyPoint3x4(verts[0]), Vector3.zero);
                        foreach (var v in verts) rb.Encapsulate(m.MultiplyPoint3x4(v));
                    }
                    if (Application.isPlaying) Object.Destroy(baked); else Object.DestroyImmediate(baked);
                }
                if (!any) { bounds = rb; any = true; }
                else bounds.Encapsulate(rb);
            }
            return any;
        }

        static readonly Dictionary<Material, Material> fixedMaterials = new Dictionary<Material, Material>();
        static Texture2D leafGrey;

        /// <summary>
        /// 에셋 묶음마다 다른 재질 문제를 맞춘다 (원본 에셋은 건드리지 않고 복사본에).
        ///   공통: glTF 기본값이 금속이면 검게 나와서 금속 끄기, 반들거림 낮추기
        ///   dinos: 회색에 가까운 색을 섬 분위기에 맞게 채도·밝기 올리기
        /// </summary>
        static void FixMaterials(GameObject model, string path)
        {
            string kit = path.Substring(0, path.IndexOf('/'));
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null) continue;
                    if (!fixedMaterials.TryGetValue(src, out var m))
                    {
                        m = new Material(src) { name = src.name };
                        foreach (var p in new[] { "metallicFactor", "_Metallic" }) if (m.HasProperty(p)) m.SetFloat(p, 0f);
                        if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 0.92f);
                        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.08f);
                        // 꼬인 나무·덤불 잎은 원래 빨간 단풍색 — 흰 바탕 텍스처로 바꿔 짙은 초록으로 칠한다
                        if (kit == "nature" && src.name.Contains("TwistedTree") && src.name.Contains("Leaves"))
                        {
                            leafGrey ??= Resources.Load<Texture2D>("Models/nature/Leaves_TwistedTree");
                            foreach (var t in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
                                if (m.HasProperty(t) && leafGrey != null) m.SetTexture(t, leafGrey);
                            var green = new Color(0.36f, 0.55f, 0.24f);
                            foreach (var c in new[] { "baseColorFactor", "_BaseColor", "_Color" })
                                if (m.HasProperty(c)) m.SetColor(c, green);
                        }
                        if (kit == "dinos" && m.HasProperty("baseColorFactor"))
                        {
                            var dc = m.GetColor("baseColorFactor");
                            Color.RGBToHSV(dc, out float dh, out float ds, out float dv);
                            if (dv > 0.1f && dv < 0.8f) m.SetColor("baseColorFactor", Color.HSVToRGB(dh, Mathf.Clamp01(ds * 2.2f + 0.1f), Mathf.Clamp01(dv * 1.4f)));
                        }
                        m.enableInstancing = true;
                        fixedMaterials[src] = m;
                    }
                    mats[i] = m;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// 이름에 keyword 가 들어간 애니메이션의 첫 자세를 잡는다(크기를 재기 전에 필요 — 기본 자세가 T자이기도 함).
        /// glTF를 Legacy 방식으로 가져온 모델용.
        /// </summary>
        public static void Pose(GameObject go, string keyword)
        {
            var anim = go.GetComponentInChildren<Animation>();
            if (anim == null) { Debug.LogWarning("[primal] Animation 없음: " + go.name); return; }
            var clip = FindClip(anim, keyword);
            if (clip == null) { Debug.LogWarning($"[primal] '{keyword}' 애니메이션 없음: {go.name}"); return; }
            clip.SampleAnimation(anim.gameObject, 0f);
        }

        /// <summary>이름이 정확히 같은 동작 → 없으면 이름에 들어간 동작.</summary>
        public static AnimationClip FindClip(Animation anim, string keyword)
        {
            string key = keyword.ToLowerInvariant();
            AnimationClip partial = null;
            foreach (AnimationState st in anim)
            {
                string n = st.name.ToLowerInvariant();
                int bar = n.LastIndexOf('|');
                string bare = bar >= 0 ? n.Substring(bar + 1) : n;
                if (bare == key) return st.clip;
                if (partial == null && n.Contains(key)) partial = st.clip;
            }
            return partial;
        }
    }
}
